using DebtorsBot.Domain.Services;
using Xunit;

namespace DebtorsBot.Domain.Tests;

public class UserClockTests
{
    [Fact]
    public void Utc_UsesUtcCalendarDay()
    {
        var utcNow = new DateTimeOffset(2026, 7, 26, 23, 30, 0, TimeSpan.Zero);
        Assert.Equal(new DateOnly(2026, 7, 26), UserClock.GetLocalDate("UTC", utcNow));
        Assert.Equal(23, UserClock.GetLocalHour("UTC", utcNow));
    }

    [Fact]
    public void EuropeKyiv_AfterUtcMidnight_StillPreviousLocalDay_InWinter()
    {
        // Kyiv is UTC+2 in winter; 00:30 UTC = 02:30 local on same calendar day.
        var utcNow = new DateTimeOffset(2026, 1, 15, 0, 30, 0, TimeSpan.Zero);
        Assert.Equal(new DateOnly(2026, 1, 15), UserClock.GetLocalDate("Europe/Kyiv", utcNow));
        Assert.Equal(2, UserClock.GetLocalHour("Europe/Kyiv", utcNow));
    }

    [Fact]
    public void EuropeKyiv_BeforeUtcMidnight_AlreadyNextLocalDay_InSummer()
    {
        // Kyiv is UTC+3 in summer; 22:00 UTC = 01:00 next local day.
        var utcNow = new DateTimeOffset(2026, 7, 26, 22, 0, 0, TimeSpan.Zero);
        Assert.Equal(new DateOnly(2026, 7, 27), UserClock.GetLocalDate("Europe/Kyiv", utcNow));
        Assert.Equal(1, UserClock.GetLocalHour("Europe/Kyiv", utcNow));
    }

    [Fact]
    public void InvalidTimeZone_FallsBackToUtc()
    {
        var utcNow = new DateTimeOffset(2026, 7, 26, 15, 0, 0, TimeSpan.Zero);
        Assert.Equal(new DateOnly(2026, 7, 26), UserClock.GetLocalDate("Not/AZone", utcNow));
        Assert.Equal(15, UserClock.GetLocalHour("Not/AZone", utcNow));
        Assert.Equal(TimeZoneInfo.Utc, UserClock.ResolveTimeZone("Not/AZone"));
        Assert.Equal(TimeZoneInfo.Utc, UserClock.ResolveTimeZone(null));
        Assert.Equal(TimeZoneInfo.Utc, UserClock.ResolveTimeZone(""));
    }

    [Fact]
    public void EuropeMadrid_ResolvesAndShiftsHour()
    {
        // Madrid is UTC+2 in summer; 07:00 UTC = 09:00 local.
        var utcNow = new DateTimeOffset(2026, 7, 26, 7, 0, 0, TimeSpan.Zero);
        Assert.Equal(new DateOnly(2026, 7, 26), UserClock.GetLocalDate("Europe/Madrid", utcNow));
        Assert.Equal(9, UserClock.GetLocalHour("Europe/Madrid", utcNow));
        Assert.NotEqual(TimeZoneInfo.Utc, UserClock.ResolveTimeZone("Europe/Madrid"));
    }
}
