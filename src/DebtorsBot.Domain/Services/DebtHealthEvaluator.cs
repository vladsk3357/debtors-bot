using DebtorsBot.Domain.Entities;
using DebtorsBot.Domain.Enums;

namespace DebtorsBot.Domain.Services;

public static class DebtHealthEvaluator
{
    public const int AtRiskDaysInclusive = 3;

    public static DebtTrackHealth Evaluate(Debt debt, DateOnly today)
    {
        if (debt.Status is DebtStatus.Paid or DebtStatus.Cancelled)
        {
            return DebtTrackHealth.OnTrack;
        }

        if (DebtBalanceCalculator.Remaining(debt) <= 0)
        {
            return DebtTrackHealth.OnTrack;
        }

        return EvaluateDueDate(DebtSchedule.EffectiveDueOn(debt), today);
    }

    public static DebtTrackHealth EvaluateDueDate(DateOnly dueOn, DateOnly today)
    {
        if (dueOn < today)
        {
            return DebtTrackHealth.OffTrack;
        }

        var daysUntilDue = dueOn.DayNumber - today.DayNumber;
        if (daysUntilDue <= AtRiskDaysInclusive)
        {
            return DebtTrackHealth.AtRisk;
        }

        return DebtTrackHealth.OnTrack;
    }

    public static DebtTrackHealth Aggregate(IEnumerable<DebtTrackHealth> items)
    {
        var worst = DebtTrackHealth.OnTrack;
        foreach (var item in items)
        {
            if (item == DebtTrackHealth.OffTrack)
            {
                return DebtTrackHealth.OffTrack;
            }

            if (item == DebtTrackHealth.AtRisk)
            {
                worst = DebtTrackHealth.AtRisk;
            }
        }

        return worst;
    }
}
