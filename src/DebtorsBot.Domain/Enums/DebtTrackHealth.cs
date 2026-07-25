namespace DebtorsBot.Domain.Enums;

/// <summary>
/// PM-style schedule health for an open debt relative to its due date.
/// </summary>
public enum DebtTrackHealth
{
    OnTrack = 0,
    AtRisk = 1,
    OffTrack = 2
}
