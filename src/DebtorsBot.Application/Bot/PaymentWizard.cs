using System.Globalization;
using DebtorsBot.Application.Abstractions;
using DebtorsBot.Application.Localization;
using DebtorsBot.Domain.Enums;

namespace DebtorsBot.Application.Bot;

public sealed class PaymentWizard
{
    private readonly IDebtService _debts;
    private readonly IConversationStateStore _state;
    private readonly IBotLocalizer _localizer;
    private readonly BotUi _ui;

    public PaymentWizard(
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

    public async Task<BotReply> StartRecordAsync(long telegramUserId, Guid debtId, string lang, CancellationToken ct)
    {
        var state = new ConversationState
        {
            Wizard = WizardNames.RecordPayment,
            Step = WizardSteps.PaymentAmount,
            Data = { ["DebtId"] = debtId.ToString() }
        };
        await _state.SetAsync(telegramUserId, state, ct: ct);
        return _ui.AttachWizardChrome(lang, new BotReply { Text = _localizer.Get(LocaleKeys.PaymentAskAmount, lang) });
    }

    public async Task<BotReply> StartMarkPaidAsync(long telegramUserId, Guid debtId, string lang, CancellationToken ct)
    {
        var state = new ConversationState
        {
            Wizard = WizardNames.MarkPaid,
            Step = WizardSteps.PaymentPaidOn,
            Data = { ["DebtId"] = debtId.ToString() }
        };
        await _state.SetAsync(telegramUserId, state, ct: ct);
        return _ui.AttachWizardChrome(lang, PaidOnPrompt(lang));
    }

    public async Task<BotReply> ContinueRecordAsync(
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
                if (!BotInput.TryParseAmount(update.Text, out var amount))
                {
                    return new BotReply { Text = _localizer.Get(LocaleKeys.InvalidAmount, lang) };
                }

                state.Data["Amount"] = amount.ToString(CultureInfo.InvariantCulture);
                state.Step = WizardSteps.PaymentPaidOn;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return PaidOnPrompt(lang);
            }
            case WizardSteps.PaymentPaidOn:
            {
                if (!TryParsePaidOn(update, user, out var paidOn))
                {
                    return PaidOnPrompt(lang, invalid: true);
                }

                state.Data["PaidOn"] = paidOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                state.Step = WizardSteps.PaymentMethod;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return PaymentMethodPrompt(lang);
            }
            case WizardSteps.PaymentMethod:
            {
                if (!BotUi.TryParsePaymentMethod(update, out var method))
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

    public async Task<BotReply> ContinueMarkPaidAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        switch (state.Step)
        {
            case WizardSteps.PaymentPaidOn:
            {
                if (!TryParsePaidOn(update, user, out var paidOn))
                {
                    return PaidOnPrompt(lang, invalid: true);
                }

                state.Data["PaidOn"] = paidOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                state.Step = WizardSteps.PaymentMethod;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return PaymentMethodPrompt(lang);
            }
            case WizardSteps.PaymentMethod:
            {
                if (!BotUi.TryParsePaymentMethod(update, out var method))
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

    public async Task<BotReply> StepBackRecordAsync(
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
                return _ui.AttachWizardChrome(
                    lang,
                    new BotReply
                    {
                        Text = _localizer.Get(LocaleKeys.SteppedBack, lang) + "\n\n"
                               + _localizer.Get(LocaleKeys.PaymentAskMethod, lang),
                        InlineKeyboard = _ui.PaymentMethodKeyboard(lang)
                    });
            case WizardSteps.PaymentMethod:
                state.Data.Remove("Method");
                state.Step = WizardSteps.PaymentPaidOn;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return _ui.AttachWizardChrome(
                    lang,
                    new BotReply
                    {
                        Text = _localizer.Get(LocaleKeys.SteppedBack, lang) + "\n\n"
                               + _localizer.Get(LocaleKeys.PaymentAskPaidOn, lang),
                        InlineKeyboard = _ui.DateInline(lang)
                    });
            case WizardSteps.PaymentPaidOn:
                state.Data.Remove("PaidOn");
                state.Data.Remove("Amount");
                state.Step = WizardSteps.PaymentAmount;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return _ui.AttachWizardChrome(
                    lang,
                    new BotReply
                    {
                        Text = _localizer.Get(LocaleKeys.SteppedBack, lang) + "\n\n"
                               + _localizer.Get(LocaleKeys.PaymentAskAmount, lang)
                    });
            default:
                return await ExitAsync(user.TelegramUserId, lang, ct);
        }
    }

    public async Task<BotReply> StepBackMarkPaidAsync(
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
                return _ui.AttachWizardChrome(
                    lang,
                    new BotReply
                    {
                        Text = _localizer.Get(LocaleKeys.SteppedBack, lang) + "\n\n"
                               + _localizer.Get(LocaleKeys.PaymentAskMethod, lang),
                        InlineKeyboard = _ui.PaymentMethodKeyboard(lang)
                    });
            case WizardSteps.PaymentMethod:
                state.Data.Remove("Method");
                state.Step = WizardSteps.PaymentPaidOn;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return _ui.AttachWizardChrome(
                    lang,
                    new BotReply
                    {
                        Text = _localizer.Get(LocaleKeys.SteppedBack, lang) + "\n\n"
                               + _localizer.Get(LocaleKeys.PaymentAskPaidOn, lang),
                        InlineKeyboard = _ui.DateInline(lang)
                    });
            default:
                return await ExitAsync(user.TelegramUserId, lang, ct);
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
                out var amount)
            || !TryGetPaidOn(state, out var paidOn))
        {
            await _state.ClearAsync(user.TelegramUserId, ct);
            return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
        }

        var summary = await _debts.RecordPaymentAsync(user.TelegramUserId, debtId, amount, paidOn, method, note, ct);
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
                _ui.FormatPaymentMethod(method, note, lang),
                paidOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                summary.Remaining,
                summary.Currency),
            ReplyKeyboard = _ui.MainReplyKeyboard(lang)
        };
    }

    private async Task<BotReply> FinishMarkPaidAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        PaymentMethod method,
        string? note,
        CancellationToken ct)
    {
        if (!Guid.TryParse(state.Data["DebtId"], out var debtId)
            || !TryGetPaidOn(state, out var paidOn))
        {
            await _state.ClearAsync(user.TelegramUserId, ct);
            return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
        }

        var summary = await _debts.MarkPaidAsync(user.TelegramUserId, debtId, paidOn, method, note, ct);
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
                _ui.FormatPaymentMethod(method, note, lang),
                paidOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            ReplyKeyboard = _ui.MainReplyKeyboard(lang)
        };
    }

    private static bool TryGetPaidOn(ConversationState state, out DateOnly paidOn) =>
        DateOnly.TryParseExact(
            state.Data.GetValueOrDefault("PaidOn"),
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out paidOn);

    private static bool TryParsePaidOn(BotUpdate update, Domain.Entities.User user, out DateOnly paidOn)
    {
        var today = UserDate.Today(user);
        if (!BotInput.TryParseDate(update, today, out paidOn))
        {
            return false;
        }

        if (paidOn > today)
        {
            paidOn = default;
            return false;
        }

        return true;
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

    private BotReply PaidOnPrompt(string lang, bool invalid = false) =>
        new()
        {
            Text = invalid
                ? _localizer.Get(LocaleKeys.InvalidDate, lang)
                : _localizer.Get(LocaleKeys.PaymentAskPaidOn, lang),
            InlineKeyboard = _ui.DateInline(lang)
        };

    private BotReply PaymentMethodPrompt(string lang) =>
        new()
        {
            Text = _localizer.Get(LocaleKeys.PaymentAskMethod, lang),
            InlineKeyboard = _ui.PaymentMethodKeyboard(lang)
        };

    private BotReply PaymentOtherNotePrompt(string lang) =>
        new() { Text = _localizer.Get(LocaleKeys.PaymentAskOtherNote, lang) };

    private BotReply WelcomeMenu(string lang) => new()
    {
        Text = _localizer.Get(LocaleKeys.Welcome, lang) + "\n" + _localizer.Get(LocaleKeys.MainMenu, lang),
        ReplyKeyboard = _ui.MainReplyKeyboard(lang)
    };
}
