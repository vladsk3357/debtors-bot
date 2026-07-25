using DebtorsBot.Domain.Enums;
using DebtorsBot.Domain.Services;
using Xunit;

namespace DebtorsBot.Domain.Tests;

public class DebtHealthEvaluatorTests
{
    private static readonly DateOnly Today = new(2026, 7, 26);

    [Fact]
    public void Overdue_IsOffTrack()
    {
        Assert.Equal(DebtTrackHealth.OffTrack, DebtHealthEvaluator.EvaluateDueDate(Today.AddDays(-1), Today));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void DueWithinThreeDays_IsAtRisk(int daysUntilDue)
    {
        Assert.Equal(DebtTrackHealth.AtRisk, DebtHealthEvaluator.EvaluateDueDate(Today.AddDays(daysUntilDue), Today));
    }

    [Fact]
    public void DueLater_IsOnTrack()
    {
        Assert.Equal(DebtTrackHealth.OnTrack, DebtHealthEvaluator.EvaluateDueDate(Today.AddDays(4), Today));
    }

    [Fact]
    public void Aggregate_PrefersWorst()
    {
        Assert.Equal(
            DebtTrackHealth.OffTrack,
            DebtHealthEvaluator.Aggregate([DebtTrackHealth.OnTrack, DebtTrackHealth.AtRisk, DebtTrackHealth.OffTrack]));
        Assert.Equal(
            DebtTrackHealth.AtRisk,
            DebtHealthEvaluator.Aggregate([DebtTrackHealth.OnTrack, DebtTrackHealth.AtRisk]));
        Assert.Equal(
            DebtTrackHealth.OnTrack,
            DebtHealthEvaluator.Aggregate([DebtTrackHealth.OnTrack]));
    }
}
