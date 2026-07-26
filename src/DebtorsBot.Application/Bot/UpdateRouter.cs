using DebtorsBot.Application.Abstractions;
using DebtorsBot.Application.Localization;

namespace DebtorsBot.Application.Bot;

public sealed class UpdateRouter
{
    private readonly IUserService _users;
    private readonly IConversationStateStore _state;
    private readonly IBotLocalizer _localizer;
    private readonly BotUi _ui;
    private readonly DebtViews _views;
    private readonly SettingsUi _settings;
    private readonly AddDebtWizard _addDebt;
    private readonly PaymentWizard _payment;
    private readonly EditDebtWizard _editDebt;
    private readonly PaymentCorrectionWizard _paymentCorrection;
    private readonly FindDebtsWizard _findDebts;
    private readonly InstallmentPlanWizard _installmentPlan;

    public UpdateRouter(
        IUserService users,
        IConversationStateStore state,
        IBotLocalizer localizer,
        BotUi ui,
        DebtViews views,
        SettingsUi settings,
        AddDebtWizard addDebt,
        PaymentWizard payment,
        EditDebtWizard editDebt,
        PaymentCorrectionWizard paymentCorrection,
        FindDebtsWizard findDebts,
        InstallmentPlanWizard installmentPlan)
    {
        _users = users;
        _state = state;
        _localizer = localizer;
        _ui = ui;
        _views = views;
        _settings = settings;
        _addDebt = addDebt;
        _payment = payment;
        _editDebt = editDebt;
        _paymentCorrection = paymentCorrection;
        _findDebts = findDebts;
        _installmentPlan = installmentPlan;
    }

    public async Task<BotReply> HandleAsync(BotUpdate update, CancellationToken ct = default)
    {
        var user = await _users.GetOrCreateAsync(update.TelegramUserId, update.LanguageCode, ct);
        var lang = user.Language ?? update.LanguageCode ?? "uk";

        if (ConversationNavigation.IsCancel(update, _localizer, lang))
        {
            await _state.ClearAsync(update.TelegramUserId, ct);
            return _ui.Cancelled(lang);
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
            return _ui.Welcome(lang);
        }

        if (MatchesMenu(text, lang, LocaleKeys.MenuAddDebt) || text.Equals("/add", StringComparison.OrdinalIgnoreCase))
        {
            return await _addDebt.StartAsync(update.TelegramUserId, lang, ct);
        }

        if (MatchesMenu(text, lang, LocaleKeys.MenuMyDebts) || text.Equals("/debts", StringComparison.OrdinalIgnoreCase))
        {
            return await _views.ListOpenAsync(user.TelegramUserId, lang, forPayment: false, ct);
        }

        if (MatchesMenu(text, lang, LocaleKeys.MenuRecordPayment) || text.Equals("/pay", StringComparison.OrdinalIgnoreCase))
        {
            return await _views.ListOpenAsync(user.TelegramUserId, lang, forPayment: true, ct);
        }

        if (MatchesMenu(text, lang, LocaleKeys.MenuHistory) || text.Equals("/history", StringComparison.OrdinalIgnoreCase))
        {
            return await _views.ListHistoryDebtorsAsync(user.TelegramUserId, lang, ct);
        }

        if (MatchesMenu(text, lang, LocaleKeys.MenuFind) || text.Equals("/find", StringComparison.OrdinalIgnoreCase))
        {
            return await StartFindAsync(user.TelegramUserId, lang, ct);
        }

        if (MatchesMenu(text, lang, LocaleKeys.MenuHealth) || text.Equals("/health", StringComparison.OrdinalIgnoreCase) ||
            text.Equals("/status", StringComparison.OrdinalIgnoreCase))
        {
            return await _views.PortfolioHealthAsync(user.TelegramUserId, lang, ct);
        }

        if (MatchesMenu(text, lang, LocaleKeys.MenuSettings) || text.Equals("/settings", StringComparison.OrdinalIgnoreCase))
        {
            return _settings.RootMenu(user, lang);
        }

        return _ui.UnknownCommand(lang);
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
            return await _views.ListOpenAsync(user.TelegramUserId, lang, forPayment: false, ct);
        }

        if (data == CallbackData.MenuPay)
        {
            return await _views.ListOpenAsync(user.TelegramUserId, lang, forPayment: true, ct);
        }

        if (data == CallbackData.MenuHistory)
        {
            return await _views.ListHistoryDebtorsAsync(user.TelegramUserId, lang, ct);
        }

        if (data == CallbackData.MenuFind)
        {
            return await StartFindAsync(user.TelegramUserId, lang, ct);
        }

        if (data == CallbackData.MenuHealth)
        {
            return await _views.PortfolioHealthAsync(user.TelegramUserId, lang, ct);
        }

        var settingsReply = await _settings.TryHandleCallbackAsync(user, lang, data, ct);
        if (settingsReply is not null)
        {
            return settingsReply;
        }

        var cancelReply = await _views.TryHandleCancelCallbackAsync(user.TelegramUserId, lang, data, ct);
        if (cancelReply is not null)
        {
            return cancelReply;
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
            return await AttachIfActiveAsync(user.TelegramUserId, lang, WizardNames.EditDebt, editReply, ct);
        }

        var planReply = await _installmentPlan.TryStartFromCallbackAsync(user, lang, data, ct);
        if (planReply is not null)
        {
            return await AttachIfActiveAsync(user.TelegramUserId, lang, WizardNames.InstallmentPlan, planReply, ct);
        }

