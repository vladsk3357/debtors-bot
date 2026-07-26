using DebtorsBot.Domain.Entities;

namespace DebtorsBot.Domain.Services;

public static class DebtSchedule
{
    public const decimal AmountTolerance = 0.01m;
    public const int MinInstallments = 2;
    public const int MaxInstallments = 12;

    public static DateOnly EffectiveDueOn(Debt debt)
    {
        if (debt.Installments.Count > 0)
        {
            var totalPaid = DebtBalanceCalculator.TotalPaid(debt);
            var allocation = InstallmentAllocator.Allocate(debt.Installments, totalPaid);
            if (allocation.NextUnpaid is { } next)
            {
                return next.DueOn;
            }

            return debt.DueOn;
        }

        return debt.PromisedOn ?? debt.DueOn;
    }

    public static bool TryValidatePlan(
        IReadOnlyList<(int Sequence, decimal Amount, DateOnly DueOn)> installments,
        decimal remaining,
        DateOnly borrowedOn,
        out string? error)
    {
        error = null;
        if (installments.Count < MinInstallments || installments.Count > MaxInstallments)
        {
            error = "count";
            return false;
        }

        for (var i = 0; i < installments.Count; i++)
        {
            var expectedSeq = i + 1;
            var row = installments[i];
            if (row.Sequence != expectedSeq)
            {
                error = "sequence";
                return false;
            }

            if (row.Amount <= 0)
            {
                error = "amount";
                return false;
            }

            if (row.DueOn < borrowedOn)
            {
                error = "due";
                return false;
            }

            if (i > 0 && row.DueOn < installments[i - 1].DueOn)
            {
                error = "dates";
                return false;
            }
        }

        var sum = installments.Sum(i => i.Amount);
        if (Math.Abs(sum - remaining) > AmountTolerance)
        {
            error = "sum";
            return false;
        }

        return true;
    }

    /// <summary>
    /// Splits remaining into equal parts; last installment absorbs remainder cents.
    /// </summary>
    public static IReadOnlyList<decimal> SplitEqualAmounts(decimal remaining, int count)
    {
        if (count < MinInstallments)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        var each = Math.Round(remaining / count, 2, MidpointRounding.AwayFromZero);
        var amounts = new List<decimal>(count);
        decimal allocated = 0;
        for (var i = 0; i < count - 1; i++)
        {
            amounts.Add(each);
            allocated += each;
        }

        amounts.Add(Math.Round(remaining - allocated, 2, MidpointRounding.AwayFromZero));
        return amounts;
    }
}
