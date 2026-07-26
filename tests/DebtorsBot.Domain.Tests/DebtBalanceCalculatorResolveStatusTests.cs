using DebtorsBot.Domain.Entities;
using DebtorsBot.Domain.Enums;
using DebtorsBot.Domain.Services;
using Xunit;

namespace DebtorsBot.Domain.Tests;

public class DebtBalanceCalculatorResolveStatusTests
{
    [Fact]
    public void Cancelled_StaysCancelled_EvenWithRemaining()
    {
        var debt = CreateDebt(100m, DebtStatus.Cancelled);
        Assert.Equal(DebtStatus.Cancelled, DebtBalanceCalculator.ResolveStatus(debt));
    }

    [Fact]
    public void Cancelled_StaysCancelled_EvenWhenFullyPaid()
    {
        var debt = CreateDebt(100m, DebtStatus.Cancelled);
        debt.Payments.Add(new Payment { Amount = 100m });
        Assert.Equal(DebtStatus.Cancelled, DebtBalanceCalculator.ResolveStatus(debt));
    }

    [Fact]
    public void Open_WithNoPayments_StaysOpen()
    {
        var debt = CreateDebt(100m, DebtStatus.Open);
        Assert.Equal(DebtStatus.Open, DebtBalanceCalculator.ResolveStatus(debt));
    }

    [Fact]
    public void PartialPayment_BecomesPartiallyPaid()
    {
        var debt = CreateDebt(100m, DebtStatus.Open);
        debt.Payments.Add(new Payment { Amount = 40m });
        Assert.Equal(DebtStatus.PartiallyPaid, DebtBalanceCalculator.ResolveStatus(debt));
    }

    [Fact]
    public void RemainingZero_BecomesPaid()
    {
        var debt = CreateDebt(100m, DebtStatus.PartiallyPaid);
        debt.Payments.Add(new Payment { Amount = 100m });
        Assert.Equal(DebtStatus.Paid, DebtBalanceCalculator.ResolveStatus(debt));
    }

    [Fact]
    public void Overpayment_BecomesPaid()
    {
        var debt = CreateDebt(100m, DebtStatus.Open);
        debt.Payments.Add(new Payment { Amount = 150m });
        Assert.Equal(DebtStatus.Paid, DebtBalanceCalculator.ResolveStatus(debt));
        Assert.Equal(0m, DebtBalanceCalculator.Remaining(debt));
    }

    [Fact]
    public void DeletePayment_ReopensPaidToOpen()
    {
        var debt = CreateDebt(100m, DebtStatus.Paid);
        debt.Payments.Add(new Payment { Amount = 100m });
        Assert.Equal(DebtStatus.Paid, DebtBalanceCalculator.ResolveStatus(debt));

        debt.Payments.Clear();
        Assert.Equal(DebtStatus.Open, DebtBalanceCalculator.ResolveStatus(debt));
    }

    [Fact]
    public void ReducePayment_ReopensPaidToPartiallyPaid()
    {
        var debt = CreateDebt(100m, DebtStatus.Paid);
        var payment = new Payment { Amount = 100m };
        debt.Payments.Add(payment);
        Assert.Equal(DebtStatus.Paid, DebtBalanceCalculator.ResolveStatus(debt));

        payment.Amount = 30m;
        Assert.Equal(DebtStatus.PartiallyPaid, DebtBalanceCalculator.ResolveStatus(debt));
        Assert.Equal(70m, DebtBalanceCalculator.Remaining(debt));
    }

    private static Debt CreateDebt(decimal principal, DebtStatus status) => new()
    {
        Principal = principal,
        InterestType = InterestType.None,
        Status = status,
        Payments = new List<Payment>()
    };
}
