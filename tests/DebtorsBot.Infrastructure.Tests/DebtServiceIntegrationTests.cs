using DebtorsBot.Application.Abstractions;
using DebtorsBot.Domain.Enums;
using DebtorsBot.Infrastructure.Tests.Fixtures;

namespace DebtorsBot.Infrastructure.Tests;

[Collection(nameof(SqlServerCollection))]
public sealed class DebtServiceIntegrationTests
{
    private readonly SqlServerFixture _fx;

    public DebtServiceIntegrationTests(SqlServerFixture fx) => _fx = fx;

    [Fact]
    public async Task Create_list_and_get_are_isolated_by_owner()
    {
        await _fx.ResetAsync();
        const long ownerA = 1001;
        const long ownerB = 1002;

        await _fx.ExecuteAsync(async (users, _) =>
        {
            await users.GetOrCreateAsync(ownerA, "en");
            await users.GetOrCreateAsync(ownerB, "uk");
        });

        var debtAId = await _fx.ExecuteAsync(async (_, debts) =>
        {
            var debt = await debts.CreateDebtAsync(
                ownerA, "Alice", null, 1000m, CurrencyCode.UAH,
                new DateOnly(2026, 1, 1), new DateOnly(2026, 2, 1),
                InterestType.None, 0m, 0m, null);
            return debt.Id;
        });

        var debtBId = await _fx.ExecuteAsync(async (_, debts) =>
        {
            var debt = await debts.CreateDebtAsync(
                ownerB, "Bob", null, 500m, CurrencyCode.EUR,
                new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 1),
                InterestType.None, 0m, 0m, null);
            return debt.Id;
        });

