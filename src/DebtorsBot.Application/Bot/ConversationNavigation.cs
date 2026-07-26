using DebtorsBot.Application.Localization;

namespace DebtorsBot.Application.Bot;

public static class ConversationNavigation
{
    public static bool IsBack(BotUpdate update, IBotLocalizer localizer, string lang)
    {
        if (update.CallbackData == CallbackData.NavBack)
        {
            return true;
        }

        var text = update.Text?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        return text.Equals("/back", StringComparison.OrdinalIgnoreCase)
               || text.Equals(localizer.Get(LocaleKeys.NavBack, lang), StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsCancel(BotUpdate update, IBotLocalizer localizer, string lang)
    {
        if (update.CallbackData == CallbackData.Cancel)
        {
            return true;
        }

        var text = update.Text?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        return text.Equals("/cancel", StringComparison.OrdinalIgnoreCase)
               || text.Equals(localizer.Get(LocaleKeys.NavCancel, lang), StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsMainMenuNavigation(BotUpdate update, IBotLocalizer localizer, string lang)
    {
        if (!string.IsNullOrEmpty(update.CallbackData))
        {
            return update.CallbackData is CallbackData.MenuAdd
                or CallbackData.MenuList
                or CallbackData.MenuPay
                or CallbackData.MenuHistory
                or CallbackData.MenuFind
                or CallbackData.MenuHealth
                or CallbackData.MenuSettings;
        }

        var text = update.Text?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        if (text.StartsWith("/start", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("/help", StringComparison.OrdinalIgnoreCase)
            || text.Equals("/add", StringComparison.OrdinalIgnoreCase)
            || text.Equals("/debts", StringComparison.OrdinalIgnoreCase)
            || text.Equals("/pay", StringComparison.OrdinalIgnoreCase)
            || text.Equals("/history", StringComparison.OrdinalIgnoreCase)
            || text.Equals("/find", StringComparison.OrdinalIgnoreCase)
            || text.Equals("/health", StringComparison.OrdinalIgnoreCase)
            || text.Equals("/status", StringComparison.OrdinalIgnoreCase)
            || text.Equals("/settings", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return Matches(text, localizer, lang, LocaleKeys.MenuAddDebt)
               || Matches(text, localizer, lang, LocaleKeys.MenuMyDebts)
               || Matches(text, localizer, lang, LocaleKeys.MenuRecordPayment)
               || Matches(text, localizer, lang, LocaleKeys.MenuHistory)
               || Matches(text, localizer, lang, LocaleKeys.MenuFind)
               || Matches(text, localizer, lang, LocaleKeys.MenuHealth)
               || Matches(text, localizer, lang, LocaleKeys.MenuSettings);
    }

    private static bool Matches(string text, IBotLocalizer localizer, string lang, string key) =>
        text.Equals(localizer.Get(key, lang), StringComparison.OrdinalIgnoreCase);
}
