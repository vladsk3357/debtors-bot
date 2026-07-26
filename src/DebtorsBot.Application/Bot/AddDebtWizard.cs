using System.Globalization;
using DebtorsBot.Application.Abstractions;
using DebtorsBot.Application.Localization;
using DebtorsBot.Domain.Enums;
using DebtorsBot.Domain.Services;

namespace DebtorsBot.Application.Bot;

public sealed class AddDebtWizard
{
    private readonly IDebtService _debts;
    private readonly IConversationStateStore _state;
    private readonly IBotLocalizer _localizer;
    private readonly BotUi _ui;

    public AddDebtWizard(
        IDebtService debts,
        IConversationStateStore state,
        IBotLocalizer localizer,
        BotUi ui)
    {
        _debts = debts;
        _state = state;
        _localizer = localizer;
        _ui = ui;
    }

    public async Task<BotReply> StartAsync(long telegramUserId, string lang, CancellationToken ct)
    {
        await _state.SetAsync(telegramUserId, new ConversationState
        {
            Wizard = WizardNames.AddDebt,
            Step = WizardSteps.Debtor
        }, ct: ct);

        return await AskDebtorPromptAsync(telegramUserId, lang, ct);
    }

    public async Task<BotReply> StepBackAsync(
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
            return await ExitAsync(user.TelegramUserId, lang, ct);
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
        var prompt = await PromptStepAsync(user, lang, state, ct);
        return new BotReply
        {
            Text = _localizer.Get(LocaleKeys.SteppedBack, lang) + "\n\n" + prompt.Text,
            InlineKeyboard = prompt.InlineKeyboard,
            ReplyKeyboard = _ui.WizardReplyKeyboard(lang)
        };
    }

    public async Task<BotReply> ContinueAsync(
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
                if (!BotInput.TryParseAmount(update.Text, out var amount))
                {
                    return new BotReply { Text = _localizer.Get(LocaleKeys.InvalidAmount, lang) };
                }

                state.Data["Amount"] = amount.ToString(CultureInfo.InvariantCulture);
                state.Step = WizardSteps.Currency;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return new BotReply
                {
                    Text = _localizer.Get(LocaleKeys.AddDebtAskCurrency, lang),
                    InlineKeyboard = _ui.CurrencyKeyboard()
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
                        InlineKeyboard = _ui.CurrencyKeyboard()
                    };
                }

