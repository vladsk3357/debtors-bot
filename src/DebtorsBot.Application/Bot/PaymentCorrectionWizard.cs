using System.Globalization;
using DebtorsBot.Application.Abstractions;
using DebtorsBot.Application.Localization;
using DebtorsBot.Domain.Enums;

namespace DebtorsBot.Application.Bot;

public sealed class PaymentCorrectionWizard
{
    private readonly IDebtService _debts;
    private readonly IConversationStateStore _state;
    private readonly IBotLocalizer _localizer;
    private readonly BotUi _ui;
    private readonly EditDebtWizard _editDebt;

    public PaymentCorrectionWizard(
        IDebtService debts,
        IConversationStateStore state,
        IBotLocalizer localizer,
        BotUi ui,
        EditDebtWizard editDebt)
    {
        _debts = debts;
        _state = state;
        _localizer = localizer;
        _ui = ui;
        _editDebt = editDebt;
    }

    public async Task<BotReply?> TryStartFromCallbackAsync(
        Domain.Entities.User user,
        string lang,
        string callbackData,
        CancellationToken ct)
    {
        if (!callbackData.StartsWith(CallbackData.FixPaymentsPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        if (!Guid.TryParse(callbackData[CallbackData.FixPaymentsPrefix.Length..], out var debtId))
        {
            return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
        }

        var summary = await _debts.GetDebtAsync(user.TelegramUserId, debtId, ct);
        if (summary is null)
        {
            return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
        }

        if (summary.Status == DebtStatus.Cancelled || summary.Payments.Count == 0)
        {
            return new BotReply { Text = _localizer.Get(LocaleKeys.PaymentNotEditable, lang) };
        }

        await _state.SetAsync(user.TelegramUserId, new ConversationState
        {
            Wizard = WizardNames.PaymentCorrection,
            Step = WizardSteps.SelectPayment,
            Data = { ["DebtId"] = debtId.ToString() }
        }, ct: ct);

        return SelectPaymentPrompt(summary, lang);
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

        switch (state.Step)
        {
            case WizardSteps.SelectPayment:
            {
                if (update.CallbackData is null
                    || !update.CallbackData.StartsWith(CallbackData.PaymentCorrectionPrefix, StringComparison.Ordinal)
                    || !Guid.TryParse(update.CallbackData[CallbackData.PaymentCorrectionPrefix.Length..], out var paymentId))
                {
                    var summary = await _debts.GetDebtAsync(user.TelegramUserId, debtId, ct);
                    return summary is null
                        ? new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) }
                        : SelectPaymentPrompt(summary, lang);
                }

                var debt = await _debts.GetDebtAsync(user.TelegramUserId, debtId, ct);
                var payment = debt?.Payments.FirstOrDefault(p => p.Id == paymentId);
                if (debt is null || payment is null || debt.Status == DebtStatus.Cancelled)
                {
                    await _state.ClearAsync(user.TelegramUserId, ct);
                    return new BotReply { Text = _localizer.Get(LocaleKeys.PaymentNotFound, lang) };
                }

                state.Data["PaymentId"] = paymentId.ToString();
                state.Step = WizardSteps.Menu;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return PaymentMenu(payment, debt.Currency, lang);
            }
            case WizardSteps.Menu:
            {
                if (update.CallbackData is null
                    || !update.CallbackData.StartsWith(CallbackData.PaymentCorrectionFieldPrefix, StringComparison.Ordinal))
                {
                    return await RestartMenuAsync(user, lang, debtId, state, ct);
                }

                var field = update.CallbackData[CallbackData.PaymentCorrectionFieldPrefix.Length..];
                return field switch
                {
                    "amount" => await BeginFieldAsync(user, lang, state, WizardSteps.PaymentAmount, LocaleKeys.PaymentAskAmount, null, ct),
                    "date" => await BeginFieldAsync(user, lang, state, WizardSteps.PaymentPaidOn, LocaleKeys.PaymentAskPaidOn, _ui.DateInline(lang), ct),
                    "method" => await BeginFieldAsync(user, lang, state, WizardSteps.PaymentMethod, LocaleKeys.PaymentAskMethod, _ui.PaymentMethodKeyboard(lang), ct),
                    "note" => await BeginFieldAsync(user, lang, state, WizardSteps.Notes, LocaleKeys.PaymentAskOtherNote, null, ct),
                    "delete" => await BeginDeleteConfirmAsync(user, lang, debtId, state, ct),
                    _ => await RestartMenuAsync(user, lang, debtId, state, ct)
                };
            }
            case WizardSteps.PaymentAmount:
            {
                if (!BotInput.TryParseAmount(update.Text, out var amount))
                {
                    return new BotReply { Text = _localizer.Get(LocaleKeys.InvalidAmount, lang) };
                }

                return await SaveAndFinishAsync(
                    user,
                    lang,
                    state,
                    new PaymentUpdate(Amount: amount),
                    LocaleKeys.PaymentUpdated,
                    ct);
            }
            case WizardSteps.PaymentPaidOn:
            {
                if (!TryParsePaidOn(update, user, out var paidOn))
                {
                    return new BotReply
                    {
                        Text = _localizer.Get(LocaleKeys.InvalidDate, lang),
                        InlineKeyboard = _ui.DateInline(lang)
                    };
                }

                return await SaveAndFinishAsync(
                    user,
                    lang,
                    state,
                    new PaymentUpdate(PaidOn: paidOn),
                    LocaleKeys.PaymentUpdated,
                    ct);
            }
            case WizardSteps.PaymentMethod:
            {
                if (!BotUi.TryParsePaymentMethod(update, out var method))
                {
                    return new BotReply
                    {
                        Text = _localizer.Get(LocaleKeys.PaymentAskMethod, lang),
                        InlineKeyboard = _ui.PaymentMethodKeyboard(lang)
                    };
                }

                if (method == PaymentMethod.Other)
                {
                    state.Data["Method"] = method.ToString();
                    state.Step = WizardSteps.PaymentOtherNote;
                    await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                    return new BotReply { Text = _localizer.Get(LocaleKeys.PaymentAskOtherNote, lang) };
                }

                return await SaveAndFinishAsync(
                    user,
                    lang,
                    state,
                    new PaymentUpdate(Method: method, Note: null, UpdateNote: true),
                    LocaleKeys.PaymentUpdated,
                    ct);
            }
            case WizardSteps.PaymentOtherNote:
            {
                var note = update.Text?.Trim();
                if (string.IsNullOrWhiteSpace(note))
                {
                    return new BotReply { Text = _localizer.Get(LocaleKeys.PaymentAskOtherNote, lang) };
                }

                if (!Enum.TryParse<PaymentMethod>(state.Data.GetValueOrDefault("Method"), out var method))
                {
                    method = PaymentMethod.Other;
                }

                return await SaveAndFinishAsync(
                    user,
                    lang,
                    state,
                    new PaymentUpdate(Method: method, Note: note, UpdateNote: true),
                    LocaleKeys.PaymentUpdated,
                    ct);
            }
            case WizardSteps.Notes:
            {
                var note = string.IsNullOrWhiteSpace(update.Text) ? null : update.Text.Trim();
                return await SaveAndFinishAsync(
                    user,
                    lang,
                    state,
                    new PaymentUpdate(Note: note, UpdateNote: true),
                    LocaleKeys.PaymentUpdated,
                    ct);
            }
            case WizardSteps.ConfirmDelete:
            {
                if (update.CallbackData == CallbackData.PaymentCorrectionDeleteNo)
                {
                    return await RestartMenuAsync(user, lang, debtId, state, ct);
                }

                if (update.CallbackData != CallbackData.PaymentCorrectionDeleteYes)
                {
                    return await BeginDeleteConfirmAsync(user, lang, debtId, state, ct);
                }

                if (!Guid.TryParse(state.Data.GetValueOrDefault("PaymentId"), out var paymentId))
                {
                    await _state.ClearAsync(user.TelegramUserId, ct);
                    return new BotReply { Text = _localizer.Get(LocaleKeys.PaymentNotFound, lang) };
                }

                var summary = await _debts.DeletePaymentAsync(user.TelegramUserId, paymentId, ct);
                return await FinishAsync(user.TelegramUserId, lang, summary, LocaleKeys.PaymentDeleted, ct);
            }
            default:
                await _state.ClearAsync(user.TelegramUserId, ct);
                return WelcomeMenu(lang);
        }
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

        switch (state.Step)
        {
            case WizardSteps.SelectPayment:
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
                    Text = _localizer.Get(LocaleKeys.SteppedBack, lang),
                    InlineKeyboard = _editDebt.DebtActionKeyboard(summary, lang),
                    ReplyKeyboard = _ui.MainReplyKeyboard(lang)
                };
            case WizardSteps.Menu:
            case WizardSteps.ConfirmDelete:
                state.Data.Remove("PaymentId");
                state.Data.Remove("Method");
                state.Step = WizardSteps.SelectPayment;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                var debt = await _debts.GetDebtAsync(user.TelegramUserId, debtId, ct);
                return debt is null
                    ? new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) }
                    : SelectPaymentPrompt(debt, lang, steppedBack: true);
            case WizardSteps.PaymentAmount:
            case WizardSteps.PaymentPaidOn:
            case WizardSteps.PaymentMethod:
            case WizardSteps.Notes:
            case WizardSteps.PaymentOtherNote:
                state.Data.Remove("Method");
                state.Step = WizardSteps.Menu;
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return await RestartMenuAsync(user, lang, debtId, state, ct, steppedBack: true);
            default:
                await _state.ClearAsync(user.TelegramUserId, ct);
                return new BotReply
                {
                    Text = _localizer.Get(LocaleKeys.SteppedBack, lang) + "\n" + _localizer.Get(LocaleKeys.MainMenu, lang),
                    ReplyKeyboard = _ui.MainReplyKeyboard(lang)
                };
        }
    }

    private async Task<BotReply> BeginFieldAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        string step,
        string promptKey,
        IReadOnlyList<IReadOnlyList<BotButton>>? keyboard,
        CancellationToken ct)
    {
        state.Step = step;
        await _state.SetAsync(user.TelegramUserId, state, ct: ct);
        return new BotReply
        {
            Text = _localizer.Get(promptKey, lang),
            InlineKeyboard = keyboard
        };
    }

    private async Task<BotReply> BeginDeleteConfirmAsync(
        Domain.Entities.User user,
        string lang,
        Guid debtId,
        ConversationState state,
        CancellationToken ct)
    {
        if (!Guid.TryParse(state.Data.GetValueOrDefault("PaymentId"), out var paymentId))
        {
            await _state.ClearAsync(user.TelegramUserId, ct);
            return new BotReply { Text = _localizer.Get(LocaleKeys.PaymentNotFound, lang) };
        }

        var debt = await _debts.GetDebtAsync(user.TelegramUserId, debtId, ct);
        var payment = debt?.Payments.FirstOrDefault(p => p.Id == paymentId);
        if (debt is null || payment is null)
        {
            await _state.ClearAsync(user.TelegramUserId, ct);
            return new BotReply { Text = _localizer.Get(LocaleKeys.PaymentNotFound, lang) };
        }

        state.Step = WizardSteps.ConfirmDelete;
        await _state.SetAsync(user.TelegramUserId, state, ct: ct);
        return new BotReply
        {
            Text = _localizer.Get(LocaleKeys.PaymentDeleteConfirm, lang, payment.Amount, debt.Currency),
            InlineKeyboard =
            [
                [
                    new BotButton { Text = _localizer.Get(LocaleKeys.CommonYes, lang), CallbackData = CallbackData.PaymentCorrectionDeleteYes },
                    new BotButton { Text = _localizer.Get(LocaleKeys.CommonNo, lang), CallbackData = CallbackData.PaymentCorrectionDeleteNo }
                ]
            ]
        };
    }

    private async Task<BotReply> SaveAndFinishAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        PaymentUpdate update,
        string successKey,
        CancellationToken ct)
    {
        if (!Guid.TryParse(state.Data.GetValueOrDefault("PaymentId"), out var paymentId))
        {
            await _state.ClearAsync(user.TelegramUserId, ct);
            return new BotReply { Text = _localizer.Get(LocaleKeys.PaymentNotFound, lang) };
        }

        var summary = await _debts.UpdatePaymentAsync(user.TelegramUserId, paymentId, update, ct);
        return await FinishAsync(user.TelegramUserId, lang, summary, successKey, ct);
    }

    private async Task<BotReply> FinishAsync(
        long telegramUserId,
        string lang,
        DebtSummary? summary,
        string successKey,
        CancellationToken ct)
    {
        await _state.ClearAsync(telegramUserId, ct);
        if (summary is null)
        {
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.PaymentNotEditable, lang),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        return new BotReply
        {
            Text = _localizer.Get(successKey, lang, summary.Remaining, summary.Currency),
            InlineKeyboard = _editDebt.DebtActionKeyboard(summary, lang),
            ReplyKeyboard = _ui.MainReplyKeyboard(lang)
        };
    }

    private async Task<BotReply> RestartMenuAsync(
        Domain.Entities.User user,
        string lang,
        Guid debtId,
        ConversationState state,
        CancellationToken ct,
        bool steppedBack = false)
    {
        if (!Guid.TryParse(state.Data.GetValueOrDefault("PaymentId"), out var paymentId))
        {
            state.Step = WizardSteps.SelectPayment;
            await _state.SetAsync(user.TelegramUserId, state, ct: ct);
            var debtOnly = await _debts.GetDebtAsync(user.TelegramUserId, debtId, ct);
            return debtOnly is null
                ? new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) }
                : SelectPaymentPrompt(debtOnly, lang, steppedBack);
        }

        var debt = await _debts.GetDebtAsync(user.TelegramUserId, debtId, ct);
        var payment = debt?.Payments.FirstOrDefault(p => p.Id == paymentId);
        if (debt is null || payment is null)
        {
            await _state.ClearAsync(user.TelegramUserId, ct);
            return new BotReply { Text = _localizer.Get(LocaleKeys.PaymentNotFound, lang) };
        }

        state.Step = WizardSteps.Menu;
        await _state.SetAsync(user.TelegramUserId, state, ct: ct);
        var menu = PaymentMenu(payment, debt.Currency, lang);
        if (steppedBack)
        {
            menu = new BotReply
            {
                Text = _localizer.Get(LocaleKeys.SteppedBack, lang) + "\n\n" + menu.Text,
                InlineKeyboard = menu.InlineKeyboard,
                ReplyKeyboard = menu.ReplyKeyboard
            };
        }

        return menu;
    }

    private BotReply SelectPaymentPrompt(DebtSummary summary, string lang, bool steppedBack = false)
    {
        var prefix = steppedBack ? _localizer.Get(LocaleKeys.SteppedBack, lang) + "\n\n" : string.Empty;
        return new BotReply
        {
            Text = prefix + _localizer.Get(LocaleKeys.FixPaymentsSelect, lang),
            InlineKeyboard = summary.Payments
                .OrderByDescending(p => p.PaidAt)
                .Select(p => new[]
                {
                    new BotButton
                    {
                        Text = $"{p.Amount} {summary.Currency} · {_ui.PaymentMethodLabel(p.Method, lang)} · {p.PaidAt.UtcDateTime:yyyy-MM-dd}",
                        CallbackData = $"{CallbackData.PaymentCorrectionPrefix}{p.Id}"
                    }
                })
                .ToArray()
        };
    }

    private BotReply PaymentMenu(PaymentLine payment, CurrencyCode currency, string lang)
    {
        var date = payment.PaidAt.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return new BotReply
        {
            Text = _localizer.Get(
                LocaleKeys.FixPaymentsMenu,
                lang,
                payment.Amount,
                currency,
                _ui.PaymentMethodLabel(payment.Method, lang),
                date),
            InlineKeyboard =
            [
                [
                    new BotButton { Text = _localizer.Get(LocaleKeys.PaymentEditAmount, lang), CallbackData = CallbackData.PaymentCorrectionFieldPrefix + "amount" },
                    new BotButton { Text = _localizer.Get(LocaleKeys.PaymentEditDate, lang), CallbackData = CallbackData.PaymentCorrectionFieldPrefix + "date" }
                ],
                [
                    new BotButton { Text = _localizer.Get(LocaleKeys.PaymentEditMethod, lang), CallbackData = CallbackData.PaymentCorrectionFieldPrefix + "method" },
                    new BotButton { Text = _localizer.Get(LocaleKeys.PaymentEditNote, lang), CallbackData = CallbackData.PaymentCorrectionFieldPrefix + "note" }
                ],
                [
                    new BotButton { Text = _localizer.Get(LocaleKeys.PaymentDelete, lang), CallbackData = CallbackData.PaymentCorrectionFieldPrefix + "delete" }
                ]
            ]
        };
    }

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

    private BotReply WelcomeMenu(string lang) => new()
    {
        Text = _localizer.Get(LocaleKeys.Welcome, lang) + "\n" + _localizer.Get(LocaleKeys.MainMenu, lang),
        ReplyKeyboard = _ui.MainReplyKeyboard(lang)
    };
}
