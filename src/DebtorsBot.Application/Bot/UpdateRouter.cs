using System.Globalization;
using DebtorsBot.Application.Abstractions;
using DebtorsBot.Application.Localization;
using DebtorsBot.Domain.Enums;
using DebtorsBot.Domain.Services;

namespace DebtorsBot.Application.Bot;

public sealed class UpdateRouter
{
    private readonly IUserService _users;
    private readonly IDebtService _debts;
    private readonly IConversationStateStore _state;
    private readonly IBotLocalizer _localizer;
    private readonly EditDebtWizard _editDebt;

    public UpdateRouter(
        IUserService users,
        IDebtService debts,
        IConversationStateStore state,
        IBotLocalizer localizer,
        EditDebtWizard editDebt)
    {
        _users = users;
        _debts = debts;
        _state = state;
        _localizer = localizer;
        _editDebt = editDebt;
    }

    public async Task<BotReply> HandleAsync(BotUpdate update, CancellationToken ct = default)
    {
        var user = await _users.GetOrCreateAsync(update.TelegramUserId, update.LanguageCode, ct);
        var lang = user.Language ?? update.LanguageCode ?? "en";

        if (ConversationNavigation.IsCancel(update, _localizer, lang))
        {
            await _state.ClearAsync(update.TelegramUserId, ct);
            return MainMenu(lang);
        }

        var state = await _state.GetAsync(update.TelegramUserId, ct);
        if (state is not null)
        {
            if (ConversationNavigation.IsMainMenuNavigation(update, _localizer, lang))
            {
                await _state.ClearAsync(update.TelegramUserId, ct);
                return await HandleAsync(update, ct);
            }

            if (ConversationNavigation.IsBack(update, _localizer, lang))
            {
                return await StepBackWizardAsync(user, lang, state, ct);
            }

            return await ContinueWizardAsync(user, lang, state, update, ct);
        }

        if (update.CallbackData is not null)
        {
            return await HandleCallbackAsync(user, lang, update, ct);
        }

        var text = update.Text?.Trim() ?? string.Empty;
        if (text.StartsWith("/start", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("/help", StringComparison.OrdinalIgnoreCase) ||
            text.Length == 0)
        {
            return WelcomeMenu(lang);
        }

        if (MatchesMenu(text, lang, LocaleKeys.MenuAddDebt) || text.Equals("/add", StringComparison.OrdinalIgnoreCase))
        {
            return await StartAddDebtAsync(update.TelegramUserId, lang, ct);
        }

        if (MatchesMenu(text, lang, LocaleKeys.MenuMyDebts) || text.Equals("/debts", StringComparison.OrdinalIgnoreCase))
        {
            return await ListDebtsAsync(user.TelegramUserId, lang, forPayment: false, ct);
        }

        if (MatchesMenu(text, lang, LocaleKeys.MenuRecordPayment) || text.Equals("/pay", StringComparison.OrdinalIgnoreCase))
        {
            return await ListDebtsAsync(user.TelegramUserId, lang, forPayment: true, ct);
        }

        if (MatchesMenu(text, lang, LocaleKeys.MenuHealth) || text.Equals("/health", StringComparison.OrdinalIgnoreCase) ||
            text.Equals("/status", StringComparison.OrdinalIgnoreCase))
        {
            return await PortfolioHealthAsync(user.TelegramUserId, lang, ct);
        }

        if (MatchesMenu(text, lang, LocaleKeys.MenuSettings) || text.Equals("/settings", StringComparison.OrdinalIgnoreCase))
        {
            return SettingsMenu(lang);
        }

        return new BotReply
        {
            Text = _localizer.Get(LocaleKeys.UnknownCommand, lang),
            ReplyKeyboard = MainReplyKeyboard(lang)
        };
    }

    private async Task<BotReply> HandleCallbackAsync(
        Domain.Entities.User user,
        string lang,
        BotUpdate update,
        CancellationToken ct)
    {
        var data = update.CallbackData!;

        if (data == CallbackData.MenuAdd)
        {
            return await StartAddDebtAsync(user.TelegramUserId, lang, ct);
        }

        if (data == CallbackData.MenuList)
        {
            return await ListDebtsAsync(user.TelegramUserId, lang, forPayment: false, ct);
        }

        if (data == CallbackData.MenuPay)
        {
            return await ListDebtsAsync(user.TelegramUserId, lang, forPayment: true, ct);
        }

        if (data == CallbackData.MenuHealth)
        {
            return await PortfolioHealthAsync(user.TelegramUserId, lang, ct);
        }

        if (data == CallbackData.MenuSettings)
        {
            return SettingsMenu(lang);
        }

        if (data.StartsWith(CallbackData.SettingsLanguagePrefix, StringComparison.Ordinal))
        {
            var code = data[CallbackData.SettingsLanguagePrefix.Length..];
            await _users.UpdateSettingsAsync(user.TelegramUserId, u => u.Language = code, ct);
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.LanguageSet, code),
                ReplyKeyboard = MainReplyKeyboard(code)
            };
        }

