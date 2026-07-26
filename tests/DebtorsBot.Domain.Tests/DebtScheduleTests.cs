using DebtorsBot.Domain.Entities;
using DebtorsBot.Domain.Enums;
using DebtorsBot.Domain.Services;

namespace DebtorsBot.Domain.Tests;

public class DebtScheduleTests
{
    private static readonly DateOnly Today = new(2026, 7, 26);

    [Fact]
    public void EffectiveDueOn_UsesDueOn_WhenNoPromiseOrPlan()
    {
        var debt = BaseDebt(dueOn: Today.AddDays(10));
        Assert.Equal(Today.AddDays(10), DebtSchedule.EffectiveDueOn(debt));
    }

    [Fact]
    public void EffectiveDueOn_UsesPromisedOn_WhenSet()
    {
        var debt = BaseDebt(dueOn: Today.AddDays(10));
        debt.PromisedOn = Today.AddDays(2);
        Assert.Equal(Today.AddDays(2), DebtSchedule.EffectiveDueOn(debt));
    }

    [Fact]
    public void EffectiveDueOn_UsesNextUnpaidInstallment_IgnoringPromisedOn()
    {
        var debt = BaseDebt(dueOn: Today.AddDays(30));
        debt.PromisedOn = Today.AddDays(1);
        debt.Installments.Add(new DebtInstallment
        {
            Sequence = 1,
            Amount = 50m,
            DueOn = Today.AddDays(5)
        });
        debt.Installments.Add(new DebtInstallment
        {
            Sequence = 2,
            Amount = 50m,
            DueOn = Today.AddDays(20)
        });

        Assert.Equal(Today.AddDays(5), DebtSchedule.EffectiveDueOn(debt));
    }

    [Fact]
    public void EffectiveDueOn_AdvancesAfterPartialCoverage()
    {
        var debt = BaseDebt(dueOn: Today.AddDays(30), principal: 100m);
        debt.Installments.Add(new DebtInstallment { Sequence = 1, Amount = 50m, DueOn = Today.AddDays(5) });
        debt.Installments.Add(new DebtInstallment { Sequence = 2, Amount = 50m, DueOn = Today.AddDays(20) });
        debt.Payments.Add(new Payment { Amount = 50m, PaidAt = DateTimeOffset.UtcNow });

        Assert.Equal(Today.AddDays(20), DebtSchedule.EffectiveDueOn(debt));
    }

    [Fact]
    public void Health_UsesPromisedOn()
    {
        var debt = BaseDebt(dueOn: Today.AddDays(30));
        debt.PromisedOn = Today.AddDays(-1);
        Assert.Equal(DebtTrackHealth.OffTrack, DebtHealthEvaluator.Evaluate(debt, Today));
    }

    [Fact]
    public void TryValidatePlan_RequiresSumEqualRemaining()
    {
        var ok = DebtSchedule.TryValidatePlan(
            [(1, 50m, Today), (2, 50m, Today.AddDays(10))],
            remaining: 100m,
            borrowedOn: Today.AddDays(-10),
            out var error);
        Assert.True(ok);
        Assert.Null(error);

        var bad = DebtSchedule.TryValidatePlan(
            [(1, 40m, Today), (2, 50m, Today.AddDays(10))],
            remaining: 100m,
            borrowedOn: Today.AddDays(-10),
            out var badError);
        Assert.False(bad);
        Assert.Equal("sum", badError);
    }

    [Fact]
    public void SplitEqualAmounts_LastAbsorbsRemainder()
    {
        var amounts = DebtSchedule.SplitEqualAmounts(100.00m, 3);
        Assert.Equal(3, amounts.Count);
        Assert.Equal(100.00m, amounts.Sum());
        Assert.Equal(33.33m, amounts[0]);
        Assert.Equal(33.33m, amounts[1]);
        Assert.Equal(33.34m, amounts[2]);
    }

    private static Debt BaseDebt(DateOnly dueOn, decimal principal = 100m) => new()
    {
        Principal = principal,
        DueOn = dueOn,
        BorrowedOn = dueOn.AddDays(-30),
        Status = DebtStatus.Open,
        InterestType = InterestType.None
    };
}

public class InstallmentAllocatorTests
{
    [Fact]
    public void Allocate_MarksCoveredPartialAndUnpaid()
    {
        var installments = new[]
        {
            new DebtInstallment { Id = Guid.NewGuid(), Sequence = 1, Amount = 40m, DueOn = new DateOnly(2026, 8, 1) },
            new DebtInstallment { Id = Guid.NewGuid(), Sequence = 2, Amount = 40m, DueOn = new DateOnly(2026, 9, 1) },
            new DebtInstallment { Id = Guid.NewGuid(), Sequence = 3, Amount = 20m, DueOn = new DateOnly(2026, 10, 1) }
        };

        var result = InstallmentAllocator.Allocate(installments, totalPaid: 50m);
        Assert.Equal(InstallmentProgressStatus.Covered, result.Items[0].Status);
        Assert.Equal(InstallmentProgressStatus.Partial, result.Items[1].Status);
        Assert.Equal(10m, result.Items[1].Allocated);
        Assert.Equal(InstallmentProgressStatus.Unpaid, result.Items[2].Status);
        Assert.Equal(2, result.NextUnpaid!.Sequence);
    }

    [Fact]
    public void Allocate_AfterPaymentDeletion_ReopensEarlierInstallment()
    {
        var installments = new[]
        {
            new DebtInstallment { Id = Guid.NewGuid(), Sequence = 1, Amount = 50m, DueOn = new DateOnly(2026, 8, 1) },
            new DebtInstallment { Id = Guid.NewGuid(), Sequence = 2, Amount = 50m, DueOn = new DateOnly(2026, 9, 1) }
        };

        var full = InstallmentAllocator.Allocate(installments, 100m);
        Assert.Null(full.NextUnpaid);

        var reduced = InstallmentAllocator.Allocate(installments, 25m);
        Assert.Equal(1, reduced.NextUnpaid!.Sequence);
        Assert.Equal(InstallmentProgressStatus.Partial, reduced.Items[0].Status);
    }
}
