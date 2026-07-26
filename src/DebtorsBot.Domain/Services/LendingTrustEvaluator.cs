using DebtorsBot.Domain.Entities;
using DebtorsBot.Domain.Enums;

namespace DebtorsBot.Domain.Services;

public static class LendingTrustEvaluator
{
    public static LendingTrustAdvice Evaluate(IReadOnlyList<Debt> history, DateOnly today)
    {
        var relevant = history.Where(d => d.Status != DebtStatus.Cancelled).ToList();
        if (relevant.Count == 0)
        {
            return new LendingTrustAdvice(
                LendingTrustVerdict.Unknown,
                [LendingTrustReasonCode.NoHistory]);
        }

        var overdueOpen = relevant
            .Where(d => IsOpenLike(d.Status)
                        && DebtBalanceCalculator.Remaining(d) > 0
                        && d.DueOn < today)
            .ToList();
        if (overdueOpen.Count > 0)
        {
            return new LendingTrustAdvice(
                LendingTrustVerdict.NotRecommended,
                [LendingTrustReasonCode.HasOverdueOpen],
                OverdueOpenCount: overdueOpen.Count);
        }

        var openActive = relevant
            .Where(d => IsOpenLike(d.Status) && DebtBalanceCalculator.Remaining(d) > 0)
            .ToList();

        var paid = relevant.Where(d => d.Status == DebtStatus.Paid).ToList();
        var lateDays = new List<int>();
        var onTimeCount = 0;
        foreach (var debt in paid)
        {
            var daysLate = DaysLate(debt);
            if (daysLate == 0)
            {
                onTimeCount++;
            }
            else
            {
                lateDays.Add(daysLate);
            }
        }

        double? onTimeRate = paid.Count > 0
            ? (double)onTimeCount / paid.Count
            : null;
        double? avgLateAmongLate = lateDays.Count > 0
            ? lateDays.Average()
            : null;

        var reasons = new List<LendingTrustReasonCode>();
        if (openActive.Count > 0)
        {
            reasons.Add(LendingTrustReasonCode.HasOpenDebts);
        }

        if (lateDays.Count > 0)
        {
            reasons.Add(LendingTrustReasonCode.LateRepayments);
        }

        var verdict = MapVerdict(onTimeRate, lateDays.Count, avgLateAmongLate, openActive.Count);
        if (verdict == LendingTrustVerdict.WorthIt)
        {
            reasons.Add(LendingTrustReasonCode.StrongOnTimeHistory);
        }

        if (reasons.Count == 0)
        {
            // Paid history with no soft flags still needs at least one reason for WorthIt;
            // open-only edge with Caution already has HasOpenDebts.
            reasons.Add(LendingTrustReasonCode.StrongOnTimeHistory);
        }

        return new LendingTrustAdvice(
            verdict,
            reasons,
            OverdueOpenCount: 0,
            OpenActiveCount: openActive.Count,
            PaidCount: paid.Count,
            OnTimePaidCount: onTimeCount,
            LatePaidCount: lateDays.Count,
            OnTimeRate: onTimeRate,
            AverageLateDaysAmongLate: avgLateAmongLate);
    }

    private static LendingTrustVerdict MapVerdict(
        double? onTimeRate,
        int latePaidCount,
        double? avgLateAmongLate,
        int openActiveCount)
    {
        if (latePaidCount > 0
            && ((onTimeRate is < 0.5) || (avgLateAmongLate is > 14)))
        {
            return LendingTrustVerdict.NotRecommended;
        }

        if (openActiveCount > 0
            || latePaidCount > 0
            || (onTimeRate is < 0.8))
        {
            return LendingTrustVerdict.Caution;
        }

        return LendingTrustVerdict.WorthIt;
    }

    private static int DaysLate(Debt debt)
    {
        var closedOn = debt.Payments.Count > 0
            ? DateOnly.FromDateTime(debt.Payments.Max(p => p.PaidAt).UtcDateTime)
            : debt.DueOn;
        var days = closedOn.DayNumber - debt.DueOn.DayNumber;
        return days < 0 ? 0 : days;
    }

    private static bool IsOpenLike(DebtStatus status) =>
        status is DebtStatus.Open or DebtStatus.PartiallyPaid;
}