        if (data.StartsWith(CallbackData.SettingsCurrencyPrefix, StringComparison.Ordinal))
        {
            var code = data[CallbackData.SettingsCurrencyPrefix.Length..];
            if (Enum.TryParse<CurrencyCode>(code, true, out var currency))
            {
                await _users.UpdateSettingsAsync(user.TelegramUserId, u => u.DefaultCurrency = currency, ct);
            }

            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.CurrencySet, lang, code.ToUpperInvariant()),
                ReplyKeyboard = MainReplyKeyboard(lang)
            };
        }

        if (data.StartsWith(CallbackData.SettingsInterestPrefix, StringComparison.Ordinal))
        {
            var code = data[CallbackData.SettingsInterestPrefix.Length..];
            if (Enum.TryParse<InterestType>(code, true, out var interest))
            {
                await _users.UpdateSettingsAsync(user.TelegramUserId, u => u.DefaultInterestType = interest, ct);
            }

            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.InterestSet, lang, code),
                ReplyKeyboard = MainReplyKeyboard(lang)
            };
        }

        if (data.StartsWith(CallbackData.PayPrefix, StringComparison.Ordinal))
        {
            if (!Guid.TryParse(data[CallbackData.PayPrefix.Length..], out var debtId))
            {
                return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
            }

            var state = new ConversationState
            {
                Wizard = WizardNames.RecordPayment,
                Step = WizardSteps.PaymentAmount,
                Data = { ["DebtId"] = debtId.ToString() }
            };
            await _state.SetAsync(user.TelegramUserId, state, ct: ct);
            return AttachWizardChrome(lang, new BotReply { Text = _localizer.Get(LocaleKeys.PaymentAskAmount, lang) });
        }

        if (data.StartsWith(CallbackData.MarkPaidPrefix, StringComparison.Ordinal))
        {
            if (!Guid.TryParse(data[CallbackData.MarkPaidPrefix.Length..], out var debtId))
            {
                return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
            }

            var state = new ConversationState
            {
                Wizard = WizardNames.MarkPaid,
                Step = WizardSteps.PaymentMethod,
                Data = { ["DebtId"] = debtId.ToString() }
            };
            await _state.SetAsync(user.TelegramUserId, state, ct: ct);
            return AttachWizardChrome(lang, PaymentMethodPrompt(lang));
        }

        var editReply = await _editDebt.TryStartFromCallbackAsync(user, lang, data, ct);
        if (editReply is not null)
        {
            var still = await _state.GetAsync(user.TelegramUserId, ct);
            return still?.Wizard == WizardNames.EditDebt ? AttachWizardChrome(lang, editReply) : editReply;
        }

        if (data.StartsWith(CallbackData.DebtPrefix, StringComparison.Ordinal))
        {
            if (!Guid.TryParse(data[CallbackData.DebtPrefix.Length..], out var debtId))
            {
                return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
            }

            var summary = await _debts.GetDebtAsync(user.TelegramUserId, debtId, ct);
            if (summary is null)
            {
                return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
            }

            return DebtDetails(summary, lang);
        }

        return WelcomeMenu(lang);
    }

    private async Task<BotReply> ContinueWizardAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        return state.Wizard switch
        {
            WizardNames.AddDebt => await ContinueAddDebtGuardedAsync(user, lang, state, update, ct),
            WizardNames.EditDebt => await ContinueEditGuardedAsync(user, lang, state, update, ct),
            WizardNames.RecordPayment => await ContinuePaymentGuardedAsync(user, lang, state, update, ct),
            WizardNames.MarkPaid => await ContinueMarkPaidGuardedAsync(user, lang, state, update, ct),
            _ => WelcomeMenu(lang)
        };
    }

    private async Task<BotReply> ContinueEditGuardedAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        var reply = await _editDebt.ContinueAsync(user, lang, state, update, ct);
        var still = await _state.GetAsync(user.TelegramUserId, ct);
        return still?.Wizard == WizardNames.EditDebt ? AttachWizardChrome(lang, reply) : reply;
    }

    private async Task<BotReply> ContinueAddDebtGuardedAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        var reply = await ContinueAddDebtAsync(user, lang, state, update, ct);
        var still = await _state.GetAsync(user.TelegramUserId, ct);
        return still?.Wizard == WizardNames.AddDebt ? AttachWizardChrome(lang, reply) : reply;
    }

    private async Task<BotReply> ContinuePaymentGuardedAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        var reply = await ContinuePaymentAsync(user, lang, state, update, ct);
        var still = await _state.GetAsync(user.TelegramUserId, ct);
        return still?.Wizard == WizardNames.RecordPayment ? AttachWizardChrome(lang, reply) : reply;
    }

    private async Task<BotReply> ContinueMarkPaidGuardedAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        var reply = await ContinueMarkPaidAsync(user, lang, state, update, ct);
        var still = await _state.GetAsync(user.TelegramUserId, ct);
        return still?.Wizard == WizardNames.MarkPaid ? AttachWizardChrome(lang, reply) : reply;
    }

    private BotReply AttachWizardChrome(string lang, BotReply reply)
    {
        var hasBack = reply.InlineKeyboard?
            .SelectMany(static row => row)
            .Any(static b => b.CallbackData == CallbackData.NavBack) == true;

        return new BotReply
        {
            Text = reply.Text,
            InlineKeyboard = hasBack ? reply.InlineKeyboard : WithBackInline(lang, reply.InlineKeyboard),
            ReplyKeyboard = WizardReplyKeyboard(lang),
            RemoveReplyKeyboard = reply.RemoveReplyKeyboard
        };
    }

    private async Task<BotReply> StepBackWizardAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        CancellationToken ct)
    {
        return state.Wizard switch
        {
            WizardNames.AddDebt => await StepBackAddDebtAsync(user, lang, state, ct),
            WizardNames.EditDebt => await StepBackEditDebtAsync(user, lang, state, ct),
            WizardNames.RecordPayment => await StepBackRecordPaymentAsync(user, lang, state, ct),
            WizardNames.MarkPaid => await StepBackMarkPaidAsync(user, lang, state, ct),
            _ => await ExitWizardAsync(user.TelegramUserId, lang, ct)
        };
    }

    private async Task<BotReply> StepBackEditDebtAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        CancellationToken ct)
    {
        var reply = await _editDebt.StepBackAsync(user, lang, state, ct);
        var still = await _state.GetAsync(user.TelegramUserId, ct);
        return still?.Wizard == WizardNames.EditDebt ? AttachWizardChrome(lang, reply) : reply;
    }

    private async Task<BotReply> ExitWizardAsync(long telegramUserId, string lang, CancellationToken ct)
    {
        await _state.ClearAsync(telegramUserId, ct);
        return new BotReply
        {
            Text = _localizer.Get(LocaleKeys.SteppedBack, lang) + "\n" + _localizer.Get(LocaleKeys.MainMenu, lang),
            ReplyKeyboard = MainReplyKeyboard(lang)
        };
    }

    private async Task<BotReply> StepBackAddDebtAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        CancellationToken ct)
    {
        var previous = state.Step switch
        {
            WizardSteps.Debtor => null,
            WizardSteps.Amount => WizardSteps.Debtor,
            WizardSteps.Currency => WizardSteps.Amount,
            WizardSteps.BorrowedOn => WizardSteps.Currency,
            WizardSteps.DueOn => WizardSteps.BorrowedOn,
            WizardSteps.Interest => WizardSteps.DueOn,
            WizardSteps.FixedFee => WizardSteps.Interest,
            WizardSteps.Percent => WizardSteps.Interest,
            WizardSteps.Notes => WizardSteps.Interest,
            WizardSteps.Confirm => WizardSteps.Notes,
            _ => null
        };

        if (previous is null)
        {
            return await ExitWizardAsync(user.TelegramUserId, lang, ct);
        }

        switch (state.Step)
        {
            case WizardSteps.Amount:
                state.Data.Remove("DisplayName");
                state.Data.Remove("Username");
                break;
            case WizardSteps.Currency:
                state.Data.Remove("Amount");
                break;
            case WizardSteps.BorrowedOn:
                state.Data.Remove("Currency");
                break;
            case WizardSteps.DueOn:
                state.Data.Remove("BorrowedOn");
                break;
            case WizardSteps.Interest:
                state.Data.Remove("DueOn");
                break;
            case WizardSteps.FixedFee:
            case WizardSteps.Percent:
            case WizardSteps.Notes:
                state.Data.Remove("InterestType");
                state.Data.Remove("InterestRate");
                state.Data.Remove("FeeAmount");
                break;
            case WizardSteps.Confirm:
                state.Data.Remove("Notes");
                break;
        }

        state.Step = previous;
        await _state.SetAsync(user.TelegramUserId, state, ct: ct);
        var prompt = await PromptAddDebtStepAsync(user, lang, state, ct);
        return new BotReply
        {
            Text = _localizer.Get(LocaleKeys.SteppedBack, lang) + "\n\n" + prompt.Text,
            InlineKeyboard = prompt.InlineKeyboard,
            ReplyKeyboard = WizardReplyKeyboard(lang)
        };
    }

    private async Task<BotReply> PromptAddDebtStepAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        CancellationToken ct)
    {
        switch (state.Step)
        {
            case WizardSteps.Debtor:
                return await AskDebtorPromptAsync(user.TelegramUserId, lang, ct);
            case WizardSteps.Amount:
            {
                var ask = _localizer.Get(LocaleKeys.AddDebtAskAmount, lang);
                if (state.Data.TryGetValue("DisplayName", out var displayName))
                {
                    state.Data.TryGetValue("Username", out var username);
                    var today = DateOnly.FromDateTime(DateTime.UtcNow);
                    var trust = await _debts.GetLendingTrustAsync(
                        user.TelegramUserId,
                        displayName,
                        username,
                        today,
                        ct);
                    ask = $"{FormatLendingTrust(trust, lang)}\n\n{ask}";
                }

                return WithWizardChrome(lang, ask);
            }
            case WizardSteps.Currency:
                return WithWizardChrome(
                    lang,
                    _localizer.Get(LocaleKeys.AddDebtAskCurrency, lang),
                    CurrencyKeyboard());
            case WizardSteps.BorrowedOn:
                return WithWizardChrome(
                    lang,
                    _localizer.Get(LocaleKeys.AddDebtAskBorrowedOn, lang),
                    DateInline(lang));
            case WizardSteps.DueOn:
                return WithWizardChrome(
                    lang,
                    _localizer.Get(LocaleKeys.AddDebtAskDueOn, lang),
                    DateInline(lang));
            case WizardSteps.Interest:
                return WithWizardChrome(
                    lang,
                    _localizer.Get(LocaleKeys.AddDebtAskInterest, lang),
                    InterestKeyboard(lang));
            case WizardSteps.FixedFee:
                return WithWizardChrome(lang, _localizer.Get(LocaleKeys.AskFixedFee, lang));
            case WizardSteps.Percent:
                return WithWizardChrome(lang, _localizer.Get(LocaleKeys.AskPercent, lang));
            case WizardSteps.Notes:
                return NotesPrompt(lang);
            case WizardSteps.Confirm:
                return ConfirmAddDebt(state, lang);
            default:
                return await AskDebtorPromptAsync(user.TelegramUserId, lang, ct);
        }
    }

    private BotReply WithWizardChrome(
        string lang,
        string text,
        IReadOnlyList<IReadOnlyList<BotButton>>? inline = null) =>
        new()
        {
            Text = text,
            InlineKeyboard = WithBackInline(lang, inline),
            ReplyKeyboard = WizardReplyKeyboard(lang)
        };

    private IReadOnlyList<IReadOnlyList<BotButton>> WithBackInline(
        string lang,
        IReadOnlyList<IReadOnlyList<BotButton>>? rows)
    {
        var backRow = new[]
        {
            new BotButton
            {
                Text = _localizer.Get(LocaleKeys.NavBack, lang),
                CallbackData = CallbackData.NavBack
            }
        };

        if (rows is null || rows.Count == 0)
        {
            return [backRow];
        }

        return new[] { backRow }.Concat(rows).ToList();
    }

    private IReadOnlyList<IReadOnlyList<BotButton>> DateInline(string lang) =>
    [
        [new BotButton { Text = _localizer.Get(LocaleKeys.Today, lang), CallbackData = CallbackData.DateToday }]
    ];

    private async Task<BotReply> StartAddDebtAsync(long telegramUserId, string lang, CancellationToken ct)
    {
        await _state.SetAsync(telegramUserId, new ConversationState
        {
            Wizard = WizardNames.AddDebt,
            Step = WizardSteps.Debtor
        }, ct: ct);

        return await AskDebtorPromptAsync(telegramUserId, lang, ct);
    }

    private async Task<BotReply> AskDebtorPromptAsync(long ownerTelegramUserId, string lang, CancellationToken ct)
    {
        var reply = await AskDebtorPromptWithoutChromeAsync(ownerTelegramUserId, lang, ct);
        return WithWizardChrome(lang, reply.Text, reply.InlineKeyboard);
    }

    private async Task<BotReply> AskDebtorPromptWithoutChromeAsync(long ownerTelegramUserId, string lang, CancellationToken ct)
    {
        var debtors = await _debts.ListDebtorsAsync(ownerTelegramUserId, ct);
        return new BotReply
        {
            Text = _localizer.Get(LocaleKeys.AddDebtAskDebtor, lang),
            InlineKeyboard = DebtorKeyboard(debtors)
        };
    }

    private static IReadOnlyList<IReadOnlyList<BotButton>>? DebtorKeyboard(IReadOnlyList<DebtorListItem> debtors)
    {
        if (debtors.Count == 0)
        {
            return null;
        }

        return debtors.Select(d => new[]
        {
            new BotButton
            {
                Text = string.IsNullOrWhiteSpace(d.TelegramUsername)
                    ? d.DisplayName
                    : $"@{d.TelegramUsername}",
                CallbackData = $"{CallbackData.DebtorPrefix}{d.Id}"
            }
        }).ToList();
    }

    private async Task<BotReply> AdvanceFromDebtorAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        string displayName,
        string? username,
        CancellationToken ct)
    {
        state.Data["DisplayName"] = displayName;
        if (!string.IsNullOrWhiteSpace(username))
        {
            state.Data["Username"] = username;
        }
        else
        {
            state.Data.Remove("Username");
        }

        state.Step = WizardSteps.Amount;
        await _state.SetAsync(user.TelegramUserId, state, ct: ct);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var trust = await _debts.GetLendingTrustAsync(
            user.TelegramUserId,
            displayName,
            username,
            today,
            ct);
        var trustText = FormatLendingTrust(trust, lang);
        var askAmount = _localizer.Get(LocaleKeys.AddDebtAskAmount, lang);
        return new BotReply { Text = $"{trustText}\n\n{askAmount}" };
    }

    private async Task<BotReply> ContinueAddDebtAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        switch (state.Step)
        {
            case WizardSteps.Debtor:
            {
                if (update.CallbackData?.StartsWith(CallbackData.DebtorPrefix, StringComparison.Ordinal) == true)
                {
                    if (!Guid.TryParse(update.CallbackData[CallbackData.DebtorPrefix.Length..], out var debtorId))
                    {
                        return await AskDebtorPromptWithoutChromeAsync(user.TelegramUserId, lang, ct);
                    }

                    var debtor = await _debts.GetDebtorAsync(user.TelegramUserId, debtorId, ct);
                    if (debtor is null)
                    {
                        return await AskDebtorPromptWithoutChromeAsync(user.TelegramUserId, lang, ct);
                    }

                    return await AdvanceFromDebtorAsync(
                        user,
                        lang,
                        state,
                        debtor.DisplayName,
                        debtor.TelegramUsername,
                        ct);
                }

                var raw = update.Text?.Trim();
                if (string.IsNullOrWhiteSpace(raw))
                {
                    return await AskDebtorPromptWithoutChromeAsync(user.TelegramUserId, lang, ct);
                }

                string? username = null;
                string displayName;
                if (raw.StartsWith('@'))
                {
                    username = raw.TrimStart('@');
                    displayName = username;
                }
                else
                {
                    displayName = raw;
                }

                return await AdvanceFromDebtorAsync(user, lang, state, displayName, username, ct);
            }
            case WizardSteps.Amount:
            {
                if (!TryParseAmount(update.Text, out var amount))
                {
                    return new BotReply { Text = _localizer.Get(LocaleKeys.InvalidAmount, lang) };
                }

                state.Data["Amount"] = amount.ToString(CultureInfo.InvariantCulture);
                state.Step = WizardSteps.Currency;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return new BotReply
                {
                    Text = _localizer.Get(LocaleKeys.AddDebtAskCurrency, lang),
                    InlineKeyboard = CurrencyKeyboard()
                };
            }
            case WizardSteps.Currency:
            {
                var currency = update.CallbackData?.StartsWith(CallbackData.CurrencyPrefix) == true
                    ? update.CallbackData[CallbackData.CurrencyPrefix.Length..]
                    : update.Text;

                if (!Enum.TryParse<CurrencyCode>(currency, true, out var code))
                {
                    return new BotReply
                    {
                        Text = _localizer.Get(LocaleKeys.AddDebtAskCurrency, lang),
                        InlineKeyboard = CurrencyKeyboard()
                    };
                }

                state.Data["Currency"] = code.ToString();
                state.Step = WizardSteps.BorrowedOn;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return new BotReply
                {
                    Text = _localizer.Get(LocaleKeys.AddDebtAskBorrowedOn, lang),
                    InlineKeyboard =
                    [
                        [new BotButton { Text = _localizer.Get(LocaleKeys.Today, lang), CallbackData = CallbackData.DateToday }]
                    ]
                };
            }
            case WizardSteps.BorrowedOn:
            {
                if (!TryParseDate(update, out var date))
                {
                    return new BotReply
                    {
                        Text = _localizer.Get(LocaleKeys.InvalidDate, lang),
                        InlineKeyboard =
                        [
                            [new BotButton { Text = _localizer.Get(LocaleKeys.Today, lang), CallbackData = CallbackData.DateToday }]
                        ]
                    };
                }

                state.Data["BorrowedOn"] = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                state.Step = WizardSteps.DueOn;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return new BotReply
                {
                    Text = _localizer.Get(LocaleKeys.AddDebtAskDueOn, lang),
                    InlineKeyboard =
                    [
                        [new BotButton { Text = _localizer.Get(LocaleKeys.Today, lang), CallbackData = CallbackData.DateToday }]
                    ]
                };
            }
            case WizardSteps.DueOn:
            {
                if (!TryParseDate(update, out var date))
                {
                    return new BotReply
                    {
                        Text = _localizer.Get(LocaleKeys.InvalidDate, lang),
                        InlineKeyboard =
                        [
                            [new BotButton { Text = _localizer.Get(LocaleKeys.Today, lang), CallbackData = CallbackData.DateToday }]
                        ]
                    };
                }

                state.Data["DueOn"] = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                state.Step = WizardSteps.Interest;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return new BotReply
                {
                    Text = _localizer.Get(LocaleKeys.AddDebtAskInterest, lang),
                    InlineKeyboard = InterestKeyboard(lang)
                };
            }
            case WizardSteps.Interest:
            {
                if (update.CallbackData == CallbackData.UseDefaultsInterest)
                {
                    state.Data["InterestType"] = user.DefaultInterestType.ToString();
                    state.Data["InterestRate"] = user.DefaultInterestRate.ToString(CultureInfo.InvariantCulture);
                    state.Data["FeeAmount"] = user.DefaultFeeAmount.ToString(CultureInfo.InvariantCulture);
                    state.Step = WizardSteps.Notes;
                    await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                    return NotesPrompt(lang);
                }

                var interestRaw = update.CallbackData?.StartsWith(CallbackData.InterestPrefix) == true
                    ? update.CallbackData[CallbackData.InterestPrefix.Length..]
                    : update.Text;

                if (!Enum.TryParse<InterestType>(interestRaw, true, out var interestType))
                {
                    return new BotReply
                    {
                        Text = _localizer.Get(LocaleKeys.AddDebtAskInterest, lang),
                        InlineKeyboard = InterestKeyboard(lang)
                    };
                }

                state.Data["InterestType"] = interestType.ToString();
                if (interestType == InterestType.FixedFee)
                {
                    state.Step = WizardSteps.FixedFee;
                    await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                    return new BotReply { Text = _localizer.Get(LocaleKeys.AskFixedFee, lang) };
                }

                if (interestType == InterestType.PercentOfPrincipal)
                {
                    state.Step = WizardSteps.Percent;
                    await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                    return new BotReply { Text = _localizer.Get(LocaleKeys.AskPercent, lang) };
                }

                state.Data["InterestRate"] = "0";
                state.Data["FeeAmount"] = "0";
                state.Step = WizardSteps.Notes;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return NotesPrompt(lang);
            }
            case WizardSteps.FixedFee:
            {
                if (!TryParseAmount(update.Text, out var fee))
                {
                    return new BotReply { Text = _localizer.Get(LocaleKeys.InvalidAmount, lang) };
                }

                state.Data["FeeAmount"] = fee.ToString(CultureInfo.InvariantCulture);
                state.Data["InterestRate"] = "0";
                state.Step = WizardSteps.Notes;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return NotesPrompt(lang);
            }
            case WizardSteps.Percent:
            {
                if (!TryParseAmount(update.Text, out var rate))
                {
                    return new BotReply { Text = _localizer.Get(LocaleKeys.InvalidAmount, lang) };
                }

                state.Data["InterestRate"] = rate.ToString(CultureInfo.InvariantCulture);
                state.Data["FeeAmount"] = "0";
                state.Step = WizardSteps.Notes;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return NotesPrompt(lang);
            }
            case WizardSteps.Notes:
            {
                if (update.CallbackData == CallbackData.SkipNotes)
                {
                    state.Data["Notes"] = string.Empty;
                }
                else
                {
                    state.Data["Notes"] = update.Text?.Trim() ?? string.Empty;
                }

                state.Step = WizardSteps.Confirm;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return ConfirmAddDebt(state, lang);
            }
            case WizardSteps.Confirm:
            {
                if (update.CallbackData != CallbackData.ConfirmAdd)
                {
                    return ConfirmAddDebt(state, lang);
                }

                var debt = await _debts.CreateDebtAsync(
                    user.TelegramUserId,
                    state.Data["DisplayName"],
                    state.Data.GetValueOrDefault("Username"),
                    decimal.Parse(state.Data["Amount"], CultureInfo.InvariantCulture),
                    Enum.Parse<CurrencyCode>(state.Data["Currency"]),
                    DateOnly.Parse(state.Data["BorrowedOn"], CultureInfo.InvariantCulture),
                    DateOnly.Parse(state.Data["DueOn"], CultureInfo.InvariantCulture),
                    Enum.Parse<InterestType>(state.Data["InterestType"]),
                    decimal.Parse(state.Data.GetValueOrDefault("InterestRate") ?? "0", CultureInfo.InvariantCulture),
                    decimal.Parse(state.Data.GetValueOrDefault("FeeAmount") ?? "0", CultureInfo.InvariantCulture),
                    string.IsNullOrWhiteSpace(state.Data.GetValueOrDefault("Notes")) ? null : state.Data["Notes"],
                    ct);

                await _state.ClearAsync(user.TelegramUserId, ct);
                return new BotReply
                {
                    Text = _localizer.Get(LocaleKeys.AddDebtCreated, lang, debt.Debtor.DisplayName, debt.Principal, debt.Currency),
                    ReplyKeyboard = MainReplyKeyboard(lang)
                };
            }
            default:
                await _state.ClearAsync(user.TelegramUserId, ct);
                return WelcomeMenu(lang);
        }
    }

    private async Task<BotReply> ContinuePaymentAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        switch (state.Step)
        {
            case WizardSteps.PaymentAmount:
            {
                if (!TryParseAmount(update.Text, out var amount))
                {
                    return new BotReply { Text = _localizer.Get(LocaleKeys.InvalidAmount, lang) };
                }

                state.Data["Amount"] = amount.ToString(CultureInfo.InvariantCulture);
                state.Step = WizardSteps.PaymentMethod;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return PaymentMethodPrompt(lang);
            }
            case WizardSteps.PaymentMethod:
            {
                if (!TryParsePaymentMethod(update, out var method))
                {
                    return PaymentMethodPrompt(lang);
                }

                state.Data["Method"] = method.ToString();
                if (method == PaymentMethod.Other)
                {
                    state.Step = WizardSteps.PaymentOtherNote;
                    await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                    return PaymentOtherNotePrompt(lang);
                }

                return await FinishRecordPaymentAsync(user, lang, state, method, null, ct);
            }
            case WizardSteps.PaymentOtherNote:
            {
                var note = update.Text?.Trim();
                if (string.IsNullOrWhiteSpace(note))
                {
                    return PaymentOtherNotePrompt(lang);
                }

                if (!Enum.TryParse<PaymentMethod>(state.Data.GetValueOrDefault("Method"), out var method))
                {
                    await _state.ClearAsync(user.TelegramUserId, ct);
                    return WelcomeMenu(lang);
                }

                return await FinishRecordPaymentAsync(user, lang, state, method, note, ct);
            }
            default:
                await _state.ClearAsync(user.TelegramUserId, ct);
                return WelcomeMenu(lang);
        }
    }

    private async Task<BotReply> FinishRecordPaymentAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        PaymentMethod method,
        string? note,
        CancellationToken ct)
    {
        if (!Guid.TryParse(state.Data["DebtId"], out var debtId)
            || !decimal.TryParse(
                state.Data.GetValueOrDefault("Amount"),
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out var amount))
        {
            await _state.ClearAsync(user.TelegramUserId, ct);
            return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
        }

        var summary = await _debts.RecordPaymentAsync(user.TelegramUserId, debtId, amount, method, note, ct);
        await _state.ClearAsync(user.TelegramUserId, ct);
        if (summary is null)
        {
            return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
        }

        return new BotReply
        {
            Text = _localizer.Get(
                LocaleKeys.PaymentRecorded,
                lang,
                amount,
                summary.Currency,
                FormatPaymentMethod(method, note, lang),
                summary.Remaining,
                summary.Currency),
            ReplyKeyboard = MainReplyKeyboard(lang)
        };
    }

    private async Task<BotReply> ContinueMarkPaidAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        switch (state.Step)
        {
            case WizardSteps.PaymentMethod:
            {
                if (!TryParsePaymentMethod(update, out var method))
                {
                    return PaymentMethodPrompt(lang);
                }

                state.Data["Method"] = method.ToString();
                if (method == PaymentMethod.Other)
                {
                    state.Step = WizardSteps.PaymentOtherNote;
                    await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                    return PaymentOtherNotePrompt(lang);
                }

                return await FinishMarkPaidAsync(user, lang, state, method, null, ct);
            }
            case WizardSteps.PaymentOtherNote:
            {
                var note = update.Text?.Trim();
                if (string.IsNullOrWhiteSpace(note))
                {
                    return PaymentOtherNotePrompt(lang);
                }

                if (!Enum.TryParse<PaymentMethod>(state.Data.GetValueOrDefault("Method"), out var method))
                {
                    await _state.ClearAsync(user.TelegramUserId, ct);
                    return WelcomeMenu(lang);
                }

                return await FinishMarkPaidAsync(user, lang, state, method, note, ct);
            }
            default:
                await _state.ClearAsync(user.TelegramUserId, ct);
                return WelcomeMenu(lang);
        }
    }

    private async Task<BotReply> FinishMarkPaidAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        PaymentMethod method,
        string? note,
        CancellationToken ct)
    {
        if (!Guid.TryParse(state.Data["DebtId"], out var debtId))
        {
            await _state.ClearAsync(user.TelegramUserId, ct);
            return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
        }

        var summary = await _debts.MarkPaidAsync(user.TelegramUserId, debtId, method, note, ct);
        await _state.ClearAsync(user.TelegramUserId, ct);
        if (summary is null)
        {
            return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
        }

        return new BotReply
        {
            Text = _localizer.Get(
                LocaleKeys.DebtMarkedPaid,
                lang,
                summary.DebtorDisplayName,
                FormatPaymentMethod(method, note, lang)),
            ReplyKeyboard = MainReplyKeyboard(lang)
        };
    }

    private async Task<BotReply> StepBackRecordPaymentAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        CancellationToken ct)
    {
        switch (state.Step)
        {
            case WizardSteps.PaymentOtherNote:
                state.Data.Remove("Method");
                state.Step = WizardSteps.PaymentMethod;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return AttachWizardChrome(
                    lang,
                    new BotReply
                    {
                        Text = _localizer.Get(LocaleKeys.SteppedBack, lang) + "\n\n"
                               + _localizer.Get(LocaleKeys.PaymentAskMethod, lang),
                        InlineKeyboard = PaymentMethodKeyboard(lang)
                    });
            case WizardSteps.PaymentMethod:
                state.Data.Remove("Amount");
                state.Data.Remove("Method");
                state.Step = WizardSteps.PaymentAmount;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return AttachWizardChrome(
                    lang,
                    new BotReply
                    {
                        Text = _localizer.Get(LocaleKeys.SteppedBack, lang) + "\n\n"
                               + _localizer.Get(LocaleKeys.PaymentAskAmount, lang)
                    });
            default:
                return await ExitWizardAsync(user.TelegramUserId, lang, ct);
        }
    }

    private async Task<BotReply> StepBackMarkPaidAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        CancellationToken ct)
    {
        if (state.Step != WizardSteps.PaymentOtherNote)
        {
            return await ExitWizardAsync(user.TelegramUserId, lang, ct);
        }

        state.Data.Remove("Method");
        state.Step = WizardSteps.PaymentMethod;
        await _state.SetAsync(user.TelegramUserId, state, ct: ct);
        return AttachWizardChrome(
            lang,
            new BotReply
            {
                Text = _localizer.Get(LocaleKeys.SteppedBack, lang) + "\n\n"
                       + _localizer.Get(LocaleKeys.PaymentAskMethod, lang),
                InlineKeyboard = PaymentMethodKeyboard(lang)
            });
    }

    private BotReply PaymentMethodPrompt(string lang) =>
        new()
        {
            Text = _localizer.Get(LocaleKeys.PaymentAskMethod, lang),
            InlineKeyboard = PaymentMethodKeyboard(lang)
        };

    private BotReply PaymentOtherNotePrompt(string lang) =>
        new() { Text = _localizer.Get(LocaleKeys.PaymentAskOtherNote, lang) };

    private IReadOnlyList<IReadOnlyList<BotButton>> PaymentMethodKeyboard(string lang) =>
    [
        [
            new BotButton
            {
                Text = _localizer.Get(LocaleKeys.PaymentMethodCash, lang),
                CallbackData = CallbackData.PaymentMethodPrefix + PaymentMethod.Cash
            },
            new BotButton
            {
                Text = _localizer.Get(LocaleKeys.PaymentMethodCard, lang),
                CallbackData = CallbackData.PaymentMethodPrefix + PaymentMethod.Card
            },
            new BotButton
            {
                Text = _localizer.Get(LocaleKeys.PaymentMethodOther, lang),
                CallbackData = CallbackData.PaymentMethodPrefix + PaymentMethod.Other
            }
        ]
    ];

    private string PaymentMethodLabel(PaymentMethod method, string lang) =>
        method switch
        {
            PaymentMethod.Cash => _localizer.Get(LocaleKeys.PaymentMethodCash, lang),
            PaymentMethod.Card => _localizer.Get(LocaleKeys.PaymentMethodCard, lang),
            PaymentMethod.Other => _localizer.Get(LocaleKeys.PaymentMethodOther, lang),
            _ => throw new ArgumentOutOfRangeException(nameof(method), method, null)
        };

    private string FormatPaymentMethod(PaymentMethod method, string? note, string lang)
    {
        var label = PaymentMethodLabel(method, lang);
        return method == PaymentMethod.Other && !string.IsNullOrWhiteSpace(note)
            ? $"{label}: {note.Trim()}"
            : label;
    }

    private static bool TryParsePaymentMethod(BotUpdate update, out PaymentMethod method)
    {
        method = default;
        if (update.CallbackData?.StartsWith(CallbackData.PaymentMethodPrefix, StringComparison.Ordinal) != true)
        {
            return false;
        }

        return Enum.TryParse(update.CallbackData[CallbackData.PaymentMethodPrefix.Length..], true, out method);
    }

    private async Task<BotReply> ListDebtsAsync(long ownerId, string lang, bool forPayment, CancellationToken ct)
    {
        var debts = await _debts.ListOpenDebtsAsync(ownerId, ct);
        if (debts.Count == 0)
        {
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.NoOpenDebts, lang),
                ReplyKeyboard = MainReplyKeyboard(lang)
            };
        }

        var lines = debts.Select(d =>
            _localizer.Get(
                LocaleKeys.DebtListItem,
                lang,
                d.DebtorDisplayName,
                d.Remaining,
                d.Currency,
                d.DueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                HealthLabel(d.TrackHealth, lang)));

        var buttons = debts.Select(d => new[]
        {
            new BotButton
            {
                Text = $"{HealthEmoji(d.TrackHealth)} {d.DebtorDisplayName}: {d.Remaining} {d.Currency}",
                CallbackData = forPayment ? $"{CallbackData.PayPrefix}{d.Id}" : $"{CallbackData.DebtPrefix}{d.Id}"
            }
        }).ToList();

        return new BotReply
        {
            Text = string.Join('\n', lines),
            InlineKeyboard = buttons,
            ReplyKeyboard = MainReplyKeyboard(lang)
        };
    }

    private BotReply DebtDetails(DebtSummary summary, string lang)
    {
        var text = _localizer.Get(
            LocaleKeys.DebtListItem,
            lang,
            summary.DebtorDisplayName,
            summary.Remaining,
            summary.Currency,
            summary.DueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            HealthLabel(summary.TrackHealth, lang));

        if (summary.Payments.Count > 0)
        {
            var lines = new List<string>
            {
                text,
                string.Empty,
                _localizer.Get(LocaleKeys.PaymentHistoryHeader, lang)
            };
            lines.AddRange(summary.Payments.Select(p =>
            {
                var date = p.PaidAt.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var method = PaymentMethodLabel(p.Method, lang);
                if (!string.IsNullOrWhiteSpace(p.Note) && p.Method == PaymentMethod.Other)
                {
                    return _localizer.Get(
                        LocaleKeys.PaymentHistoryItemWithNote,
                        lang,
                        p.Amount,
                        summary.Currency,
                        method,
                        p.Note,
                        date);
                }

                return _localizer.Get(
                    LocaleKeys.PaymentHistoryItem,
                    lang,
                    p.Amount,
                    summary.Currency,
                    method,
                    date);
            }));
            text = string.Join('\n', lines);
        }

        return new BotReply
        {
            Text = text,
            InlineKeyboard = _editDebt.DebtActionKeyboard(summary, lang),
            ReplyKeyboard = MainReplyKeyboard(lang)
        };
    }

    private async Task<BotReply> PortfolioHealthAsync(long ownerId, string lang, CancellationToken ct)
    {
        var debts = await _debts.ListOpenDebtsAsync(ownerId, ct);
        if (debts.Count == 0)
        {
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.NoOpenDebts, lang),
                ReplyKeyboard = MainReplyKeyboard(lang)
            };
        }

        var offTrack = debts.Where(d => d.TrackHealth == DebtTrackHealth.OffTrack).ToList();
        var atRisk = debts.Where(d => d.TrackHealth == DebtTrackHealth.AtRisk).ToList();
        var onTrack = debts.Where(d => d.TrackHealth == DebtTrackHealth.OnTrack).ToList();
        var overall = DebtHealthEvaluator.Aggregate(debts.Select(d => d.TrackHealth));

        var lines = new List<string>
        {
            _localizer.Get(
                LocaleKeys.HealthSummary,
                lang,
                HealthLabel(overall, lang),
                offTrack.Count,
                atRisk.Count,
                onTrack.Count)
        };

        if (offTrack.Count == 0 && atRisk.Count == 0)
        {
            lines.Add(_localizer.Get(LocaleKeys.HealthAllClear, lang));
        }

        if (offTrack.Count > 0)
        {
            lines.Add(string.Empty);
            lines.Add(_localizer.Get(LocaleKeys.HealthSectionOffTrack, lang));
            lines.AddRange(offTrack.Select(d => FormatHealthDebtLine(d, lang)));
        }

        if (atRisk.Count > 0)
        {
            lines.Add(string.Empty);
            lines.Add(_localizer.Get(LocaleKeys.HealthSectionAtRisk, lang));
            lines.AddRange(atRisk.Select(d => FormatHealthDebtLine(d, lang)));
        }

        var attention = offTrack.Concat(atRisk).ToList();
        var buttons = attention.Select(d => new[]
        {
            new BotButton
            {
                Text = $"{HealthEmoji(d.TrackHealth)} {d.DebtorDisplayName}: {d.Remaining} {d.Currency}",
                CallbackData = $"{CallbackData.DebtPrefix}{d.Id}"
            }
        }).ToList();

        return new BotReply
        {
            Text = string.Join('\n', lines),
            InlineKeyboard = buttons.Count > 0 ? buttons : null,
            ReplyKeyboard = MainReplyKeyboard(lang)
        };
    }

    private string FormatHealthDebtLine(DebtSummary d, string lang) =>
        _localizer.Get(
            LocaleKeys.DebtListItem,
            lang,
            d.DebtorDisplayName,
            d.Remaining,
            d.Currency,
            d.DueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            HealthLabel(d.TrackHealth, lang));

    private string HealthLabel(DebtTrackHealth health, string lang) =>
        health switch
        {
            DebtTrackHealth.OnTrack => _localizer.Get(LocaleKeys.HealthOnTrack, lang),
            DebtTrackHealth.AtRisk => _localizer.Get(LocaleKeys.HealthAtRisk, lang),
            DebtTrackHealth.OffTrack => _localizer.Get(LocaleKeys.HealthOffTrack, lang),
            _ => throw new ArgumentOutOfRangeException(nameof(health), health, null)
        };

    private static string HealthEmoji(DebtTrackHealth health) =>
        health switch
        {
            DebtTrackHealth.OnTrack => "🟢",
            DebtTrackHealth.AtRisk => "🟡",
            DebtTrackHealth.OffTrack => "🔴",
            _ => throw new ArgumentOutOfRangeException(nameof(health), health, null)
        };

    private BotReply NotesPrompt(string lang) => WithWizardChrome(
        lang,
        _localizer.Get(LocaleKeys.AddDebtAskNotes, lang),
        [
            [new BotButton { Text = _localizer.Get(LocaleKeys.Skip, lang), CallbackData = CallbackData.SkipNotes }]
        ]);

    private BotReply ConfirmAddDebt(ConversationState state, string lang)
    {
        var text = _localizer.Get(
            LocaleKeys.AddDebtConfirm,
            lang,
            state.Data["DisplayName"],
            state.Data["Amount"],
            state.Data["Currency"],
            state.Data["BorrowedOn"],
            state.Data["DueOn"],
            state.Data["InterestType"]);

        return WithWizardChrome(
            lang,
            text,
            [
                [new BotButton { Text = _localizer.Get(LocaleKeys.Confirm, lang), CallbackData = CallbackData.ConfirmAdd }]
            ]);
    }

    private string FormatLendingTrust(LendingTrustAdvice advice, string lang)
    {
        var verdictKey = advice.Verdict switch
        {
            LendingTrustVerdict.Unknown => LocaleKeys.TrustUnknown,
            LendingTrustVerdict.WorthIt => LocaleKeys.TrustWorthIt,
            LendingTrustVerdict.Caution => LocaleKeys.TrustCaution,
            LendingTrustVerdict.NotRecommended => LocaleKeys.TrustNotRecommended,
            _ => throw new ArgumentOutOfRangeException(nameof(advice), advice.Verdict, null)
        };

        var header = _localizer.Get(
            LocaleKeys.TrustHeader,
            lang,
            _localizer.Get(verdictKey, lang));

        var lines = new List<string> { header };
        foreach (var reason in advice.Reasons)
        {
            lines.Add("• " + FormatTrustReason(reason, advice, lang));
        }

        return string.Join('\n', lines);
    }

    private string FormatTrustReason(LendingTrustReasonCode reason, LendingTrustAdvice advice, string lang) =>
        reason switch
        {
            LendingTrustReasonCode.NoHistory =>
                _localizer.Get(LocaleKeys.TrustReasonNoHistory, lang),
            LendingTrustReasonCode.HasOverdueOpen =>
                _localizer.Get(LocaleKeys.TrustReasonHasOverdueOpen, lang, advice.OverdueOpenCount),
            LendingTrustReasonCode.HasOpenDebts =>
                _localizer.Get(LocaleKeys.TrustReasonHasOpenDebts, lang, advice.OpenActiveCount),
            LendingTrustReasonCode.LateRepayments =>
                _localizer.Get(
                    LocaleKeys.TrustReasonLateRepayments,
                    lang,
                    advice.LatePaidCount,
                    advice.AverageLateDaysAmongLate ?? 0),
            LendingTrustReasonCode.StrongOnTimeHistory =>
                _localizer.Get(
                    LocaleKeys.TrustReasonStrongOnTimeHistory,
                    lang,
                    advice.OnTimePaidCount,
                    advice.PaidCount),
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, null)
        };

    private BotReply WelcomeMenu(string lang) => new()
    {
        Text = _localizer.Get(LocaleKeys.Welcome, lang) + "\n" + _localizer.Get(LocaleKeys.MainMenu, lang),
        ReplyKeyboard = MainReplyKeyboard(lang)
    };

    private BotReply MainMenu(string lang) => new()
    {
        Text = _localizer.Get(LocaleKeys.Cancelled, lang) + "\n" + _localizer.Get(LocaleKeys.MainMenu, lang),
        ReplyKeyboard = MainReplyKeyboard(lang)
    };

    private BotReply SettingsMenu(string lang) => new()
    {
        Text = _localizer.Get(LocaleKeys.SettingsMenu, lang),
        InlineKeyboard =
        [
            [
                new BotButton { Text = "English", CallbackData = CallbackData.SettingsLanguagePrefix + "en" },
                new BotButton { Text = "Українська", CallbackData = CallbackData.SettingsLanguagePrefix + "uk" }
            ],
            [
                new BotButton { Text = "₴ UAH", CallbackData = CallbackData.SettingsCurrencyPrefix + "UAH" },
                new BotButton { Text = "€ EUR", CallbackData = CallbackData.SettingsCurrencyPrefix + "EUR" },
                new BotButton { Text = "$ USD", CallbackData = CallbackData.SettingsCurrencyPrefix + "USD" }
            ],
            [
                new BotButton { Text = _localizer.Get(LocaleKeys.InterestNone, lang), CallbackData = CallbackData.SettingsInterestPrefix + InterestType.None },
                new BotButton { Text = _localizer.Get(LocaleKeys.InterestFixed, lang), CallbackData = CallbackData.SettingsInterestPrefix + InterestType.FixedFee },
                new BotButton { Text = _localizer.Get(LocaleKeys.InterestPercent, lang), CallbackData = CallbackData.SettingsInterestPrefix + InterestType.PercentOfPrincipal }
            ]
        ],
        ReplyKeyboard = MainReplyKeyboard(lang)
    };

    private IReadOnlyList<IReadOnlyList<string>> MainReplyKeyboard(string lang) =>
    [
        [_localizer.Get(LocaleKeys.MenuAddDebt, lang), _localizer.Get(LocaleKeys.MenuMyDebts, lang)],
        [_localizer.Get(LocaleKeys.MenuRecordPayment, lang), _localizer.Get(LocaleKeys.MenuHealth, lang)],
        [_localizer.Get(LocaleKeys.MenuSettings, lang)]
    ];

    private IReadOnlyList<IReadOnlyList<string>> WizardReplyKeyboard(string lang) =>
    [
        [_localizer.Get(LocaleKeys.NavBack, lang), _localizer.Get(LocaleKeys.NavCancel, lang)],
        [_localizer.Get(LocaleKeys.MenuAddDebt, lang), _localizer.Get(LocaleKeys.MenuMyDebts, lang)],
        [_localizer.Get(LocaleKeys.MenuRecordPayment, lang), _localizer.Get(LocaleKeys.MenuHealth, lang)],
        [_localizer.Get(LocaleKeys.MenuSettings, lang)]
    ];

    private IReadOnlyList<IReadOnlyList<BotButton>> CurrencyKeyboard() =>
    [
        [
            new BotButton { Text = "₴ UAH", CallbackData = CallbackData.CurrencyPrefix + "UAH" },
            new BotButton { Text = "€ EUR", CallbackData = CallbackData.CurrencyPrefix + "EUR" },
            new BotButton { Text = "$ USD", CallbackData = CallbackData.CurrencyPrefix + "USD" }
        ]
    ];

    private IReadOnlyList<IReadOnlyList<BotButton>> InterestKeyboard(string lang) =>
    [
        [
            new BotButton { Text = _localizer.Get(LocaleKeys.UseDefaults, lang), CallbackData = CallbackData.UseDefaultsInterest }
        ],
        [
            new BotButton { Text = _localizer.Get(LocaleKeys.InterestNone, lang), CallbackData = CallbackData.InterestPrefix + InterestType.None },
            new BotButton { Text = _localizer.Get(LocaleKeys.InterestFixed, lang), CallbackData = CallbackData.InterestPrefix + InterestType.FixedFee },
            new BotButton { Text = _localizer.Get(LocaleKeys.InterestPercent, lang), CallbackData = CallbackData.InterestPrefix + InterestType.PercentOfPrincipal }
        ]
    ];

    private bool MatchesMenu(string text, string lang, string key) =>
        text.Equals(_localizer.Get(key, lang), StringComparison.OrdinalIgnoreCase);

    private static bool TryParseAmount(string? text, out decimal amount)
    {
        amount = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        return decimal.TryParse(text.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out amount)
               && amount > 0;
    }

    private static bool TryParseDate(BotUpdate update, out DateOnly date)
    {
        if (update.CallbackData == CallbackData.DateToday)
        {
            date = DateOnly.FromDateTime(DateTime.UtcNow);
            return true;
        }

        return DateOnly.TryParseExact(
            update.Text?.Trim(),
            ["yyyy-MM-dd", "dd.MM.yyyy", "dd/MM/yyyy"],
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out date);
    }
}

public sealed class BotUpdate
{
    public long TelegramUserId { get; init; }
    public long ChatId { get; init; }
    public string? LanguageCode { get; init; }
    public string? Text { get; init; }
    public string? CallbackData { get; init; }
    public int? CallbackQueryId { get; init; }
    public string? CallbackQueryIdString { get; init; }
}
