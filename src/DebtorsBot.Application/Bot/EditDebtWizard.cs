using System.Globalization;
using DebtorsBot.Application.Abstractions;
using DebtorsBot.Application.Localization;
using DebtorsBot.Domain.Enums;

namespace DebtorsBot.Application.Bot;

public sealed class EditDebtWizard
{
    private readonly IDebtService _debts;
    private readonly IUserService _users;
    private readonly IConversationStateStore _state;
    private readonly IBotLocalizer _localizer;
    private readonly BotUi _ui;

    public EditDebtWizard(
        IDebtService debts,
        IUserService users,
        IConversationStateStore state,
        IBotLocalizer localizer,
        BotUi ui)
    {
        _debts = debts;
        _users = users;
        _state = state;
        _localizer = localizer;
        _ui = ui;
    }

    public async Task<BotReply?> TryStartFromCallbackAsync(
        Domain.Entities.User user,
        string lang,
        string callbackData,
        CancellationToken ct)
    {
        if (!callbackData.StartsWith(CallbackData.EditPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        if (!Guid.TryParse(callbackData[CallbackData.EditPrefix.Length..], out var debtId))
        {
            return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
        }

        var summary = await _debts.GetDebtAsync(user.TelegramUserId, debtId, ct);
        if (summary is null || summary.Status is DebtStatus.Paid or DebtStatus.Cancelled)
        {
            return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotEditable, lang) };
        }

        await _state.SetAsync(user.TelegramUserId, new ConversationState
        {
            Wizard = WizardNames.EditDebt,
            Step = WizardSteps.Menu,
            Data = { ["DebtId"] = debtId.ToString() }
        }, ct: ct);

        return EditMenu(summary, lang);
    }

