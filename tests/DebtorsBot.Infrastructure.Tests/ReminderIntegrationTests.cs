using DebtorsBot.Application.Abstractions;
using DebtorsBot.Domain.Enums;
using DebtorsBot.Infrastructure.Tests.Fixtures;

namespace DebtorsBot.Infrastructure.Tests;

[Collection(nameof(SqlServerCollection))]
public sealed class ReminderIntegrationTests
{
    private readonly SqlServerFixture _fx;

    public ReminderIntegrationTests(SqlServerFixture fx) => _fx = fx;

    [Fact]
    public async Task GetReminderCandidates_respects_mute_hour_and_effective_due()
    {
        await _fx.ResetAsync();
        const long owner = 9001;

        await _fx.ExecuteAsync(async (users, _) =>
        {
            await users.GetOrCreateAsync(owner, "en");
            await users.UpdateSettingsAsync(owner, u =>
            {
                u.TimeZone = "UTC";
                u.ReminderHourLocal = 9;
                u.RemindersMuted = false;
            });
        });

        var debtId = await _fx.ExecuteAsync(async (_, debts) =>
        {
            var debt = await debts.CreateDebtAsync(
                owner, "Kara", null, 100m, CurrencyCode.UAH,
                new DateOnly(2026, 1, 1), new DateOnly(2026, 7, 26),
                InterestType.None, 0m, 0m, null);
            await debts.SetPromisedOnAsync(owner, debt.Id, new DateOnly(2026, 7, 26));
            return debt.Id;
        });

        await _fx.ExecuteAsync(async (_, debts) =>
        {
            var utcAtNine = new DateTimeOffset(2026, 7, 26, 9, 15, 0, TimeSpan.Zero);
            var candidates = await debts.GetReminderCandidatesAsync(utcAtNine);
            var match = Assert.Single(candidates, c => c.DebtId == debtId);
            Assert.Equal(ReminderKind.DueToday, match.Kind);
            Assert.Equal(DebtScheduleSource.Promised, match.ScheduleSource);
            Assert.Equal(new DateOnly(2026, 7, 26), match.DueOn);

            // Same-day catch-up: still eligible after the preferred hour (dedupe is separate).
            var utcAtTen = new DateTimeOffset(2026, 7, 26, 10, 0, 0, TimeSpan.Zero);
            Assert.Contains(
                await debts.GetReminderCandidatesAsync(utcAtTen),
                c => c.DebtId == debtId);

            var utcAtEight = new DateTimeOffset(2026, 7, 26, 8, 0, 0, TimeSpan.Zero);
            Assert.DoesNotContain(
                await debts.GetReminderCandidatesAsync(utcAtEight),
                c => c.DebtId == debtId);
        });

        await _fx.ExecuteAsync(async (users, debts) =>
        {
            await users.UpdateSettingsAsync(owner, u => u.RemindersMuted = true);
            var utcAtNine = new DateTimeOffset(2026, 7, 26, 9, 15, 0, TimeSpan.Zero);
            Assert.DoesNotContain(
                await debts.GetReminderCandidatesAsync(utcAtNine),
                c => c.DebtId == debtId);
        });
    }

    [Fact]
    public async Task GetReminderCandidates_uses_next_unpaid_installment_due()
    {
        await _fx.ResetAsync();
        const long owner = 9002;

        await _fx.ExecuteAsync(async (users, _) =>
        {
            await users.GetOrCreateAsync(owner, "en");
            await users.UpdateSettingsAsync(owner, u =>
            {
                u.TimeZone = "UTC";
                u.ReminderHourLocal = 9;
            });
        });

        var debtId = await _fx.ExecuteAsync(async (_, debts) =>
        {
            var debt = await debts.CreateDebtAsync(
                owner, "Liam", null, 200m, CurrencyCode.UAH,
                new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31),
                InterestType.None, 0m, 0m, null);
            return debt.Id;
        });

        await _fx.ExecuteAsync(async (_, debts) =>
        {
            var plan = await debts.ReplaceInstallmentPlanAsync(
                owner,
                debtId,
                [
                    new InstallmentPlanItem(100m, new DateOnly(2026, 7, 26)),
                    new InstallmentPlanItem(100m, new DateOnly(2026, 8, 26))
                ]);
            Assert.NotNull(plan);
        });

        await _fx.ExecuteAsync(async (_, debts) =>
        {
            var utcAtNine = new DateTimeOffset(2026, 7, 26, 9, 0, 0, TimeSpan.Zero);
            var match = Assert.Single(
                await debts.GetReminderCandidatesAsync(utcAtNine),
                c => c.DebtId == debtId);
            Assert.Equal(ReminderKind.DueToday, match.Kind);
            Assert.Equal(DebtScheduleSource.Installment, match.ScheduleSource);
            Assert.Equal(new DateOnly(2026, 7, 26), match.DueOn);
        });
    }

    [Fact]
    public async Task TryLogReminder_dedupes_same_debt_kind_and_date()
    {
        await _fx.ResetAsync();
        const long owner = 9003;

        await _fx.ExecuteAsync((users, _) => users.GetOrCreateAsync(owner, "en"));

        var debtId = await _fx.ExecuteAsync(async (_, debts) =>
        {
            var debt = await debts.CreateDebtAsync(
                owner, "Mona", null, 40m, CurrencyCode.UAH,
                new DateOnly(2026, 1, 1), new DateOnly(2026, 7, 1),
                InterestType.None, 0m, 0m, null);
            return debt.Id;
        });

        await _fx.ExecuteAsync(async (_, debts) =>
        {
            var day = new DateOnly(2026, 7, 1);
            Assert.True(await debts.TryLogReminderAsync(debtId, ReminderKind.DueToday, day));
            Assert.False(await debts.TryLogReminderAsync(debtId, ReminderKind.DueToday, day));
            Assert.True(await debts.TryLogReminderAsync(debtId, ReminderKind.Overdue, day));
        });
    }
}
