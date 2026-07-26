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

    public static bool ShouldSendThisHour(
        bool remindersMuted,
        int reminderHourLocal,
        int currentLocalHour)
    {
        if (remindersMuted)
        {
            return false;
        }

        return currentLocalHour == reminderHourLocal;
    }
}