        var fixReply = await _paymentCorrection.TryStartFromCallbackAsync(user, lang, data, ct);
        if (fixReply is not null)
        {
            return await AttachIfActiveAsync(user.TelegramUserId, lang, WizardNames.PaymentCorrection, fixReply, ct);
        }

        if (data.StartsWith(CallbackData.DebtPrefix, StringComparison.Ordinal))
        {
            if (!Guid.TryParse(data[CallbackData.DebtPrefix.Length..], out var debtId))
            {
                return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
            }

            return await _views.DetailsOrNotFoundAsync(user.TelegramUserId, debtId, lang, ct);
        }

        if (data.StartsWith(CallbackData.HistoryDebtorPrefix, StringComparison.Ordinal))
        {
            if (!Guid.TryParse(data[CallbackData.HistoryDebtorPrefix.Length..], out var debtorId))
            {
                return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
            }

            return await _views.DebtorHistoryAsync(user.TelegramUserId, debtorId, lang, ct);
        }

        return _ui.Welcome(lang);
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
            WizardNames.AddDebt => await AttachIfActiveAsync(
                user.TelegramUserId, lang, WizardNames.AddDebt,
                await _addDebt.ContinueAsync(user, lang, state, update, ct), ct),
            WizardNames.EditDebt => await AttachIfActiveAsync(
                user.TelegramUserId, lang, WizardNames.EditDebt,
                await _editDebt.ContinueAsync(user, lang, state, update, ct), ct),
            WizardNames.RecordPayment => await AttachIfActiveAsync(
                user.TelegramUserId, lang, WizardNames.RecordPayment,
                await _payment.ContinueRecordAsync(user, lang, state, update, ct), ct),
            WizardNames.MarkPaid => await AttachIfActiveAsync(
                user.TelegramUserId, lang, WizardNames.MarkPaid,
                await _payment.ContinueMarkPaidAsync(user, lang, state, update, ct), ct),
            WizardNames.PaymentCorrection => await AttachIfActiveAsync(
                user.TelegramUserId, lang, WizardNames.PaymentCorrection,
                await _paymentCorrection.ContinueAsync(user, lang, state, update, ct), ct),
            WizardNames.Settings => await AttachIfActiveAsync(
                user.TelegramUserId, lang, WizardNames.Settings,
                await _settings.ContinueInterestAsync(user, lang, state, update, ct), ct),
            WizardNames.FindDebts => await ContinueFindAsync(user, lang, state, update, ct),
            WizardNames.InstallmentPlan => await AttachIfActiveAsync(
                user.TelegramUserId, lang, WizardNames.InstallmentPlan,
                await _installmentPlan.ContinueAsync(user, lang, state, update, ct), ct),
            _ => _ui.Welcome(lang)
        };
    }

    private async Task<BotReply> ContinueFindAsync(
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
            return await _views.DetailsOrNotFoundAsync(user.TelegramUserId, debtId, lang, ct);
        }

        return await AttachIfActiveAsync(
            user.TelegramUserId,
            lang,
            WizardNames.FindDebts,
            await _findDebts.ContinueAsync(user, lang, state, update, ct),
            ct);
    }

    private async Task<BotReply> StartFindAsync(long telegramUserId, string lang, CancellationToken ct)
    {
        var reply = await _findDebts.StartAsync(telegramUserId, lang, ct);
        return _ui.AttachWizardChrome(lang, reply);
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
            WizardNames.EditDebt => await AttachIfActiveAsync(
                user.TelegramUserId, lang, WizardNames.EditDebt,
                await _editDebt.StepBackAsync(user, lang, state, ct), ct),
            WizardNames.RecordPayment => await _payment.StepBackRecordAsync(user, lang, state, ct),
            WizardNames.MarkPaid => await _payment.StepBackMarkPaidAsync(user, lang, state, ct),
            WizardNames.PaymentCorrection => await AttachIfActiveAsync(
                user.TelegramUserId, lang, WizardNames.PaymentCorrection,
                await _paymentCorrection.StepBackAsync(user, lang, state, ct), ct),
            WizardNames.Settings => await _settings.StepBackInterestAsync(user, lang, ct),
            WizardNames.FindDebts => await StepBackFindAsync(user, lang, state, ct),
            WizardNames.InstallmentPlan => await AttachIfActiveAsync(
                user.TelegramUserId, lang, WizardNames.InstallmentPlan,
                await _installmentPlan.StepBackAsync(user, lang, state, ct), ct),
            _ => await ExitWizardAsync(user.TelegramUserId, lang, ct)
        };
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

    private async Task<BotReply> AttachIfActiveAsync(
        long telegramUserId,
        string lang,
        string wizardName,
        BotReply reply,
        CancellationToken ct)
    {
        var still = await _state.GetAsync(telegramUserId, ct);
        return still?.Wizard == wizardName ? _ui.AttachWizardChrome(lang, reply) : reply;
    }

    private async Task<BotReply> ExitWizardAsync(long telegramUserId, string lang, CancellationToken ct)
    {
        await _state.ClearAsync(telegramUserId, ct);
        return _ui.SteppedBackToMenu(lang);
    }

    private bool MatchesMenu(string text, string lang, string key) =>
        text.Equals(_localizer.Get(key, lang), StringComparison.OrdinalIgnoreCase);
}
