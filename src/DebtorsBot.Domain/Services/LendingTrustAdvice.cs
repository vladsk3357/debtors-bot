using DebtorsBot.Domain.Enums;

namespace DebtorsBot.Domain.Services;

public sealed record LendingTrustAdvice(
    LendingTrustVerdict Verdict,
    IReadOnlyList<LendingTrustReasonCode> Reasons,
    int OverdueOpenCount = 0,
    int OpenActiveCount = 0,
    int PaidCount = 0,
    int OnTimePaidCount = 0,
    int LatePaidCount = 0,
    double? OnTimeRate = null,
    double? AverageLateDaysAmongLate = null);
