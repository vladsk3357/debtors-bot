namespace DebtorsBot.Domain.Services;

public static class UserClock
{
    public static DateOnly GetLocalDate(string? timeZoneId, DateTimeOffset utcNow)
    {
        var local = ToLocalDateTime(timeZoneId, utcNow);
        return DateOnly.FromDateTime(local);
    }

    public static int GetLocalHour(string? timeZoneId, DateTimeOffset utcNow)
    {
        var local = ToLocalDateTime(timeZoneId, utcNow);
        return local.Hour;
    }

    public static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId) ||
            string.Equals(timeZoneId, "UTC", StringComparison.OrdinalIgnoreCase))
        {
            return TimeZoneInfo.Utc;
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.Utc;
        }
    }

    private static DateTime ToLocalDateTime(string? timeZoneId, DateTimeOffset utcNow)
    {
        var tz = ResolveTimeZone(timeZoneId);
        return TimeZoneInfo.ConvertTimeFromUtc(utcNow.UtcDateTime, tz);
    }
}
