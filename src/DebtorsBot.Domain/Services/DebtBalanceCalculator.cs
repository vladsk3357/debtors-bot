using DebtorsBot.Domain.Entities;
using DebtorsBot.Domain.Enums;

namespace DebtorsBot.Domain.Services;

/// <summary>
/// Interest/fee is applied once at debt creation time for predictability:
/// FixedFee adds FeeAmount; PercentOfPrincipal adds Principal * Rate / 100.
/// </summary>
public static class DebtBalanceCalculator
{
    public static decimal CalculateInterestOrFee(InterestType type, decimal principal, decimal interestRate, decimal feeAmount)
    {
        return type switch
        {
            InterestType.None => 0m,
            InterestType.FixedFee => feeAmount,
            InterestType.PercentOfPrincipal => Math.Round(principal * interestRate / 100m, 2, MidpointRounding.AwayFromZero),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
        };
    }

    public static decimal TotalOwed(Debt debt)
    {
        var interestOrFee = CalculateInterestOrFee(debt.InterestType, debt.Principal, debt.InterestRate, debt.FeeAmount);
        return debt.Principal + interestOrFee;
    }

    public static decimal TotalPaid(Debt debt) => debt.Payments.Sum(p => p.Amount);

    public static decimal Remaining(Debt debt)
    {
        var remaining = TotalOwed(debt) - TotalPaid(debt);
        return remaining < 0 ? 0 : remaining;
    }

    public static DebtStatus ResolveStatus(Debt debt)
    {
        if (debt.Status == DebtStatus.Cancelled)
        {
            return DebtStatus.Cancelled;
        }

        var remaining = Remaining(debt);
        if (remaining <= 0)
        {
            return DebtStatus.Paid;
        }

        return TotalPaid(debt) > 0 ? DebtStatus.PartiallyPaid : DebtStatus.Open;
    }
}
