using System.Globalization;

namespace DebtorsBot.Application.Bot;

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

    public static bool TryParsePaidOn(BotUpdate update, Domain.Entities.User user, out DateOnly paidOn)
    {
        var today = UserDate.Today(user);
        if (!TryParseDate(update, today, out paidOn))
        {
            return false;
        }

        return paidOn <= today;
    }
}
