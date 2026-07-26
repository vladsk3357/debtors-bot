using DebtorsBot.Domain.Entities;
using DebtorsBot.Domain.Enums;
using DebtorsBot.Domain.Services;
using Xunit;

namespace DebtorsBot.Domain.Tests;

public class LendingTrustEvaluatorTests
{
    private static readonly DateOnly Today = new(2026, 7, 26);

    [Fact]
    public void EmptyHistory_IsUnknown()
    {
        var advice = LendingTrustEvaluator.Evaluate([], Today);
        Assert.Equal(LendingTrustVerdict.Unknown, advice.Verdict);
        Assert.Contains(LendingTrustReasonCode.NoHistory, advice.Reasons);
    }

    [Fact]
    public void OnlyCancelled_IsUnknown()
    {
        var advice = LendingTrustEvaluator.Evaluate(
            [Debt(DebtStatus.Cancelled, Today.AddDays(-10), Today.AddDays(-5))],
            Today);
        Assert.Equal(LendingTrustVerdict.Unknown, advice.Verdict);
    }

    [Fact]
    public void OverdueOpen_IsNotRecommended()
    {
        var debt = Debt(DebtStatus.Open, Today.AddDays(-30), Today.AddDays(-1), principal: 100m);
        var advice = LendingTrustEvaluator.Evaluate([debt], Today);
        Assert.Equal(LendingTrustVerdict.NotRecommended, advice.Verdict);
        Assert.Contains(LendingTrustReasonCode.HasOverdueOpen, advice.Reasons);
        Assert.Equal(1, advice.OverdueOpenCount);
    }

    [Fact]
    public void AllPaidOnTime_IsWorthIt()
    {
        var debt = PaidDebt(dueOn: Today.AddDays(-20), paidAt: Today.AddDays(-21));
        var advice = LendingTrustEvaluator.Evaluate([debt], Today);
        Assert.Equal(LendingTrustVerdict.WorthIt, advice.Verdict);
        Assert.Contains(LendingTrustReasonCode.StrongOnTimeHistory, advice.Reasons);
        Assert.Equal(1.0, advice.OnTimeRate);
    }

    [Fact]
    public void OpenActiveNotOverdue_IsCaution()
    {
        var debt = Debt(DebtStatus.Open, Today.AddDays(-5), Today.AddDays(10), principal: 50m);
        var advice = LendingTrustEvaluator.Evaluate([debt], Today);
        Assert.Equal(LendingTrustVerdict.Caution, advice.Verdict);
        Assert.Contains(LendingTrustReasonCode.HasOpenDebts, advice.Reasons);
        Assert.Equal(1, advice.OpenActiveCount);
    }

    [Fact]
    public void MostlyLate_IsNotRecommended()
    {
        var onTime = PaidDebt(dueOn: Today.AddDays(-40), paidAt: Today.AddDays(-40));
        var late1 = PaidDebt(dueOn: Today.AddDays(-20), paidAt: Today.AddDays(-10));
        var late2 = PaidDebt(dueOn: Today.AddDays(-15), paidAt: Today.AddDays(-5));
        var advice = LendingTrustEvaluator.Evaluate([onTime, late1, late2], Today);
        Assert.Equal(LendingTrustVerdict.NotRecommended, advice.Verdict);
        Assert.Contains(LendingTrustReasonCode.LateRepayments, advice.Reasons);
        Assert.True(advice.OnTimeRate < 0.5);
    }

    [Fact]
    public void ExactlyHalfLate_IsCaution()
    {
        var onTime = PaidDebt(dueOn: Today.AddDays(-40), paidAt: Today.AddDays(-40));
        var late = PaidDebt(dueOn: Today.AddDays(-20), paidAt: Today.AddDays(-10));
        var advice = LendingTrustEvaluator.Evaluate([onTime, late], Today);
        Assert.Equal(LendingTrustVerdict.Caution, advice.Verdict);
        Assert.Equal(0.5, advice.OnTimeRate);
    }

    [Fact]
    public void MostlyOnTimeButVeryLateOnce_IsNotRecommended()
    {
        var debts = new List<Debt>
        {
            PaidDebt(dueOn: Today.AddDays(-100), paidAt: Today.AddDays(-100)),
            PaidDebt(dueOn: Today.AddDays(-80), paidAt: Today.AddDays(-80)),
            PaidDebt(dueOn: Today.AddDays(-60), paidAt: Today.AddDays(-60)),
            PaidDebt(dueOn: Today.AddDays(-40), paidAt: Today.AddDays(-40)),
            PaidDebt(dueOn: Today.AddDays(-20), paidAt: Today.AddDays(-1))
        };
        var advice = LendingTrustEvaluator.Evaluate(debts, Today);
        Assert.Equal(LendingTrustVerdict.NotRecommended, advice.Verdict);
        Assert.True(advice.AverageLateDaysAmongLate > 14);
    }

    [Fact]
    public void MildLate_IsCaution()
    {
        var onTime1 = PaidDebt(dueOn: Today.AddDays(-60), paidAt: Today.AddDays(-60));
        var onTime2 = PaidDebt(dueOn: Today.AddDays(-40), paidAt: Today.AddDays(-40));
        var onTime3 = PaidDebt(dueOn: Today.AddDays(-30), paidAt: Today.AddDays(-30));
        var late = PaidDebt(dueOn: Today.AddDays(-20), paidAt: Today.AddDays(-15));
        var advice = LendingTrustEvaluator.Evaluate([onTime1, onTime2, onTime3, late], Today);
        Assert.Equal(LendingTrustVerdict.Caution, advice.Verdict);
        Assert.Contains(LendingTrustReasonCode.LateRepayments, advice.Reasons);
        Assert.Equal(0.75, advice.OnTimeRate);
    }

    [Fact]
    public void PaidWithNoPayments_TreatedOnTime()
    {
        var debt = Debt(DebtStatus.Paid, Today.AddDays(-30), Today.AddDays(-10));
        var advice = LendingTrustEvaluator.Evaluate([debt], Today);
        Assert.Equal(LendingTrustVerdict.WorthIt, advice.Verdict);
        Assert.Equal(1.0, advice.OnTimeRate);
    }

    private static Debt Debt(
        DebtStatus status,
        DateOnly borrowedOn,
        DateOnly dueOn,
        decimal principal = 100m)
    {
        return new Debt
        {
            Status = status,
            BorrowedOn = borrowedOn,
            DueOn = dueOn,
            Principal = principal,
            InterestType = InterestType.None
        };
    }

    private static Debt PaidDebt(DateOnly dueOn, DateOnly paidAt)
    {
        var debt = Debt(DebtStatus.Paid, dueOn.AddDays(-10), dueOn, principal: 100m);
        debt.Payments.Add(new Payment
        {
            Amount = 100m,
            Method = PaymentMethod.Cash,
            PaidAt = new DateTimeOffset(paidAt.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
        });
        return debt;
    }
}
