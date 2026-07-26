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
    private readonly BotUi _ui;
    private readonly AddDebtWizard _addDebt;
    private readonly PaymentWizard _payment;
    private readonly EditDebtWizard _editDebt;
    private readonly PaymentCorrectionWizard _paymentCorrection;
    private readonly SettingsInterestWizard _settingsInterest;
    private readonly FindDebtsWizard _findDebts;
    private readonly InstallmentPlanWizard _installmentPlan;
    private readonly DebtorHistoryFormatter _history;

    public UpdateRouter(
        IUserService users,
        IDebtService debts,
        IConversationStateStore state,
        IBotLocalizer localizer,
        BotUi ui,
        AddDebtWizard addDebt,
        PaymentWizard payment,
        EditDebtWizard editDebt,
        PaymentCorrectionWizard paymentCorrection,
        SettingsInterestWizard settingsInterest,
        FindDebtsWizard findDebts,
        InstallmentPlanWizard installmentPlan,
        DebtorHistoryFormatter history)
    {
        _users = users;
        _debts = debts;
        _state = state;
        _localizer = localizer;
        _ui = ui;
        _addDebt = addDebt;
        _payment = payment;
        _editDebt = editDebt;
        _paymentCorrection = paymentCorrection;
        _settingsInterest = settingsInterest;
        _findDebts = findDebts;
        _installmentPlan = installmentPlan;
        _history = history;
    }

    public async Task<BotReply> HandleAsync(BotUpdate update, CancellationToken ct = default)
    {
        var user = await _users.GetOrCreateAsync(update.TelegramUserId, update.LanguageCode, ct);
        var lang = user.Language ?? update.LanguageCode ?? "uk";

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
            return await _addDebt.StartAsync(update.TelegramUserId, lang, ct);
        }

        if (MatchesMenu(text, lang, LocaleKeys.MenuMyDebts) || text.Equals("/debts", StringComparison.OrdinalIgnoreCase))
        {
            return await ListDebtsAsync(user.TelegramUserId, lang, forPayment: false, ct);
        }

        if (MatchesMenu(text, lang, LocaleKeys.MenuRecordPayment) || text.Equals("/pay", StringComparison.OrdinalIgnoreCase))
        {
            return await ListDebtsAsync(user.TelegramUserId, lang, forPayment: true, ct);
        }

        if (MatchesMenu(text, lang, LocaleKeys.MenuHistory) || text.Equals("/history", StringComparison.OrdinalIgnoreCase))
        {
            return await ListHistoryDebtorsAsync(user.TelegramUserId, lang, ct);
        }

        if (MatchesMenu(text, lang, LocaleKeys.MenuFind) || text.Equals("/find", StringComparison.OrdinalIgnoreCase))
        {
            return await StartFindAsync(user.TelegramUserId, lang, ct);
        }

        if (MatchesMenu(text, lang, LocaleKeys.MenuHealth) || text.Equals("/health", StringComparison.OrdinalIgnoreCase) ||
            text.Equals("/status", StringComparison.OrdinalIgnoreCase))
        {
            return await PortfolioHealthAsync(user.TelegramUserId, lang, ct);
        }

        if (MatchesMenu(text, lang, LocaleKeys.MenuSettings) || text.Equals("/settings", StringComparison.OrdinalIgnoreCase))
        {
            return SettingsMenu(user, lang);
        }

        return new BotReply
        {
            Text = _localizer.Get(LocaleKeys.UnknownCommand, lang),
            ReplyKeyboard = _ui.MainReplyKeyboard(lang)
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
            return await _addDebt.StartAsync(user.TelegramUserId, lang, ct);
        }

        if (data == CallbackData.MenuList)
        {
            return await ListDebtsAsync(user.TelegramUserId, lang, forPayment: false, ct);
        }

        if (data == CallbackData.MenuPay)
        {
            return await ListDebtsAsync(user.TelegramUserId, lang, forPayment: true, ct);
        }

        if (data == CallbackData.MenuHistory)
        {
            return await ListHistoryDebtorsAsync(user.TelegramUserId, lang, ct);
        }

        if (data == CallbackData.MenuFind)
        {
            return await StartFindAsync(user.TelegramUserId, lang, ct);
        }

        if (data == CallbackData.MenuHealth)
        {
            return await PortfolioHealthAsync(user.TelegramUserId, lang, ct);
        }

        if (data == CallbackData.MenuSettings || data == CallbackData.SettingsBack)
        {
            return SettingsMenu(user, lang);
        }

        if (data == CallbackData.SettingsLanguageMenu)
        {
            return SettingsLanguageMenu(lang);
        }

        if (data == CallbackData.SettingsCurrencyMenu)
        {
            return SettingsCurrencyMenu(lang);
        }

        if (data == CallbackData.SettingsInterestMenu)
        {
            return _settingsInterest.InterestTypeMenu(user, lang);
        }

        if (data == CallbackData.SettingsTimezoneMenu)
        {
            return SettingsTimezoneMenu(user, lang);
        }

        if (data == CallbackData.SettingsRemindersMenu)
        {
            return SettingsRemindersMenu(user, lang);
        }

        if (data.StartsWith(CallbackData.SettingsLanguagePrefix, StringComparison.Ordinal))
        {
            var code = data[CallbackData.SettingsLanguagePrefix.Length..];
            await _users.UpdateSettingsAsync(user.TelegramUserId, u => u.Language = code, ct);
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.LanguageSet, code),
                ReplyKeyboard = _ui.MainReplyKeyboard(code)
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
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        if (data.StartsWith(CallbackData.SettingsInterestPrefix, StringComparison.Ordinal))
        {
            var code = data[CallbackData.SettingsInterestPrefix.Length..];
            if (!Enum.TryParse<InterestType>(code, true, out var interest))
            {
                return _settingsInterest.InterestTypeMenu(user, lang);
            }

            if (interest == InterestType.FixedFee)
            {
                return await _settingsInterest.BeginFixedFeeAsync(user, lang, ct);
            }

            if (interest == InterestType.PercentOfPrincipal)
            {
                return await _settingsInterest.BeginPercentAsync(user, lang, ct);
            }

            await _users.UpdateSettingsAsync(
                user.TelegramUserId,
                u =>
                {
                    u.DefaultInterestType = InterestType.None;
                    u.DefaultFeeAmount = 0m;
                    u.DefaultInterestRate = 0m;
                },
                ct);
            user.DefaultInterestType = InterestType.None;
            user.DefaultFeeAmount = 0m;
            user.DefaultInterestRate = 0m;

            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.InterestSet, lang, _settingsInterest.FormatDefaultInterest(user, lang)),
                InlineKeyboard = _settingsInterest.SettingsRootButtons(lang),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        if (data.StartsWith(CallbackData.SettingsTimezonePrefix, StringComparison.Ordinal))
        {
            var tz = data[CallbackData.SettingsTimezonePrefix.Length..];
            if (SettingsTimeZones.IsAllowed(tz))
            {
                await _users.UpdateSettingsAsync(user.TelegramUserId, u => u.TimeZone = tz, ct);
                user.TimeZone = tz;
            }

            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.SettingsTimezoneSet, lang, user.TimeZone),
                InlineKeyboard = SettingsTimezoneRows(user, lang),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        if (data.StartsWith(CallbackData.SettingsReminderHourPrefix, StringComparison.Ordinal))
        {
            var hourText = data[CallbackData.SettingsReminderHourPrefix.Length..];
            if (int.TryParse(hourText, out var hour) && hour is >= 0 and <= 23
                && SettingsTimeZones.ReminderHourPresets.Contains(hour))
            {
                await _users.UpdateSettingsAsync(user.TelegramUserId, u => u.ReminderHourLocal = hour, ct);
                user.ReminderHourLocal = hour;
            }

            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.SettingsReminderHourSet, lang, user.ReminderHourLocal),
                InlineKeyboard = SettingsRemindersRows(user, lang),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        if (data == CallbackData.SettingsRemindersMute)
        {
            await _users.UpdateSettingsAsync(user.TelegramUserId, u => u.RemindersMuted = true, ct);
            user.RemindersMuted = true;
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.SettingsRemindersMuted, lang),
                InlineKeyboard = SettingsRemindersRows(user, lang),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        if (data == CallbackData.SettingsRemindersUnmute)
        {
            await _users.UpdateSettingsAsync(user.TelegramUserId, u => u.RemindersMuted = false, ct);
            user.RemindersMuted = false;
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.SettingsRemindersUnmuted, lang),
                InlineKeyboard = SettingsRemindersRows(user, lang),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        if (data.StartsWith(CallbackData.CancelDebtYesPrefix, StringComparison.Ordinal))
        {
            if (!Guid.TryParse(data[CallbackData.CancelDebtYesPrefix.Length..], out var debtId))
            {
                return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
            }

            var cancelled = await _debts.CancelDebtAsync(user.TelegramUserId, debtId, ct);
            if (cancelled is null)
            {
                return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotEditable, lang) };
            }

            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.DebtCancelledSuccess, lang, cancelled.DebtorDisplayName),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        if (data.StartsWith(CallbackData.CancelDebtNoPrefix, StringComparison.Ordinal))
        {
            if (!Guid.TryParse(data[CallbackData.CancelDebtNoPrefix.Length..], out var debtId))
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

        if (data.StartsWith(CallbackData.CancelDebtPrefix, StringComparison.Ordinal))
        {
            if (!Guid.TryParse(data[CallbackData.CancelDebtPrefix.Length..], out var debtId))
            {
                return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
            }

            var summary = await _debts.GetDebtAsync(user.TelegramUserId, debtId, ct);
            if (summary is null || summary.Status is DebtStatus.Paid or DebtStatus.Cancelled)
            {
                return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotEditable, lang) };
            }

            return new BotReply
            {
                Text = _localizer.Get(
                    LocaleKeys.CancelDebtConfirm,
                    lang,
                    summary.DebtorDisplayName,
                    summary.Remaining,
                    summary.Currency),
                InlineKeyboard =
                [
                    [
                        new BotButton
                        {
                            Text = _localizer.Get(LocaleKeys.CommonYes, lang),
                            CallbackData = $"{CallbackData.CancelDebtYesPrefix}{summary.Id}"
                        },
                        new BotButton
                        {
                            Text = _localizer.Get(LocaleKeys.CommonNo, lang),
                            CallbackData = $"{CallbackData.CancelDebtNoPrefix}{summary.Id}"
                        }
                    ]
                ],
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        if (data.StartsWith(CallbackData.PayPrefix, StringComparison.Ordinal))
        {
            if (!Guid.TryParse(data[CallbackData.PayPrefix.Length..], out var debtId))
            {
                return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
            }

            return await _payment.StartRecordAsync(user.TelegramUserId, debtId, lang, ct);
        }

        if (data.StartsWith(CallbackData.MarkPaidPrefix, StringComparison.Ordinal))
        {
            if (!Guid.TryParse(data[CallbackData.MarkPaidPrefix.Length..], out var debtId))
            {
                return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
            }

            return await _payment.StartMarkPaidAsync(user.TelegramUserId, debtId, lang, ct);
        }

        var editReply = await _editDebt.TryStartFromCallbackAsync(user, lang, data, ct);
        if (editReply is not null)
        {
            var still = await _state.GetAsync(user.TelegramUserId, ct);
            return still?.Wizard == WizardNames.EditDebt ? _ui.AttachWizardChrome(lang, editReply) : editReply;
        }

        var planReply = await _installmentPlan.TryStartFromCallbackAsync(user, lang, data, ct);
        if (planReply is not null)
        {
            var stillPlan = await _state.GetAsync(user.TelegramUserId, ct);
            return stillPlan?.Wizard == WizardNames.InstallmentPlan
                ? _ui.AttachWizardChrome(lang, planReply)
                : planReply;
        }

        var fixReply = await _paymentCorrection.TryStartFromCallbackAsync(user, lang, data, ct);
        if (fixReply is not null)
        {
            var stillFix = await _state.GetAsync(user.TelegramUserId, ct);
            return stillFix?.Wizard == WizardNames.PaymentCorrection
                ? _ui.AttachWizardChrome(lang, fixReply)
                : fixReply;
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

        if (data.StartsWith(CallbackData.HistoryDebtorPrefix, StringComparison.Ordinal))
        {
            if (!Guid.TryParse(data[CallbackData.HistoryDebtorPrefix.Length..], out var debtorId))
            {
                return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
            }

            return await DebtorHistoryAsync(user.TelegramUserId, debtorId, lang, ct);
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
            WizardNames.PaymentCorrection => await ContinuePaymentCorrectionGuardedAsync(user, lang, state, update, ct),
            WizardNames.Settings => await ContinueSettingsInterestGuardedAsync(user, lang, state, update, ct),
            WizardNames.FindDebts => await ContinueFindGuardedAsync(user, lang, state, update, ct),
            WizardNames.InstallmentPlan => await ContinueInstallmentPlanGuardedAsync(user, lang, state, update, ct),
            _ => WelcomeMenu(lang)
        };
    }

    private async Task<BotReply> ContinueInstallmentPlanGuardedAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        var reply = await _installmentPlan.ContinueAsync(user, lang, state, update, ct);
        var still = await _state.GetAsync(user.TelegramUserId, ct);
        return still?.Wizard == WizardNames.InstallmentPlan ? _ui.AttachWizardChrome(lang, reply) : reply;
    }

    private async Task<BotReply> ContinueFindGuardedAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        if (update.CallbackData?.StartsWith(CallbackData.DebtPrefix, StringComparison.Ordinal) == true
            && Guid.TryParse(update.CallbackData[CallbackData.DebtPrefix.Length..], out var debtId))
        {
            await _state.ClearAsync(user.TelegramUserId, ct);
            var summary = await _debts.GetDebtAsync(user.TelegramUserId, debtId, ct);
            if (summary is null)
            {
                return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
            }

            return DebtDetails(summary, lang);
        }

        var reply = await _findDebts.ContinueAsync(user, lang, state, update, ct);
        var still = await _state.GetAsync(user.TelegramUserId, ct);
        return still?.Wizard == WizardNames.FindDebts ? _ui.AttachWizardChrome(lang, reply) : reply;
    }

    private async Task<BotReply> StartFindAsync(long telegramUserId, string lang, CancellationToken ct)
    {
        var reply = await _findDebts.StartAsync(telegramUserId, lang, ct);
        return _ui.AttachWizardChrome(lang, reply);
    }

    private async Task<BotReply> ContinueSettingsInterestGuardedAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        var reply = await _settingsInterest.ContinueAsync(user, lang, state, update, ct);
        var still = await _state.GetAsync(user.TelegramUserId, ct);
        return still?.Wizard == WizardNames.Settings ? _ui.AttachWizardChrome(lang, reply) : reply;
    }

    private async Task<BotReply> ContinuePaymentCorrectionGuardedAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        var reply = await _paymentCorrection.ContinueAsync(user, lang, state, update, ct);
        var still = await _state.GetAsync(user.TelegramUserId, ct);
        return still?.Wizard == WizardNames.PaymentCorrection ? _ui.AttachWizardChrome(lang, reply) : reply;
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
        return still?.Wizard == WizardNames.EditDebt ? _ui.AttachWizardChrome(lang, reply) : reply;
    }

    private async Task<BotReply> ContinueAddDebtGuardedAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        var reply = await _addDebt.ContinueAsync(user, lang, state, update, ct);
        var still = await _state.GetAsync(user.TelegramUserId, ct);
        return still?.Wizard == WizardNames.AddDebt ? _ui.AttachWizardChrome(lang, reply) : reply;
    }

    private async Task<BotReply> ContinuePaymentGuardedAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        var reply = await _payment.ContinueRecordAsync(user, lang, state, update, ct);
        var still = await _state.GetAsync(user.TelegramUserId, ct);
        return still?.Wizard == WizardNames.RecordPayment ? _ui.AttachWizardChrome(lang, reply) : reply;
    }

    private async Task<BotReply> ContinueMarkPaidGuardedAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        var reply = await _payment.ContinueMarkPaidAsync(user, lang, state, update, ct);
        var still = await _state.GetAsync(user.TelegramUserId, ct);
        return still?.Wizard == WizardNames.MarkPaid ? _ui.AttachWizardChrome(lang, reply) : reply;
    }

    private async Task<BotReply> StepBackWizardAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        CancellationToken ct)
    {
        return state.Wizard switch
        {
            WizardNames.AddDebt => await _addDebt.StepBackAsync(user, lang, state, ct),
            WizardNames.EditDebt => await StepBackEditDebtAsync(user, lang, state, ct),
            WizardNames.RecordPayment => await _payment.StepBackRecordAsync(user, lang, state, ct),
            WizardNames.MarkPaid => await _payment.StepBackMarkPaidAsync(user, lang, state, ct),
            WizardNames.PaymentCorrection => await StepBackPaymentCorrectionAsync(user, lang, state, ct),
            WizardNames.Settings => await _settingsInterest.StepBackAsync(user, lang, ct),
            WizardNames.FindDebts => await StepBackFindAsync(user, lang, state, ct),
            WizardNames.InstallmentPlan => await StepBackInstallmentPlanAsync(user, lang, state, ct),
            _ => await ExitWizardAsync(user.TelegramUserId, lang, ct)
        };
    }

    private async Task<BotReply> StepBackInstallmentPlanAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        CancellationToken ct)
    {
        var reply = await _installmentPlan.StepBackAsync(user, lang, state, ct);
        var still = await _state.GetAsync(user.TelegramUserId, ct);
        return still?.Wizard == WizardNames.InstallmentPlan ? _ui.AttachWizardChrome(lang, reply) : reply;
    }

    private async Task<BotReply> StepBackFindAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        CancellationToken ct)
    {
        var reply = await _findDebts.StepBackAsync(user, lang, state, ct);
        var still = await _state.GetAsync(user.TelegramUserId, ct);
        if (still?.Wizard == WizardNames.FindDebts)
        {
            return _ui.AttachWizardChrome(lang, reply);
        }

        return new BotReply
        {
            Text = reply.Text,
            ReplyKeyboard = _ui.MainReplyKeyboard(lang)
        };
    }

    private async Task<BotReply> StepBackPaymentCorrectionAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        CancellationToken ct)
    {
        var reply = await _paymentCorrection.StepBackAsync(user, lang, state, ct);
        var still = await _state.GetAsync(user.TelegramUserId, ct);
        return still?.Wizard == WizardNames.PaymentCorrection ? _ui.AttachWizardChrome(lang, reply) : reply;
    }

    private async Task<BotReply> StepBackEditDebtAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        CancellationToken ct)
    {
        var reply = await _editDebt.StepBackAsync(user, lang, state, ct);
        var still = await _state.GetAsync(user.TelegramUserId, ct);
        return still?.Wizard == WizardNames.EditDebt ? _ui.AttachWizardChrome(lang, reply) : reply;
    }

    private async Task<BotReply> ExitWizardAsync(long telegramUserId, string lang, CancellationToken ct)
    {
        await _state.ClearAsync(telegramUserId, ct);
        return new BotReply
        {
            Text = _localizer.Get(LocaleKeys.SteppedBack, lang) + "\n" + _localizer.Get(LocaleKeys.MainMenu, lang),
            ReplyKeyboard = _ui.MainReplyKeyboard(lang)
        };
    }

    private async Task<BotReply> ListDebtsAsync(long ownerId, string lang, bool forPayment, CancellationToken ct)
    {
        var debts = await _debts.ListOpenDebtsAsync(ownerId, ct);
        if (debts.Count == 0)
        {
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.NoOpenDebts, lang),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        var lines = debts.Select(d =>
            _localizer.Get(
                LocaleKeys.DebtListItem,
                lang,
                d.DebtorDisplayName,
                d.Remaining,
                d.Currency,
                d.EffectiveDueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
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
            ReplyKeyboard = _ui.MainReplyKeyboard(lang)
        };
    }

    private async Task<BotReply> ListHistoryDebtorsAsync(long ownerId, string lang, CancellationToken ct)
    {
        var debtors = await _debts.ListDebtorsAsync(ownerId, ct);
        if (debtors.Count == 0)
        {
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.HistoryNoDebtors, lang),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        var buttons = debtors.Select(d =>
        {
            var label = string.IsNullOrWhiteSpace(d.TelegramUsername)
                ? d.DisplayName
                : $"{d.DisplayName} (@{d.TelegramUsername})";
            return new[]
            {
                new BotButton
                {
                    Text = label,
                    CallbackData = $"{CallbackData.HistoryDebtorPrefix}{d.Id}"
                }
            };
        }).ToList();

        return new BotReply
        {
            Text = _localizer.Get(LocaleKeys.HistoryAskDebtor, lang),
            InlineKeyboard = buttons,
            ReplyKeyboard = _ui.MainReplyKeyboard(lang)
        };
    }

    private async Task<BotReply> DebtorHistoryAsync(long ownerId, Guid debtorId, string lang, CancellationToken ct)
    {
        var debtor = await _debts.GetDebtorAsync(ownerId, debtorId, ct);
        if (debtor is null)
        {
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.DebtNotFound, lang),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        var debts = await _debts.ListDebtsForDebtorAsync(ownerId, debtorId, ct);
        var text = _history.FormatLedger(debtor, debts, lang);
        var buttons = debts.Select(d => new[]
        {
            new BotButton
            {
                Text = $"{StatusEmoji(d.Status)} {d.Remaining} {d.Currency} · {d.BorrowedOn:yyyy-MM-dd}",
                CallbackData = $"{CallbackData.DebtPrefix}{d.Id}"
            }
        }).ToList();

        return new BotReply
        {
            Text = text,
            InlineKeyboard = buttons.Count == 0 ? null : buttons,
            ReplyKeyboard = _ui.MainReplyKeyboard(lang)
        };
    }

    private static string StatusEmoji(DebtStatus status) =>
        status switch
        {
            DebtStatus.Open => "🟢",
            DebtStatus.PartiallyPaid => "🟡",
            DebtStatus.Paid => "✅",
            DebtStatus.Cancelled => "✖️",
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
        };

    private BotReply DebtDetails(DebtSummary summary, string lang)
    {
        var text = _localizer.Get(
            LocaleKeys.DebtListItem,
            lang,
            summary.DebtorDisplayName,
            summary.Remaining,
            summary.Currency,
            summary.EffectiveDueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            HealthLabel(summary.TrackHealth, lang));

        var extra = new List<string>();
        if (summary.PromisedOn is { } promised && !summary.HasInstallmentPlan)
        {
            extra.Add(_localizer.Get(
                LocaleKeys.DebtPromisedLine,
                lang,
                promised.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                summary.DueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
        }

        if (summary.HasInstallmentPlan)
        {
            extra.Add(_localizer.Get(LocaleKeys.PlanHeader, lang));
            if (summary.NextInstallmentDueOn is { } nextDue && summary.NextInstallmentAmount is { } nextAmount)
            {
                var nextSeq = summary.Installments
                    .FirstOrDefault(i => i.Status != InstallmentProgressStatus.Covered)
                    ?.Sequence ?? summary.Installments.Count;
                extra.Add(_localizer.Get(
                    LocaleKeys.PlanNext,
                    lang,
                    nextAmount,
                    summary.Currency,
                    nextDue.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    nextSeq,
                    summary.Installments.Count));
            }

            foreach (var item in summary.Installments)
            {
                var statusLabel = item.Status switch
                {
                    InstallmentProgressStatus.Covered => _localizer.Get(LocaleKeys.PlanStatusCovered, lang),
                    InstallmentProgressStatus.Partial => _localizer.Get(LocaleKeys.PlanStatusPartial, lang),
                    InstallmentProgressStatus.Unpaid => _localizer.Get(LocaleKeys.PlanStatusUnpaid, lang),
                    _ => throw new ArgumentOutOfRangeException(nameof(item.Status), item.Status, null)
                };
                extra.Add(_localizer.Get(
                    LocaleKeys.PlanItem,
                    lang,
                    item.Sequence,
                    item.Amount,
                    summary.Currency,
                    item.DueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    statusLabel));
            }
        }

        if (extra.Count > 0)
        {
            text = text + "\n" + string.Join('\n', extra);
        }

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
                var method = _ui.PaymentMethodLabel(p.Method, lang);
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
            InlineKeyboard = ActionsOrNull(_editDebt.DebtActionKeyboard(summary, lang)),
            ReplyKeyboard = _ui.MainReplyKeyboard(lang)
        };
    }

    private static IReadOnlyList<IReadOnlyList<BotButton>>? ActionsOrNull(
        IReadOnlyList<IReadOnlyList<BotButton>> actions) =>
        actions.Count == 0 ? null : actions;

    private async Task<BotReply> PortfolioHealthAsync(long ownerId, string lang, CancellationToken ct)
    {
        var debts = await _debts.ListOpenDebtsAsync(ownerId, ct);
        if (debts.Count == 0)
        {
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.NoOpenDebts, lang),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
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
            ReplyKeyboard = _ui.MainReplyKeyboard(lang)
        };
    }

    private string FormatHealthDebtLine(DebtSummary d, string lang) =>
        _localizer.Get(
            LocaleKeys.DebtListItem,
            lang,
            d.DebtorDisplayName,
            d.Remaining,
            d.Currency,
            d.EffectiveDueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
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

    private BotReply WelcomeMenu(string lang) => new()
    {
        Text = _localizer.Get(LocaleKeys.Welcome, lang) + "\n" + _localizer.Get(LocaleKeys.MainMenu, lang),
        ReplyKeyboard = _ui.MainReplyKeyboard(lang)
    };

    private BotReply MainMenu(string lang) => new()
    {
        Text = _localizer.Get(LocaleKeys.Cancelled, lang) + "\n" + _localizer.Get(LocaleKeys.MainMenu, lang),
        ReplyKeyboard = _ui.MainReplyKeyboard(lang)
    };

    private BotReply SettingsMenu(Domain.Entities.User user, string lang) => new()
    {
        Text = _localizer.Get(
            LocaleKeys.SettingsMenu,
            lang,
            user.TimeZone,
            user.ReminderHourLocal,
            user.RemindersMuted
                ? _localizer.Get(LocaleKeys.SettingsStatusMuted, lang)
                : _localizer.Get(LocaleKeys.SettingsStatusActive, lang),
            _settingsInterest.FormatDefaultInterest(user, lang)),
        InlineKeyboard = _settingsInterest.SettingsRootButtons(lang),
        ReplyKeyboard = _ui.MainReplyKeyboard(lang)
    };

    private BotReply SettingsLanguageMenu(string lang) => new()
    {
        Text = _localizer.Get(LocaleKeys.SettingsLanguage, lang),
        InlineKeyboard =
        [
            [
                new BotButton { Text = "English", CallbackData = CallbackData.SettingsLanguagePrefix + "en" },
                new BotButton { Text = "Українська", CallbackData = CallbackData.SettingsLanguagePrefix + "uk" },
                new BotButton { Text = "Суржик", CallbackData = CallbackData.SettingsLanguagePrefix + "sur" }
            ],
            [new BotButton { Text = _localizer.Get(LocaleKeys.SettingsBack, lang), CallbackData = CallbackData.SettingsBack }]
        ],
        ReplyKeyboard = _ui.MainReplyKeyboard(lang)
    };

    private BotReply SettingsCurrencyMenu(string lang) => new()
    {
        Text = _localizer.Get(LocaleKeys.SettingsCurrency, lang),
        InlineKeyboard =
        [
            [
                new BotButton { Text = "₴ UAH", CallbackData = CallbackData.SettingsCurrencyPrefix + "UAH" },
                new BotButton { Text = "€ EUR", CallbackData = CallbackData.SettingsCurrencyPrefix + "EUR" },
                new BotButton { Text = "$ USD", CallbackData = CallbackData.SettingsCurrencyPrefix + "USD" }
            ],
            [new BotButton { Text = _localizer.Get(LocaleKeys.SettingsBack, lang), CallbackData = CallbackData.SettingsBack }]
        ],
        ReplyKeyboard = _ui.MainReplyKeyboard(lang)
    };

    private BotReply SettingsTimezoneMenu(Domain.Entities.User user, string lang) => new()
    {
        Text = _localizer.Get(LocaleKeys.SettingsTimezoneMenu, lang, user.TimeZone),
        InlineKeyboard = SettingsTimezoneRows(user, lang),
        ReplyKeyboard = _ui.MainReplyKeyboard(lang)
    };

    private BotReply SettingsRemindersMenu(Domain.Entities.User user, string lang) => new()
    {
        Text = _localizer.Get(
            LocaleKeys.SettingsRemindersMenu,
            lang,
            user.ReminderHourLocal,
            user.RemindersMuted
                ? _localizer.Get(LocaleKeys.SettingsStatusMuted, lang)
                : _localizer.Get(LocaleKeys.SettingsStatusActive, lang)),
        InlineKeyboard = SettingsRemindersRows(user, lang),
        ReplyKeyboard = _ui.MainReplyKeyboard(lang)
    };

    private List<List<BotButton>> SettingsTimezoneRows(Domain.Entities.User user, string lang)
    {
        var rows = new List<List<BotButton>>();
        var current = new List<BotButton>();
        foreach (var (id, label) in SettingsTimeZones.Options)
        {
            var mark = string.Equals(user.TimeZone, id, StringComparison.Ordinal) ? "✓ " : "";
            current.Add(new BotButton
            {
                Text = mark + label,
                CallbackData = CallbackData.SettingsTimezonePrefix + id
            });
            if (current.Count < 3)
            {
                continue;
            }

            rows.Add(current);
            current = [];
        }

        if (current.Count > 0)
        {
            rows.Add(current);
        }

        rows.Add([new BotButton { Text = _localizer.Get(LocaleKeys.SettingsBack, lang), CallbackData = CallbackData.SettingsBack }]);
        return rows;
    }

    private List<List<BotButton>> SettingsRemindersRows(Domain.Entities.User user, string lang)
    {
        var hourRow = SettingsTimeZones.ReminderHourPresets
            .Select(h => new BotButton
            {
                Text = (user.ReminderHourLocal == h ? "✓ " : "") + $"{h:00}:00",
                CallbackData = CallbackData.SettingsReminderHourPrefix + h
            })
            .ToList();

        var muteCallback = user.RemindersMuted
            ? CallbackData.SettingsRemindersUnmute
            : CallbackData.SettingsRemindersMute;
        var muteLabel = user.RemindersMuted
            ? _localizer.Get(LocaleKeys.SettingsMuteOff, lang)
            : _localizer.Get(LocaleKeys.SettingsMuteOn, lang);

        return
        [
            hourRow.Take(3).ToList(),
            hourRow.Skip(3).ToList(),
            [new BotButton { Text = muteLabel, CallbackData = muteCallback }],
            [new BotButton { Text = _localizer.Get(LocaleKeys.SettingsBack, lang), CallbackData = CallbackData.SettingsBack }]
        ];
    }

    private bool MatchesMenu(string text, string lang, string key) =>
        text.Equals(_localizer.Get(key, lang), StringComparison.OrdinalIgnoreCase);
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