        await _fx.ExecuteAsync(async (_, debts) =>
        {
            var listA = await debts.ListOpenDebtsAsync(ownerA);
            var listB = await debts.ListOpenDebtsAsync(ownerB);

            Assert.Single(listA);
            Assert.Equal(debtAId, listA[0].Id);
            Assert.Equal("Alice", listA[0].DebtorDisplayName);

            Assert.Single(listB);
            Assert.Equal(debtBId, listB[0].Id);

            Assert.Null(await debts.GetDebtAsync(ownerA, debtBId));
            Assert.Null(await debts.GetDebtAsync(ownerB, debtAId));
            Assert.Null(await debts.RecordPaymentAsync(
                ownerA, debtBId, 10m, new DateOnly(2026, 1, 15), PaymentMethod.Cash, null));
            Assert.Null(await debts.CancelDebtAsync(ownerA, debtBId));
        });
    }

    [Fact]
    public async Task RecordPayment_partial_then_mark_paid_updates_status_and_remaining()
    {
        await _fx.ResetAsync();
        const long owner = 2001;

        await _fx.ExecuteAsync((users, _) => users.GetOrCreateAsync(owner, "en"));

        var debtId = await _fx.ExecuteAsync(async (_, debts) =>
        {
            var debt = await debts.CreateDebtAsync(
                owner, "Carol", "carol", 200m, CurrencyCode.USD,
                new DateOnly(2026, 1, 1), new DateOnly(2026, 4, 1),
                InterestType.FixedFee, 0m, 50m, "lunch");
            return debt.Id;
        });

        await _fx.ExecuteAsync(async (_, debts) =>
        {
            var partial = await debts.RecordPaymentAsync(
                owner, debtId, 100m, new DateOnly(2026, 1, 10), PaymentMethod.Card, null);
            Assert.NotNull(partial);
            Assert.Equal(DebtStatus.PartiallyPaid, partial.Status);
            Assert.Equal(150m, partial.Remaining);
            Assert.Single(partial.Payments);
        });

        await _fx.ExecuteAsync(async (_, debts) =>
        {
            var paid = await debts.MarkPaidAsync(
                owner, debtId, new DateOnly(2026, 1, 20), PaymentMethod.Cash, null);
            Assert.NotNull(paid);
            Assert.Equal(DebtStatus.Paid, paid.Status);
            Assert.Equal(0m, paid.Remaining);
            Assert.Equal(2, paid.Payments.Count);
        });
    }

    [Fact]
    public async Task CancelDebt_writes_off_open_debt_and_blocks_further_payments()
    {
        await _fx.ResetAsync();
        const long owner = 3001;

        await _fx.ExecuteAsync((users, _) => users.GetOrCreateAsync(owner, "en"));

        var debtId = await _fx.ExecuteAsync(async (_, debts) =>
        {
            var debt = await debts.CreateDebtAsync(
                owner, "Dana", null, 300m, CurrencyCode.UAH,
                new DateOnly(2026, 1, 1), new DateOnly(2026, 5, 1),
                InterestType.None, 0m, 0m, null);
            return debt.Id;
        });

        await _fx.ExecuteAsync(async (_, debts) =>
        {
            await debts.RecordPaymentAsync(
                owner, debtId, 50m, new DateOnly(2026, 1, 5), PaymentMethod.Cash, null);
        });

        var paymentId = await _fx.ExecuteAsync(async (_, debts) =>
        {
            var cancelled = await debts.CancelDebtAsync(owner, debtId);
            Assert.NotNull(cancelled);
            Assert.Equal(DebtStatus.Cancelled, cancelled.Status);
            Assert.Equal(250m, cancelled.Remaining);
            Assert.Single(cancelled.Payments);
            return cancelled.Payments[0].Id;
        });

        await _fx.ExecuteAsync(async (_, debts) =>
        {
            Assert.Null(await debts.RecordPaymentAsync(
                owner, debtId, 10m, new DateOnly(2026, 1, 6), PaymentMethod.Cash, null));
            Assert.Null(await debts.CancelDebtAsync(owner, debtId));
            Assert.Null(await debts.UpdatePaymentAsync(owner, paymentId, new PaymentUpdate(Amount: 40m)));
            Assert.Null(await debts.DeletePaymentAsync(owner, paymentId));
        });
    }

    [Fact]
    public async Task Payment_corrections_can_reopen_paid_debt()
    {
        await _fx.ResetAsync();
        const long owner = 4001;

        await _fx.ExecuteAsync((users, _) => users.GetOrCreateAsync(owner, "en"));

        var debtId = await _fx.ExecuteAsync(async (_, debts) =>
        {
            var debt = await debts.CreateDebtAsync(
                owner, "Eve", null, 100m, CurrencyCode.UAH,
                new DateOnly(2026, 1, 1), new DateOnly(2026, 6, 1),
                InterestType.None, 0m, 0m, null);
            return debt.Id;
        });

        var paymentId = await _fx.ExecuteAsync(async (_, debts) =>
        {
            var paid = await debts.MarkPaidAsync(
                owner, debtId, new DateOnly(2026, 1, 10), PaymentMethod.Other, "bank");
            Assert.NotNull(paid);
            Assert.Equal(DebtStatus.Paid, paid.Status);
            return paid.Payments[0].Id;
        });

        await _fx.ExecuteAsync(async (_, debts) =>
        {
            var corrected = await debts.UpdatePaymentAsync(
                owner,
                paymentId,
                new PaymentUpdate(Amount: 40m, Method: PaymentMethod.Cash, Note: "fix", UpdateNote: true));
            Assert.NotNull(corrected);
            Assert.Equal(DebtStatus.PartiallyPaid, corrected.Status);
            Assert.Equal(60m, corrected.Remaining);
            Assert.Equal(PaymentMethod.Cash, corrected.Payments[0].Method);
            Assert.Equal("fix", corrected.Payments[0].Note);
        });

        await _fx.ExecuteAsync(async (_, debts) =>
        {
            var afterDelete = await debts.DeletePaymentAsync(owner, paymentId);
            Assert.NotNull(afterDelete);
            Assert.Equal(DebtStatus.Open, afterDelete.Status);
            Assert.Equal(100m, afterDelete.Remaining);
            Assert.Empty(afterDelete.Payments);
        });
    }

    [Fact]
    public async Task Search_filters_by_status_currency_and_effective_due()
    {
        await _fx.ResetAsync();
        const long owner = 5001;
        var today = new DateOnly(2026, 7, 1);

        await _fx.ExecuteAsync((users, _) => users.GetOrCreateAsync(owner, "en"));

        var openUahId = await _fx.ExecuteAsync(async (_, debts) =>
        {
            var debt = await debts.CreateDebtAsync(
                owner, "Frank", null, 100m, CurrencyCode.UAH,
                new DateOnly(2026, 1, 1), new DateOnly(2026, 8, 1),
                InterestType.None, 0m, 0m, null);
            return debt.Id;
        });

        await _fx.ExecuteAsync(async (_, debts) =>
        {
            await debts.CreateDebtAsync(
                owner, "Grace", null, 200m, CurrencyCode.EUR,
                new DateOnly(2026, 1, 1), new DateOnly(2026, 9, 1),
                InterestType.None, 0m, 0m, null);
        });

        var paidId = await _fx.ExecuteAsync(async (_, debts) =>
        {
            var debt = await debts.CreateDebtAsync(
                owner, "Hank", null, 50m, CurrencyCode.UAH,
                new DateOnly(2026, 1, 1), new DateOnly(2026, 7, 15),
                InterestType.None, 0m, 0m, null);
            return debt.Id;
        });

        await _fx.ExecuteAsync(async (_, debts) =>
        {
            await debts.MarkPaidAsync(owner, paidId, new DateOnly(2026, 6, 1), PaymentMethod.Cash, null);
            await debts.SetPromisedOnAsync(owner, openUahId, new DateOnly(2026, 7, 10));
        });

        await _fx.ExecuteAsync(async (_, debts) =>
        {
            var byCurrency = await debts.SearchDebtsAsync(
                owner,
                new DebtSearchFilter(Status: DebtStatusScope.OpenActive, Currency: CurrencyCode.UAH),
                today);
            Assert.Single(byCurrency);
            Assert.Equal(openUahId, byCurrency[0].Id);
            Assert.Equal(new DateOnly(2026, 7, 10), byCurrency[0].EffectiveDueOn);
            Assert.Equal(DebtScheduleSource.Promised, byCurrency[0].ScheduleSource);

            var byDue = await debts.SearchDebtsAsync(
                owner,
                new DebtSearchFilter(
                    Status: DebtStatusScope.OpenActive,
                    DueFrom: new DateOnly(2026, 7, 1),
                    DueTo: new DateOnly(2026, 7, 31)),
                today);
            Assert.Single(byDue);
            Assert.Equal(openUahId, byDue[0].Id);

            var paidOnly = await debts.SearchDebtsAsync(
                owner,
                new DebtSearchFilter(Status: DebtStatusScope.Paid),
                today);
            Assert.Single(paidOnly);
            Assert.Equal(paidId, paidOnly[0].Id);
        });
    }

    [Fact]
    public async Task Installment_plan_clears_promised_date_and_drives_effective_due()
    {
        await _fx.ResetAsync();
        const long owner = 6001;
        var today = new DateOnly(2026, 7, 1);

        await _fx.ExecuteAsync((users, _) => users.GetOrCreateAsync(owner, "en"));

        var debtId = await _fx.ExecuteAsync(async (_, debts) =>
        {
            var debt = await debts.CreateDebtAsync(
                owner, "Ivy", null, 300m, CurrencyCode.UAH,
                new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 1),
                InterestType.None, 0m, 0m, null);
            return debt.Id;
        });

        await _fx.ExecuteAsync(async (_, debts) =>
        {
            await debts.SetPromisedOnAsync(owner, debtId, new DateOnly(2026, 8, 1));
            var withPromise = await debts.GetDebtAsync(owner, debtId);
            Assert.NotNull(withPromise);
            Assert.Equal(new DateOnly(2026, 8, 1), withPromise.PromisedOn);
        });

        await _fx.ExecuteAsync(async (_, debts) =>
        {
            var plan = await debts.ReplaceInstallmentPlanAsync(
                owner,
                debtId,
                [
                    new InstallmentPlanItem(100m, new DateOnly(2026, 7, 15)),
                    new InstallmentPlanItem(200m, new DateOnly(2026, 8, 15))
                ]);
            Assert.NotNull(plan);
            Assert.Null(plan.PromisedOn);
            Assert.True(plan.HasInstallmentPlan);
            Assert.Equal(DebtScheduleSource.Installment, plan.ScheduleSource);
            Assert.Equal(new DateOnly(2026, 7, 15), plan.EffectiveDueOn);
            Assert.Equal(2, plan.Installments.Count);

            Assert.Null(await debts.SetPromisedOnAsync(owner, debtId, new DateOnly(2026, 9, 1)));
        });

        await _fx.ExecuteAsync(async (_, debts) =>
        {
            await debts.RecordPaymentAsync(
                owner, debtId, 100m, new DateOnly(2026, 7, 10), PaymentMethod.Cash, null);
            var afterPay = await debts.GetDebtAsync(owner, debtId);
            Assert.NotNull(afterPay);
            Assert.Equal(InstallmentProgressStatus.Covered, afterPay.Installments[0].Status);
            Assert.Equal(new DateOnly(2026, 8, 15), afterPay.EffectiveDueOn);
        });

        await _fx.ExecuteAsync(async (_, debts) =>
        {
            var cleared = await debts.ClearInstallmentPlanAsync(owner, debtId);
            Assert.NotNull(cleared);
            Assert.False(cleared.HasInstallmentPlan);
            Assert.Equal(DebtScheduleSource.Contractual, cleared.ScheduleSource);
            Assert.Equal(new DateOnly(2026, 12, 1), cleared.EffectiveDueOn);

            var found = await debts.SearchDebtsAsync(
                owner,
                new DebtSearchFilter(Status: DebtStatusScope.OpenActive),
                today);
            Assert.Single(found);
            Assert.Equal(new DateOnly(2026, 12, 1), found[0].EffectiveDueOn);
        });
    }

    [Fact]
    public async Task Settings_defaults_persist_and_user_timezone_is_readable()
    {
        await _fx.ResetAsync();
        const long owner = 7001;

        await _fx.ExecuteAsync(async (users, _) =>
        {
            await users.GetOrCreateAsync(owner, "uk");
            await users.UpdateSettingsAsync(owner, u =>
            {
                u.Language = "en";
                u.TimeZone = "Europe/Kyiv";
                u.ReminderHourLocal = 8;
                u.RemindersMuted = true;
                u.DefaultCurrency = CurrencyCode.EUR;
                u.DefaultInterestType = InterestType.PercentOfPrincipal;
                u.DefaultInterestRate = 10m;
                u.DefaultFeeAmount = 25m;
            });
        });

        await _fx.ExecuteAsync(async (users, _) =>
        {
            var loaded = await users.GetAsync(owner);
            Assert.NotNull(loaded);
            Assert.Equal("en", loaded.Language);
            Assert.Equal("Europe/Kyiv", loaded.TimeZone);
            Assert.Equal(8, loaded.ReminderHourLocal);
            Assert.True(loaded.RemindersMuted);
            Assert.Equal(CurrencyCode.EUR, loaded.DefaultCurrency);
            Assert.Equal(InterestType.PercentOfPrincipal, loaded.DefaultInterestType);
            Assert.Equal(10m, loaded.DefaultInterestRate);
            Assert.Equal(25m, loaded.DefaultFeeAmount);
        });
    }

    [Fact]
    public async Task ListDebtsForDebtor_returns_history_including_cancelled()
    {
        await _fx.ResetAsync();
        const long owner = 8001;

        await _fx.ExecuteAsync((users, _) => users.GetOrCreateAsync(owner, "en"));

        var firstId = await _fx.ExecuteAsync(async (_, debts) =>
        {
            var debt = await debts.CreateDebtAsync(
                owner, "Jake", "jake", 80m, CurrencyCode.UAH,
                new DateOnly(2026, 1, 1), new DateOnly(2026, 2, 1),
                InterestType.None, 0m, 0m, null);
            return debt.Id;
        });

        await _fx.ExecuteAsync(async (_, debts) =>
        {
            await debts.CreateDebtAsync(
                owner, "Jake", "jake", 120m, CurrencyCode.UAH,
                new DateOnly(2026, 3, 1), new DateOnly(2026, 4, 1),
                InterestType.None, 0m, 0m, null);
            await debts.CancelDebtAsync(owner, firstId);
        });

        await _fx.ExecuteAsync(async (_, debts) =>
        {
            var debtors = await debts.ListDebtorsAsync(owner);
            Assert.Single(debtors);
            var history = await debts.ListDebtsForDebtorAsync(owner, debtors[0].Id);
            Assert.Equal(2, history.Count);
            Assert.Contains(history, d => d.Id == firstId && d.Status == DebtStatus.Cancelled);
            Assert.Contains(history, d => d.Status == DebtStatus.Open);
        });
    }
}
