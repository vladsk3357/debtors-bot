using DebtorsBot.Application.Bot;

namespace DebtorsBot.Application.Tests;

public sealed class DebtorHistoryFormatterTests
{
    [Theory]
    [InlineData(100, 100, 0, "░░░░░░░░░░")]
    [InlineData(50, 100, 50, "▓▓▓▓▓░░░░░")]
    [InlineData(0, 100, 100, "▓▓▓▓▓▓▓▓▓▓")]
    [InlineData(25, 100, 75, "▓▓▓▓▓▓▓▓░░")]
    public void ProgressBar_AndPercent_MatchPaidRatio(
        decimal remaining,
        decimal total,
        int expectedPercent,
        string expectedBar)
    {
        Assert.Equal(expectedPercent, DebtorHistoryFormatter.PercentPaid(remaining, total));
        Assert.Equal(expectedBar, DebtorHistoryFormatter.ProgressBar(remaining, total));
    }

    [Fact]
    public void ProgressBar_WhenTotalZero_IsFull()
    {
        Assert.Equal(100, DebtorHistoryFormatter.PercentPaid(0, 0));
        Assert.Equal("▓▓▓▓▓▓▓▓▓▓", DebtorHistoryFormatter.ProgressBar(0, 0));
    }

    [Fact]
    public void FitMessage_IncludesAllSections_WhenUnderLimit()
    {
        var text = DebtorHistoryFormatter.FitMessage(
            "Header",
            ["A", "B"],
            omitted => $"…{omitted}",
            maxLength: 100);

        Assert.Equal("Header\n\nA\n\nB", text);
    }

    [Fact]
    public void FitMessage_TruncatesOlderSections_KeepingNewest()
    {
        var text = DebtorHistoryFormatter.FitMessage(
            "H",
            ["SECTION_ONE_AAAA", "SECTION_TWO_BBBB", "SECTION_THREE_CCCC"],
            omitted => $"OMIT:{omitted}",
            maxLength: 50);

        Assert.Contains("SECTION_ONE_AAAA", text);
        Assert.Contains("SECTION_TWO_BBBB", text);
        Assert.DoesNotContain("SECTION_THREE_CCCC", text);
        Assert.Contains("OMIT:1", text);
    }
}
