using DebtorsBot.Domain.Enums;
using DebtorsBot.Domain.Services;
using Xunit;

namespace DebtorsBot.Domain.Tests;

public class ReminderClassifierTests
{
    private static readonly DateOnly Today = new(2026, 7, 26);

    [Fact]
    public void Classify_DueInThreeDays()
    {
        Assert.Equal(ReminderKind.DueInThreeDays, ReminderClassifier.Classify(Today.AddDays(3), Today));
    }

    [Fact]
    public void Classify_DueToday()
    {
        Assert.Equal(ReminderKind.DueToday, ReminderClassifier.Classify(Today, Today));
    }

    [Fact]
    public void Classify_Overdue()
    {
        Assert.Equal(ReminderKind.Overdue, ReminderClassifier.Classify(Today.AddDays(-1), Today));
    }

    [Fact]
    public void Classify_Later_ReturnsNull()
    {
        Assert.Null(ReminderClassifier.Classify(Today.AddDays(4), Today));
        Assert.Null(ReminderClassifier.Classify(Today.AddDays(1), Today));
    }

    [Fact]
    public void ShouldSendThisHour_RespectsMuteAndHour()
    {
        Assert.False(ReminderClassifier.ShouldSendThisHour(remindersMuted: true, reminderHourLocal: 9, currentLocalHour: 9));
        Assert.False(ReminderClassifier.ShouldSendThisHour(remindersMuted: false, reminderHourLocal: 9, currentLocalHour: 8));
        Assert.True(ReminderClassifier.ShouldSendThisHour(remindersMuted: false, reminderHourLocal: 9, currentLocalHour: 9));
        Assert.True(ReminderClassifier.ShouldSendThisHour(remindersMuted: false, reminderHourLocal: 9, currentLocalHour: 10));
    }
}