    public async Task<BotReply> StepBackAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        CancellationToken ct)
    {
        if (!Guid.TryParse(state.Data.GetValueOrDefault("DebtId"), out var debtId))
        {
            await _state.ClearAsync(user.TelegramUserId, ct);
            return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
        }

        if (state.Step is WizardSteps.Menu)
        {
            await _state.ClearAsync(user.TelegramUserId, ct);
            var summary = await _debts.GetDebtAsync(user.TelegramUserId, debtId, ct);
            if (summary is null)
            {
                return new BotReply
                {
                    Text = _localizer.Get(LocaleKeys.SteppedBack, lang),
                    ReplyKeyboard = _ui.MainReplyKeyboard(lang)
                };
            }

            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.SteppedBack, lang) + "\n" +
                       _localizer.Get(
                           LocaleKeys.DebtListItem,
                           lang,
                           summary.DebtorDisplayName,
                           summary.Remaining,
                           summary.Currency,
                           summary.EffectiveDueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                           summary.TrackHealth switch
                           {
                               DebtTrackHealth.OnTrack => _localizer.Get(LocaleKeys.HealthOnTrack, lang),
                               DebtTrackHealth.AtRisk => _localizer.Get(LocaleKeys.HealthAtRisk, lang),
                               DebtTrackHealth.OffTrack => _localizer.Get(LocaleKeys.HealthOffTrack, lang),
                               _ => throw new ArgumentOutOfRangeException(nameof(summary.TrackHealth), summary.TrackHealth, null)
                           }),
                InlineKeyboard = DebtActionKeyboard(summary, lang),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        if (state.Step is WizardSteps.FixedFee or WizardSteps.Percent)
        {
            state.Step = WizardSteps.Interest;
            state.Data.Remove("InterestType");
            await _state.SetAsync(user.TelegramUserId, state, ct: ct);
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.SteppedBack, lang) + "\n\n" +
                       _localizer.Get(LocaleKeys.AddDebtAskInterest, lang),
                InlineKeyboard = _ui.InterestKeyboard(lang)
            };
        }

        state.Step = WizardSteps.Menu;
        await _state.SetAsync(user.TelegramUserId, state, ct: ct);
        var menuSummary = await _debts.GetDebtAsync(user.TelegramUserId, debtId, ct);
        if (menuSummary is null)
        {
            await _state.ClearAsync(user.TelegramUserId, ct);
            return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
        }

        var menu = EditMenu(menuSummary, lang);
        return new BotReply
        {
            Text = _localizer.Get(LocaleKeys.SteppedBack, lang) + "\n\n" + menu.Text,
            InlineKeyboard = menu.InlineKeyboard
        };
    }

    public async Task<BotReply> ContinueAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        if (!Guid.TryParse(state.Data.GetValueOrDefault("DebtId"), out var debtId))
        {
            await _state.ClearAsync(user.TelegramUserId, ct);
            return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
        }

        return state.Step switch
        {
            WizardSteps.Menu => await HandleMenuAsync(user, lang, state, debtId, update, ct),
            WizardSteps.Amount => await HandleAmountAsync(user, lang, debtId, update, ct),
            WizardSteps.Currency => await HandleCurrencyAsync(user, lang, debtId, update, ct),
            WizardSteps.BorrowedOn => await HandleBorrowedOnAsync(user, lang, debtId, update, ct),
            WizardSteps.DueOn => await HandleDueOnAsync(user, lang, debtId, update, ct),
            WizardSteps.PromisedOn => await HandlePromisedOnAsync(user, lang, debtId, update, ct),
            WizardSteps.Interest => await HandleInterestAsync(user, lang, state, debtId, update, ct),
            WizardSteps.FixedFee => await HandleFixedFeeAsync(user, lang, debtId, update, ct),
            WizardSteps.Percent => await HandlePercentAsync(user, lang, debtId, update, ct),
            WizardSteps.Notes => await HandleNotesAsync(user, lang, debtId, update, ct),
            WizardSteps.Debtor => await HandleDebtorAsync(user, lang, debtId, update, ct),
            _ => await RestartMenuAsync(user, lang, debtId, ct)
        };
    }

    private async Task<BotReply> HandleMenuAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        Guid debtId,
        BotUpdate update,
        CancellationToken ct)
    {
        var field = update.CallbackData;
        if (string.IsNullOrEmpty(field) || !field.StartsWith(CallbackData.EditFieldPrefix, StringComparison.Ordinal))
        {
            var summary = await _debts.GetDebtAsync(user.TelegramUserId, debtId, ct);
            return summary is null
                ? new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) }
                : EditMenu(summary, lang);
        }

        var key = field[CallbackData.EditFieldPrefix.Length..];
        state.Step = key switch
        {
            "amount" => WizardSteps.Amount,
            "currency" => WizardSteps.Currency,
            "borrowed" => WizardSteps.BorrowedOn,
            "due" => WizardSteps.DueOn,
            "promised" => WizardSteps.PromisedOn,
            "interest" => WizardSteps.Interest,
            "notes" => WizardSteps.Notes,
            "debtor" => WizardSteps.Debtor,
            _ => WizardSteps.Menu
        };

        if (state.Step == WizardSteps.PromisedOn)
        {
            var current = await _debts.GetDebtAsync(user.TelegramUserId, debtId, ct);
            if (current is null || current.HasInstallmentPlan)
            {
                return await RestartMenuAsync(user, lang, debtId, ct);
            }
        }

        if (state.Step == WizardSteps.Menu)
        {
            return await RestartMenuAsync(user, lang, debtId, ct);
        }

        await _state.SetAsync(user.TelegramUserId, state, ct: ct);
        return state.Step switch
        {
            WizardSteps.Amount => new BotReply { Text = _localizer.Get(LocaleKeys.AddDebtAskAmount, lang) },
            WizardSteps.Currency => new BotReply
            {
                Text = _localizer.Get(LocaleKeys.AddDebtAskCurrency, lang),
                InlineKeyboard = _ui.CurrencyKeyboard()
            },
            WizardSteps.BorrowedOn => DatePrompt(lang, LocaleKeys.AddDebtAskBorrowedOn),
            WizardSteps.DueOn => DatePrompt(lang, LocaleKeys.AddDebtAskDueOn),
            WizardSteps.PromisedOn => PromisedPrompt(lang),
            WizardSteps.Interest => new BotReply
            {
                Text = _localizer.Get(LocaleKeys.AddDebtAskInterest, lang),
                InlineKeyboard = _ui.InterestKeyboard(lang)
            },
            WizardSteps.Notes => new BotReply
            {
                Text = _localizer.Get(LocaleKeys.AddDebtAskNotes, lang),
                InlineKeyboard =
                [
                    [new BotButton { Text = _localizer.Get(LocaleKeys.Skip, lang), CallbackData = CallbackData.SkipNotes }]
                ]
            },
            WizardSteps.Debtor => new BotReply { Text = _localizer.Get(LocaleKeys.AddDebtAskDebtor, lang) },
            _ => await RestartMenuAsync(user, lang, debtId, ct)
        };
    }

    private async Task<BotReply> HandlePromisedOnAsync(
        Domain.Entities.User user, string lang, Guid debtId, BotUpdate update, CancellationToken ct)
    {
        if (update.CallbackData == CallbackData.PromisedClear)
        {
            var cleared = await _debts.SetPromisedOnAsync(user.TelegramUserId, debtId, null, ct);
            await _state.ClearAsync(user.TelegramUserId, ct);
            if (cleared is null)
            {
                return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotEditable, lang) };
            }

            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.DebtPromisedCleared, lang),
                InlineKeyboard = DebtActionKeyboard(cleared, lang),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        if (!BotInput.TryParseDate(update, UserDate.Today(user), out var date))
        {
            return PromisedPrompt(lang);
        }

        var summary = await _debts.SetPromisedOnAsync(user.TelegramUserId, debtId, date, ct);
        await _state.ClearAsync(user.TelegramUserId, ct);
        if (summary is null)
        {
            return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotEditable, lang) };
        }

        return new BotReply
        {
            Text = _localizer.Get(
                LocaleKeys.DebtPromisedSet,
                lang,
                date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            InlineKeyboard = DebtActionKeyboard(summary, lang),
            ReplyKeyboard = _ui.MainReplyKeyboard(lang)
        };
    }

    private async Task<BotReply> HandleAmountAsync(
        Domain.Entities.User user, string lang, Guid debtId, BotUpdate update, CancellationToken ct)
    {
        if (!BotInput.TryParseAmount(update.Text, out var amount))
        {
            return new BotReply { Text = _localizer.Get(LocaleKeys.InvalidAmount, lang) };
        }

        var summary = await _debts.UpdateDebtAsync(user.TelegramUserId, debtId, new DebtUpdate(Principal: amount), ct);
        return await FinishEditAsync(user.TelegramUserId, lang, summary, ct);
    }

    private async Task<BotReply> HandleCurrencyAsync(
        Domain.Entities.User user, string lang, Guid debtId, BotUpdate update, CancellationToken ct)
    {
        var raw = update.CallbackData?.StartsWith(CallbackData.CurrencyPrefix) == true
            ? update.CallbackData[CallbackData.CurrencyPrefix.Length..]
            : update.Text;

        if (!Enum.TryParse<CurrencyCode>(raw, true, out var currency))
        {
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.AddDebtAskCurrency, lang),
                InlineKeyboard = _ui.CurrencyKeyboard()
            };
        }

        var summary = await _debts.UpdateDebtAsync(user.TelegramUserId, debtId, new DebtUpdate(Currency: currency), ct);
        return await FinishEditAsync(user.TelegramUserId, lang, summary, ct);
    }

    private async Task<BotReply> HandleBorrowedOnAsync(
        Domain.Entities.User user, string lang, Guid debtId, BotUpdate update, CancellationToken ct)
    {
        if (!BotInput.TryParseDate(update, UserDate.Today(user), out var date))
        {
            return DatePrompt(lang, LocaleKeys.InvalidDate);
        }

        var summary = await _debts.UpdateDebtAsync(user.TelegramUserId, debtId, new DebtUpdate(BorrowedOn: date), ct);
        return await FinishEditAsync(user.TelegramUserId, lang, summary, ct);
    }

    private async Task<BotReply> HandleDueOnAsync(
        Domain.Entities.User user, string lang, Guid debtId, BotUpdate update, CancellationToken ct)
    {
        if (!BotInput.TryParseDate(update, UserDate.Today(user), out var date))
        {
            return DatePrompt(lang, LocaleKeys.InvalidDate);
        }

        var summary = await _debts.UpdateDebtAsync(user.TelegramUserId, debtId, new DebtUpdate(DueOn: date), ct);
        return await FinishEditAsync(user.TelegramUserId, lang, summary, ct);
    }

    private async Task<BotReply> HandleInterestAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        Guid debtId,
        BotUpdate update,
        CancellationToken ct)
    {
        if (update.CallbackData == CallbackData.UseDefaultsInterest)
        {
            var freshUser = await _users.GetOrCreateAsync(user.TelegramUserId, user.Language, ct);
            var summary = await _debts.UpdateDebtAsync(
                user.TelegramUserId,
                debtId,
                new DebtUpdate(
                    InterestType: freshUser.DefaultInterestType,
                    InterestRate: freshUser.DefaultInterestRate,
                    FeeAmount: freshUser.DefaultFeeAmount),
                ct);
            return await FinishEditAsync(user.TelegramUserId, lang, summary, ct);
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

        if (interestType == InterestType.FixedFee)
        {
            state.Step = WizardSteps.FixedFee;
            state.Data["InterestType"] = interestType.ToString();
            await _state.SetAsync(user.TelegramUserId, state, ct: ct);
            return new BotReply { Text = _localizer.Get(LocaleKeys.AskFixedFee, lang) };
        }

        if (interestType == InterestType.PercentOfPrincipal)
        {
            state.Step = WizardSteps.Percent;
            state.Data["InterestType"] = interestType.ToString();
            await _state.SetAsync(user.TelegramUserId, state, ct: ct);
            return new BotReply { Text = _localizer.Get(LocaleKeys.AskPercent, lang) };
        }

        var noneSummary = await _debts.UpdateDebtAsync(
            user.TelegramUserId,
            debtId,
            new DebtUpdate(InterestType: InterestType.None, InterestRate: 0m, FeeAmount: 0m),
            ct);
        return await FinishEditAsync(user.TelegramUserId, lang, noneSummary, ct);
    }

    private async Task<BotReply> HandleFixedFeeAsync(
        Domain.Entities.User user, string lang, Guid debtId, BotUpdate update, CancellationToken ct)
    {
        if (!BotInput.TryParseAmount(update.Text, out var fee))
        {
            return new BotReply { Text = _localizer.Get(LocaleKeys.InvalidAmount, lang) };
        }

        var summary = await _debts.UpdateDebtAsync(
            user.TelegramUserId,
            debtId,
            new DebtUpdate(InterestType: InterestType.FixedFee, InterestRate: 0m, FeeAmount: fee),
            ct);
        return await FinishEditAsync(user.TelegramUserId, lang, summary, ct);
    }

    private async Task<BotReply> HandlePercentAsync(
        Domain.Entities.User user, string lang, Guid debtId, BotUpdate update, CancellationToken ct)
    {
        if (!BotInput.TryParseAmount(update.Text, out var rate))
        {
            return new BotReply { Text = _localizer.Get(LocaleKeys.InvalidAmount, lang) };
        }

        var summary = await _debts.UpdateDebtAsync(
            user.TelegramUserId,
            debtId,
            new DebtUpdate(InterestType: InterestType.PercentOfPrincipal, InterestRate: rate, FeeAmount: 0m),
            ct);
        return await FinishEditAsync(user.TelegramUserId, lang, summary, ct);
    }

    private async Task<BotReply> HandleNotesAsync(
        Domain.Entities.User user, string lang, Guid debtId, BotUpdate update, CancellationToken ct)
    {
        var notes = update.CallbackData == CallbackData.SkipNotes
            ? null
            : update.Text?.Trim();

        var summary = await _debts.UpdateDebtAsync(
            user.TelegramUserId,
            debtId,
            new DebtUpdate(Notes: notes, UpdateNotes: true),
            ct);
        return await FinishEditAsync(user.TelegramUserId, lang, summary, ct);
    }

    private async Task<BotReply> HandleDebtorAsync(
        Domain.Entities.User user, string lang, Guid debtId, BotUpdate update, CancellationToken ct)
    {
        var raw = update.Text?.Trim();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return new BotReply { Text = _localizer.Get(LocaleKeys.AddDebtAskDebtor, lang) };
        }

        DebtUpdate patch;
        if (raw.StartsWith('@'))
        {
            var username = raw.TrimStart('@');
            patch = new DebtUpdate(
                DebtorDisplayName: username,
                DebtorTelegramUsername: username,
                UpdateDebtorUsername: true);
        }
        else
        {
            patch = new DebtUpdate(
                DebtorDisplayName: raw,
                DebtorTelegramUsername: null,
                UpdateDebtorUsername: true);
        }

        var summary = await _debts.UpdateDebtAsync(user.TelegramUserId, debtId, patch, ct);
        return await FinishEditAsync(user.TelegramUserId, lang, summary, ct);
    }

    private async Task<BotReply> FinishEditAsync(
        long telegramUserId,
        string lang,
        DebtSummary? summary,
        CancellationToken ct)
    {
        await _state.ClearAsync(telegramUserId, ct);
        if (summary is null)
        {
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.DebtNotEditable, lang),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        return new BotReply
        {
            Text = _localizer.Get(
                LocaleKeys.DebtUpdated,
                lang,
                summary.DebtorDisplayName,
                summary.Remaining,
                summary.Currency,
                summary.DueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            InlineKeyboard = DebtActionKeyboard(summary, lang),
            ReplyKeyboard = _ui.MainReplyKeyboard(lang)
        };
    }

    private async Task<BotReply> RestartMenuAsync(Domain.Entities.User user, string lang, Guid debtId, CancellationToken ct)
    {
        var summary = await _debts.GetDebtAsync(user.TelegramUserId, debtId, ct);
        if (summary is null)
        {
            await _state.ClearAsync(user.TelegramUserId, ct);
            return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
        }

        await _state.SetAsync(user.TelegramUserId, new ConversationState
        {
            Wizard = WizardNames.EditDebt,
            Step = WizardSteps.Menu,
            Data = { ["DebtId"] = debtId.ToString() }
        }, ct: ct);

        return EditMenu(summary, lang);
    }

    private BotReply EditMenu(DebtSummary summary, string lang)
    {
        var rows = new List<IReadOnlyList<BotButton>>();
        rows.Add(
        [
            new BotButton { Text = _localizer.Get(LocaleKeys.EditFieldAmount, lang), CallbackData = CallbackData.EditFieldPrefix + "amount" },
            new BotButton { Text = _localizer.Get(LocaleKeys.EditFieldCurrency, lang), CallbackData = CallbackData.EditFieldPrefix + "currency" }
        ]);
        rows.Add(
        [
            new BotButton { Text = _localizer.Get(LocaleKeys.EditFieldBorrowed, lang), CallbackData = CallbackData.EditFieldPrefix + "borrowed" },
            new BotButton { Text = _localizer.Get(LocaleKeys.EditFieldDue, lang), CallbackData = CallbackData.EditFieldPrefix + "due" }
        ]);

        if (!summary.HasInstallmentPlan)
        {
            rows.Add(
            [
                new BotButton
                {
                    Text = _localizer.Get(LocaleKeys.EditFieldPromised, lang),
                    CallbackData = CallbackData.EditFieldPrefix + "promised"
                }
            ]);
        }

        rows.Add(
        [
            new BotButton { Text = _localizer.Get(LocaleKeys.EditFieldInterest, lang), CallbackData = CallbackData.EditFieldPrefix + "interest" },
            new BotButton { Text = _localizer.Get(LocaleKeys.EditFieldNotes, lang), CallbackData = CallbackData.EditFieldPrefix + "notes" }
        ]);
        rows.Add(
        [
            new BotButton { Text = _localizer.Get(LocaleKeys.EditFieldDebtor, lang), CallbackData = CallbackData.EditFieldPrefix + "debtor" }
        ]);

        return new BotReply
        {
            Text = _localizer.Get(
                LocaleKeys.EditDebtMenu,
                lang,
                summary.DebtorDisplayName,
                summary.Principal,
                summary.Remaining,
                summary.Currency,
                summary.BorrowedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                summary.DueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                summary.InterestType,
                summary.Notes ?? "-"),
            InlineKeyboard = rows
        };
    }

    public IReadOnlyList<IReadOnlyList<BotButton>> DebtActionKeyboard(DebtSummary summary, string lang)
    {
        if (summary.Status == DebtStatus.Cancelled)
        {
            return [];
        }

        var rows = new List<IReadOnlyList<BotButton>>();

        if (summary.Status is DebtStatus.Open or DebtStatus.PartiallyPaid)
        {
            rows.Add(
            [
                new BotButton { Text = _localizer.Get(LocaleKeys.MenuRecordPayment, lang), CallbackData = $"{CallbackData.PayPrefix}{summary.Id}" },
                new BotButton { Text = _localizer.Get(LocaleKeys.MarkAsPaid, lang), CallbackData = $"{CallbackData.MarkPaidPrefix}{summary.Id}" }
            ]);
            rows.Add(
            [
                new BotButton { Text = _localizer.Get(LocaleKeys.EditDebt, lang), CallbackData = $"{CallbackData.EditPrefix}{summary.Id}" },
                new BotButton { Text = _localizer.Get(LocaleKeys.PlanButton, lang), CallbackData = $"{CallbackData.PlanPrefix}{summary.Id}" }
            ]);
        }

        if (summary.Payments.Count > 0)
        {
            rows.Add(
            [
                new BotButton
                {
                    Text = _localizer.Get(LocaleKeys.FixPayments, lang),
                    CallbackData = $"{CallbackData.FixPaymentsPrefix}{summary.Id}"
                }
            ]);
        }

        if (summary.Status is DebtStatus.Open or DebtStatus.PartiallyPaid)
        {
            rows.Add(
            [
                new BotButton
                {
                    Text = _localizer.Get(LocaleKeys.CancelDebt, lang),
                    CallbackData = $"{CallbackData.CancelDebtPrefix}{summary.Id}"
                }
            ]);
        }

        return rows;
    }

    private BotReply DatePrompt(string lang, string key) => new()
    {
        Text = _localizer.Get(key, lang),
        InlineKeyboard = _ui.DateInline(lang)
    };

    private BotReply PromisedPrompt(string lang)
    {
        var rows = new List<IReadOnlyList<BotButton>>();
        rows.AddRange(_ui.DateInline(lang));
        rows.Add(
        [
            new BotButton
            {
                Text = _localizer.Get(LocaleKeys.DebtClearPromised, lang),
                CallbackData = CallbackData.PromisedClear
            }
        ]);
        return new BotReply
        {
            Text = _localizer.Get(LocaleKeys.DebtAskPromisedOn, lang),
            InlineKeyboard = rows
        };
    }
}

internal static class BotInput
{
    public static bool TryParseAmount(string? text, out decimal amount)
    {
        amount = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        return decimal.TryParse(text.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out amount)
               && amount > 0;
    }

    public static bool TryParseDate(BotUpdate update, DateOnly today, out DateOnly date)
    {
        if (update.CallbackData == CallbackData.DateToday)
        {
            date = today;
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
