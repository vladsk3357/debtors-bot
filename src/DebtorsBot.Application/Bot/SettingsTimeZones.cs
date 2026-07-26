namespace DebtorsBot.Application.Bot;

/// <summary>Curated IANA zones for Settings (callback payload = id; ids use '/' not ':').</summary>
public static class SettingsTimeZones
{
    public static readonly IReadOnlyList<(string Id, string Label)> Options =
    [
        ("UTC", "UTC"),
        ("Europe/Kyiv", "Kyiv"),
        ("Europe/Warsaw", "Warsaw"),
        ("Europe/Berlin", "Berlin"),
        ("Europe/London", "London"),
        ("Europe/Paris", "Paris"),
        ("America/New_York", "New York"),
        ("America/Los_Angeles", "Los Angeles"),
        ("Asia/Almaty", "Almaty")
    ];

    public static readonly int[] ReminderHourPresets = [7, 8, 9, 12, 18, 21];

    public static bool IsAllowed(string timeZoneId) =>
        Options.Any(o => string.Equals(o.Id, timeZoneId, StringComparison.Ordinal));
}
