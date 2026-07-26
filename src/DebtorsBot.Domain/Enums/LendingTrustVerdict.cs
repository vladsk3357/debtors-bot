namespace DebtorsBot.Domain.Enums;

/// <summary>
/// Advisory signal for whether past repayment history supports lending again.
/// Separate from <see cref="DebtTrackHealth"/> (schedule health).
/// </summary>
public enum LendingTrustVerdict
{
    Unknown = 0,
    WorthIt = 1,
    Caution = 2,
    NotRecommended = 3
}
