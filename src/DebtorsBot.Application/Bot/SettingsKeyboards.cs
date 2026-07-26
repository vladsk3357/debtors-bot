using DebtorsBot.Application.Localization;

namespace DebtorsBot.Application.Bot;

internal static class SettingsKeyboards
{
    public static IReadOnlyList<IReadOnlyList<BotButton>> Root(IBotLocalizer localizer, string lang) =>
    [
        [new BotButton { Text = localizer.Get(LocaleKeys.SettingsLanguage, lang), CallbackData = CallbackData.SettingsLanguageMenu }],
        [new BotButton { Text = localizer.Get(LocaleKeys.SettingsCurrency, lang), CallbackData = CallbackData.SettingsCurrencyMenu }],
        [new BotButton { Text = localizer.Get(LocaleKeys.SettingsInterest, lang), CallbackData = CallbackData.SettingsInterestMenu }],
        [new BotButton { Text = localizer.Get(LocaleKeys.SettingsTimezone, lang), CallbackData = CallbackData.SettingsTimezoneMenu }],
        [new BotButton { Text = localizer.Get(LocaleKeys.SettingsReminders, lang), CallbackData = CallbackData.SettingsRemindersMenu }]
    ];
}
