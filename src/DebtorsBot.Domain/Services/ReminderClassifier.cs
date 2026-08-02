using DebtorsBot.Domain.Enums;

namespace DebtorsBot.Domain.Services;

public static class ReminderClassifier
{
    public const int DueSoonDays = 3;

    public static ReminderKind? Classify(DateOnly dueOn, DateOnly localToday)
    {
        if (dueOn == localToday.AddDays(DueSoonDays))
        {
            return ReminderKind.DueInThreeDays;
        }

        if (dueOn == localToday)
        {
            return ReminderKind.DueToday;
        }

        if (dueOn < localToday)
        {
            return ReminderKind.Overdue;
        }

        return null;
    }

    /// <summary>
    /// True from the preferred local hour onward (same calendar day).
    /// Exact-hour matching misses the day when Hangfire runs late; <c>reminder_logs</c> dedupes repeats.
    /// </summary>
    public static bool ShouldSendThisHour(
        bool remindersMuted,
        int reminderHourLocal,
        int currentLocalHour)
    {
        if (remindersMuted)
        {
            return false;
        }

        return currentLocalHour >= reminderHourLocal;
    }
}
