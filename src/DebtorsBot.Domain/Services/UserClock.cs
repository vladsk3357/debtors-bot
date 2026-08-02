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

        if (TryResolve(timeZoneId, out var tz))
        {
            return tz;
        }

        // ICU / Windows hosts may still expose the pre-2022 spelling.
        if (string.Equals(timeZoneId, "Europe/Kyiv", StringComparison.Ordinal) &&
            TryResolve("Europe/Kiev", out tz))
        {
            return tz;
        }

        if (string.Equals(timeZoneId, "Europe/Kiev", StringComparison.Ordinal) &&
            TryResolve("Europe/Kyiv", out tz))
        {
            return tz;
        }

        return TimeZoneInfo.Utc;
    }

    private static bool TryResolve(string timeZoneId, out TimeZoneInfo timeZone)
    {
        if (TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out timeZone!))
        {
            return true;
        }

        // Some Windows hosts accept IANA only via the Windows ID bridge.
        if (TimeZoneInfo.TryConvertIanaIdToWindowsId(timeZoneId, out var windowsId) &&
            TimeZoneInfo.TryFindSystemTimeZoneById(windowsId, out timeZone!))
        {
            return true;
        }

        timeZone = TimeZoneInfo.Utc;
        return false;
    }

    private static DateTime ToLocalDateTime(string? timeZoneId, DateTimeOffset utcNow)
    {
        var tz = ResolveTimeZone(timeZoneId);
        return TimeZoneInfo.ConvertTimeFromUtc(utcNow.UtcDateTime, tz);
    }
}
