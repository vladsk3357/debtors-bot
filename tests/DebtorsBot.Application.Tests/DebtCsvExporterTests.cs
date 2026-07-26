using System.Text;
using DebtorsBot.Application.Abstractions;
using DebtorsBot.Application.Bot;
using DebtorsBot.Domain.Enums;

namespace DebtorsBot.Application.Tests;

public sealed class DebtCsvExporterTests
{
    [Fact]
    public void BuildCsv_StartsWithUtf8Bom_AndHeader()
    {
        var bytes = DebtCsvExporter.BuildCsv([]);
        Assert.Equal(0xEF, bytes[0]);
        Assert.Equal(0xBB, bytes[1]);
        Assert.Equal(0xBF, bytes[2]);

        var text = Encoding.UTF8.GetString(bytes);
        Assert.StartsWith(
            "DebtId,Debtor,Username,Status,Principal,TotalOwed,Remaining,Currency,BorrowedOn,DueOn,PromisedOn,EffectiveDueOn,HasInstallmentPlan,InterestType,InterestRate,FeeAmount,Notes,TrackHealth,PaymentCount",
            text.TrimStart('\uFEFF'));
    }

    [Fact]
    public void Escape_QuotesFieldsWithCommaOrQuote()
    {
        Assert.Equal("plain", DebtCsvExporter.Escape("plain"));
        Assert.Equal("\"a,b\"", DebtCsvExporter.Escape("a,b"));
        Assert.Equal("\"say \"\"hi\"\"\"", DebtCsvExporter.Escape("say \"hi\""));
    }

    [Fact]
    public void BuildCsv_WritesDebtRow_WithInvariantDecimalsAndDates()
    {
        var paymentId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var debtId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var summary = new DebtSummary(
            debtId,
            "Alice, Bob",
            "alice",
            100.5m,
            110.5m,
            60.25m,
            CurrencyCode.UAH,
            new DateOnly(2026, 1, 2),
            new DateOnly(2026, 2, 3),
            null,
            new DateOnly(2026, 2, 3),
            DebtScheduleSource.Contractual,
            false,
            null,
            null,
            DebtStatus.PartiallyPaid,
            InterestType.FixedFee,
            0m,
            10.5m,
            "note \"x\"",
            DebtTrackHealth.AtRisk,
            [new PaymentLine(paymentId, 50.25m, DateTimeOffset.Parse("2026-01-15T12:00:00Z"), PaymentMethod.Cash, null)],
            []);

        var text = Encoding.UTF8.GetString(DebtCsvExporter.BuildCsv([summary])).TrimStart('\uFEFF');
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal(2, lines.Length);
        Assert.Contains("22222222-2222-2222-2222-222222222222", lines[1]);
        Assert.Contains("\"Alice, Bob\"", lines[1]);
        Assert.Contains("100.5", lines[1]);
        Assert.Contains("110.5", lines[1]);
        Assert.Contains("60.25", lines[1]);
        Assert.Contains("2026-01-02", lines[1]);
        Assert.Contains("2026-02-03", lines[1]);
        Assert.Contains("false", lines[1]);
        Assert.Contains("\"note \"\"x\"\"\"", lines[1]);
        Assert.Contains(",1", lines[1]);
    }

    [Fact]
    public void BuildFileName_UsesUtcTimestamp()
    {
        var name = DebtCsvExporter.BuildFileName(new DateTimeOffset(2026, 7, 26, 14, 30, 5, TimeSpan.Zero));
        Assert.Equal("debts-20260726-143005.csv", name);
    }
}
