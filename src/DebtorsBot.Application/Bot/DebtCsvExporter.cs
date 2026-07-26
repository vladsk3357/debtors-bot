using System.Globalization;
using System.Text;
using DebtorsBot.Application.Abstractions;

namespace DebtorsBot.Application.Bot;

public static class DebtCsvExporter
{
    public const int MaxInlineResults = 20;

    private static readonly UTF8Encoding Utf8Bom = new(encoderShouldEmitUTF8Identifier: true);

    public static string BuildFileName(DateTimeOffset utcNow) =>
        $"debts-{utcNow.UtcDateTime:yyyyMMdd-HHmmss}.csv";

    public static byte[] BuildCsv(IReadOnlyList<DebtSummary> debts)
    {
        var sb = new StringBuilder();
        sb.AppendLine(
            "DebtId,Debtor,Username,Status,Principal,TotalOwed,Remaining,Currency,BorrowedOn,DueOn,PromisedOn,EffectiveDueOn,HasInstallmentPlan,InterestType,InterestRate,FeeAmount,Notes,TrackHealth,PaymentCount");

        foreach (var d in debts)
        {
            sb.Append(Escape(d.Id.ToString()))
                .Append(',')
                .Append(Escape(d.DebtorDisplayName))
                .Append(',')
                .Append(Escape(d.DebtorUsername ?? string.Empty))
                .Append(',')
                .Append(Escape(d.Status.ToString()))
                .Append(',')
                .Append(FormatDecimal(d.Principal))
                .Append(',')
                .Append(FormatDecimal(d.TotalOwed))
                .Append(',')
                .Append(FormatDecimal(d.Remaining))
                .Append(',')
                .Append(Escape(d.Currency.ToString()))
                .Append(',')
                .Append(d.BorrowedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                .Append(',')
                .Append(d.DueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                .Append(',')
                .Append(d.PromisedOn?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty)
                .Append(',')
                .Append(d.EffectiveDueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                .Append(',')
                .Append(d.HasInstallmentPlan ? "true" : "false")
                .Append(',')
                .Append(Escape(d.InterestType.ToString()))
                .Append(',')
                .Append(FormatDecimal(d.InterestRate))
                .Append(',')
                .Append(FormatDecimal(d.FeeAmount))
                .Append(',')
                .Append(Escape(d.Notes ?? string.Empty))
                .Append(',')
                .Append(Escape(d.TrackHealth.ToString()))
                .Append(',')
                .Append(d.Payments.Count.ToString(CultureInfo.InvariantCulture))
                .AppendLine();
        }

        var preamble = Utf8Bom.GetPreamble();
        var body = Utf8Bom.GetBytes(sb.ToString());
        var bytes = new byte[preamble.Length + body.Length];
        Buffer.BlockCopy(preamble, 0, bytes, 0, preamble.Length);
        Buffer.BlockCopy(body, 0, bytes, preamble.Length, body.Length);
        return bytes;
    }

    public static string Escape(string value)
    {
        if (value.Contains('"') || value.Contains(',') || value.Contains('\n') || value.Contains('\r'))
        {
            return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
        }

        return value;
    }

    private static string FormatDecimal(decimal value) =>
        value.ToString(CultureInfo.InvariantCulture);
}