                state.Data["Currency"] = code.ToString();
                state.Step = WizardSteps.BorrowedOn;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return new BotReply
                {
                    Text = _localizer.Get(LocaleKeys.AddDebtAskBorrowedOn, lang),
                    InlineKeyboard = _ui.DateInline(lang)
                };
            }
            case WizardSteps.BorrowedOn:
            {
                if (!BotInput.TryParseDate(update, UserDate.Today(user), out var date))
                {
                    return new BotReply
                    {
                        Text = _localizer.Get(LocaleKeys.InvalidDate, lang),
                        InlineKeyboard = _ui.DateInline(lang)
                    };
                }

                state.Data["BorrowedOn"] = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                state.Step = WizardSteps.DueOn;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return new BotReply
                {
                    Text = _localizer.Get(LocaleKeys.AddDebtAskDueOn, lang),
                    InlineKeyboard = _ui.DateInline(lang)
                };
            }
            case WizardSteps.DueOn:
            {
                if (!BotInput.TryParseDate(update, UserDate.Today(user), out var date))
                {
                    return new BotReply
                    {
                        Text = _localizer.Get(LocaleKeys.InvalidDate, lang),
                        InlineKeyboard = _ui.DateInline(lang)
                    };
                }

                state.Data["DueOn"] = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                state.Step = WizardSteps.Interest;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return new BotReply
                {
                    Text = _localizer.Get(LocaleKeys.AddDebtAskInterest, lang),
                    InlineKeyboard = _ui.InterestKeyboard(lang)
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
                    return _ui.NotesPrompt(lang);
                }

                var interestRaw = update.CallbackData?.StartsWith(CallbackData.InterestPrefix) == true
                    ? update.CallbackData[CallbackData.InterestPrefix.Length..]
                    : update.Text;

                if (!Enum.TryParse<InterestType>(interestRaw, true, out var interestType))
                {
                    return new BotReply
                    {
                        Text = _localizer.Get(LocaleKeys.AddDebtAskInterest, lang),
                        InlineKeyboard = _ui.InterestKeyboard(lang)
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
                return _ui.NotesPrompt(lang);
            }
            case WizardSteps.FixedFee:
            {
                if (!BotInput.TryParseAmount(update.Text, out var fee))
                {
                    return new BotReply { Text = _localizer.Get(LocaleKeys.InvalidAmount, lang) };
                }

                state.Data["FeeAmount"] = fee.ToString(CultureInfo.InvariantCulture);
                state.Data["InterestRate"] = "0";
                state.Step = WizardSteps.Notes;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return _ui.NotesPrompt(lang);
            }
            case WizardSteps.Percent:
            {
                if (!BotInput.TryParseAmount(update.Text, out var rate))
                {
                    return new BotReply { Text = _localizer.Get(LocaleKeys.InvalidAmount, lang) };
                }

                state.Data["InterestRate"] = rate.ToString(CultureInfo.InvariantCulture);
                state.Data["FeeAmount"] = "0";
                state.Step = WizardSteps.Notes;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return _ui.NotesPrompt(lang);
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
                    ReplyKeyboard = _ui.MainReplyKeyboard(lang)
                };
            }
            default:
                await _state.ClearAsync(user.TelegramUserId, ct);
                return new BotReply
                {
                    Text = _localizer.Get(LocaleKeys.Welcome, lang) + "\n" + _localizer.Get(LocaleKeys.MainMenu, lang),
                    ReplyKeyboard = _ui.MainReplyKeyboard(lang)
                };
        }
    }

    private async Task<BotReply> ExitAsync(long telegramUserId, string lang, CancellationToken ct)
    {
        await _state.ClearAsync(telegramUserId, ct);
        return new BotReply
        {
            Text = _localizer.Get(LocaleKeys.SteppedBack, lang) + "\n" + _localizer.Get(LocaleKeys.MainMenu, lang),
            ReplyKeyboard = _ui.MainReplyKeyboard(lang)
        };
    }

    private async Task<BotReply> PromptStepAsync(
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
                    var today = UserDate.Today(user);
                    var trust = await _debts.GetLendingTrustAsync(
                        user.TelegramUserId,
                        displayName,
                        username,
                        today,
                        ct);
                    ask = $"{FormatLendingTrust(trust, lang)}\n\n{ask}";
                }

                return _ui.WithWizardChrome(lang, ask);
            }
            case WizardSteps.Currency:
                return _ui.WithWizardChrome(
                    lang,
                    _localizer.Get(LocaleKeys.AddDebtAskCurrency, lang),
                    _ui.CurrencyKeyboard());
            case WizardSteps.BorrowedOn:
                return _ui.WithWizardChrome(
                    lang,
                    _localizer.Get(LocaleKeys.AddDebtAskBorrowedOn, lang),
                    _ui.DateInline(lang));
            case WizardSteps.DueOn:
                return _ui.WithWizardChrome(
                    lang,
                    _localizer.Get(LocaleKeys.AddDebtAskDueOn, lang),
                    _ui.DateInline(lang));
            case WizardSteps.Interest:
                return _ui.WithWizardChrome(
                    lang,
                    _localizer.Get(LocaleKeys.AddDebtAskInterest, lang),
                    _ui.InterestKeyboard(lang));
            case WizardSteps.FixedFee:
                return _ui.WithWizardChrome(lang, _localizer.Get(LocaleKeys.AskFixedFee, lang));
            case WizardSteps.Percent:
                return _ui.WithWizardChrome(lang, _localizer.Get(LocaleKeys.AskPercent, lang));
            case WizardSteps.Notes:
                return _ui.NotesPrompt(lang);
            case WizardSteps.Confirm:
                return ConfirmAddDebt(state, lang);
            default:
                return await AskDebtorPromptAsync(user.TelegramUserId, lang, ct);
        }
    }

    private async Task<BotReply> AskDebtorPromptAsync(long ownerTelegramUserId, string lang, CancellationToken ct)
    {
        var reply = await AskDebtorPromptWithoutChromeAsync(ownerTelegramUserId, lang, ct);
        return _ui.WithWizardChrome(lang, reply.Text, reply.InlineKeyboard);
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

        var today = UserDate.Today(user);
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

        return _ui.WithWizardChrome(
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
}
