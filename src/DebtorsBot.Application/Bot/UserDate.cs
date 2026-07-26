using DebtorsBot.Domain.Entities;
using DebtorsBot.Domain.Services;

namespace DebtorsBot.Application.Bot;

public static class UserDate
{
    public static DateOnly Today(User user, DateTimeOffset? utcNow = null) =>
        UserClock.GetLocalDate(user.TimeZone, utcNow ?? DateTimeOffset.UtcNow);

    public static DateOnly Today(string? timeZoneId, DateTimeOffset? utcNow = null) =>
        UserClock.GetLocalDate(timeZoneId, utcNow ?? DateTimeOffset.UtcNow);
}
