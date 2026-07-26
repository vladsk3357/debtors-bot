using System.Globalization;
using DebtorsBot.Application.Abstractions;
using DebtorsBot.Application.Localization;
using DebtorsBot.Domain.Enums;

namespace DebtorsBot.Application.Bot;

public sealed class SettingsInterestWizard
{
    private readonly IUserService _users;
    private readonly IConversationStateStore _state;
    private readonly IBotLocalizer _localizer;
    private readonly BotUi _ui;

    public SettingsInterestWizard(
        IUserService users,
        IConversationStateStore state,
        IBotLocalizer localizer,
        BotUi ui)
    {
        _users = users;
        _state = state;
        _localizer = localizer;
        _ui = ui;
    }

    public async Task<BotReply> BeginFixedFeeAsync(Domain.Entities.User user, string lang, CancellationToken ct)
    {
        await _state.SetAsync(
            user.TelegramUserId,
            new ConversationState
            {
                Wizard = WizardNames.Settings,
                Step = WizardSteps.FixedFee
            },
            ct: ct);

        return _ui.AttachWizardChrome(
            lang,
            new BotReply { Text = _localizer.Get(LocaleKeys.AskFixedFee, lang) });
    }

    public async Task<BotReply> BeginPercentAsync(Domain.Entities.User user, string lang, CancellationToken ct)
    {
        await _state.SetAsync(
            user.TelegramUserId,
            new ConversationState
            {
                Wizard = WizardNames.Settings,
                Step = WizardSteps.Percent
            },
            ct: ct);

        return _ui.AttachWizardChrome(
            lang,
            new BotReply { Text = _localizer.Get(LocaleKeys.AskPercent, lang) });
    }

    public async Task<BotReply> ContinueAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        if (!BotInput.TryParseAmount(update.Text, out var amount))
        {
            var promptKey = state.Step == WizardSteps.Percent
                ? LocaleKeys.AskPercent
                : LocaleKeys.AskFixedFee;
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.InvalidAmount, lang) + "\n" + _localizer.Get(promptKey, lang)
            };
        }

        if (state.Step == WizardSteps.FixedFee)
        {
            await _users.UpdateSettingsAsync(
                user.TelegramUserId,
                u =>
                {
                    u.DefaultInterestType = InterestType.FixedFee;
                    u.DefaultFeeAmount = amount;
                    u.DefaultInterestRate = 0m;
                },
                ct);

            user.DefaultInterestType = InterestType.FixedFee;
            user.DefaultFeeAmount = amount;
            user.DefaultInterestRate = 0m;
        }
        else if (state.Step == WizardSteps.Percent)
        {
            await _users.UpdateSettingsAsync(
                user.TelegramUserId,
                u =>
                {
                    u.DefaultInterestType = InterestType.PercentOfPrincipal;
                    u.DefaultInterestRate = amount;
                    u.DefaultFeeAmount = 0m;
                },
                ct);

            user.DefaultInterestType = InterestType.PercentOfPrincipal;
            user.DefaultInterestRate = amount;
            user.DefaultFeeAmount = 0m;
        }
        else
        {
            await _state.ClearAsync(user.TelegramUserId, ct);
            return InterestTypeMenu(user, lang);
        }

        await _state.ClearAsync(user.TelegramUserId, ct);
        return new BotReply
        {
            Text = _localizer.Get(LocaleKeys.InterestSet, lang, FormatDefaultInterest(user, lang)),
            InlineKeyboard = SettingsRootButtons(lang),
            ReplyKeyboard = _ui.MainReplyKeyboard(lang)
        };
    }

    public async Task<BotReply> StepBackAsync(Domain.Entities.User user, string lang, CancellationToken ct)
    {
        await _state.ClearAsync(user.TelegramUserId, ct);
        return InterestTypeMenu(user, lang);
    }

    public BotReply InterestTypeMenu(Domain.Entities.User user, string lang) => new()
    {
        Text = _localizer.Get(LocaleKeys.SettingsInterestMenu, lang, FormatDefaultInterest(user, lang)),
        InlineKeyboard =
        [
            [
                new BotButton
                {
                    Text = _localizer.Get(LocaleKeys.InterestNone, lang),
                    CallbackData = CallbackData.SettingsInterestPrefix + InterestType.None
                },
                new BotButton
                {
                    Text = _localizer.Get(LocaleKeys.InterestFixed, lang),
                    CallbackData = CallbackData.SettingsInterestPrefix + InterestType.FixedFee
                },
                new BotButton
                {
                    Text = _localizer.Get(LocaleKeys.InterestPercent, lang),
                    CallbackData = CallbackData.SettingsInterestPrefix + InterestType.PercentOfPrincipal
                }
            ],
            [new BotButton { Text = _localizer.Get(LocaleKeys.SettingsBack, lang), CallbackData = CallbackData.SettingsBack }]
        ],
        ReplyKeyboard = _ui.MainReplyKeyboard(lang)
    };

    public string FormatDefaultInterest(Domain.Entities.User user, string lang)
    {
        return user.DefaultInterestType switch
        {
            InterestType.None => _localizer.Get(LocaleKeys.InterestNone, lang),
            InterestType.FixedFee => _localizer.Get(
                LocaleKeys.SettingsInterestSummaryFixed,
                lang,
                FormatAmount(user.DefaultFeeAmount),
                user.DefaultCurrency.ToString()),
            InterestType.PercentOfPrincipal => _localizer.Get(
                LocaleKeys.SettingsInterestSummaryPercent,
                lang,
                FormatAmount(user.DefaultInterestRate)),
            _ => throw new ArgumentOutOfRangeException(nameof(user), user.DefaultInterestType, null)
        };
    }

    public IReadOnlyList<IReadOnlyList<BotButton>> SettingsRootButtons(string lang) =>
    [
        [new BotButton { Text = _localizer.Get(LocaleKeys.SettingsLanguage, lang), CallbackData = CallbackData.SettingsLanguageMenu }],
        [new BotButton { Text = _localizer.Get(LocaleKeys.SettingsCurrency, lang), CallbackData = CallbackData.SettingsCurrencyMenu }],
        [new BotButton { Text = _localizer.Get(LocaleKeys.SettingsInterest, lang), CallbackData = CallbackData.SettingsInterestMenu }],
        [new BotButton { Text = _localizer.Get(LocaleKeys.SettingsTimezone, lang), CallbackData = CallbackData.SettingsTimezoneMenu }],
        [new BotButton { Text = _localizer.Get(LocaleKeys.SettingsReminders, lang), CallbackData = CallbackData.SettingsRemindersMenu }]
    ];

    private static string FormatAmount(decimal value) =>
        value.ToString("0.####", CultureInfo.InvariantCulture);
}
