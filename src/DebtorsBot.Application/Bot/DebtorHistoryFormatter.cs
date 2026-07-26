using System.Globalization;
using System.Text;
using DebtorsBot.Application.Abstractions;
using DebtorsBot.Application.Localization;
using DebtorsBot.Domain.Enums;

namespace DebtorsBot.Application.Bot;

public sealed class DebtorHistoryFormatter
{
    public const int TelegramMessageLimit = 4096;
    public const int ProgressBarWidth = 10;

    private readonly IBotLocalizer _localizer;
    private readonly BotUi _ui;

    public DebtorHistoryFormatter(IBotLocalizer localizer, BotUi ui)
    {
        _localizer = localizer;
        _ui = ui;
    }

    public string FormatLedger(
        DebtorListItem debtor,
        IReadOnlyList<DebtSummary> debts,
        string lang,
        int maxLength = TelegramMessageLimit)
    {
        var header = string.IsNullOrWhiteSpace(debtor.TelegramUsername)
            ? _localizer.Get(LocaleKeys.HistoryHeader, lang, debtor.DisplayName)
            : _localizer.Get(
                LocaleKeys.HistoryHeaderWithUsername,
                lang,
                debtor.DisplayName,
                debtor.TelegramUsername);

        if (debts.Count == 0)
        {
            return header + "\n\n" + _localizer.Get(LocaleKeys.HistoryEmpty, lang);
        }

        var sections = debts.Select(d => FormatDebtSection(d, lang)).ToList();
        return FitMessage(header, sections, lang, maxLength);
    }

    public static string ProgressBar(decimal remaining, decimal total, int width = ProgressBarWidth)
    {
        if (width <= 0)
        {
            return string.Empty;
        }

        if (total <= 0)
        {
            return new string('▓', width);
        }

        var paidRatio = 1m - (remaining / total);
        if (paidRatio < 0m)
        {
            paidRatio = 0m;
        }
        else if (paidRatio > 1m)
        {
            paidRatio = 1m;
        }

        var filled = (int)Math.Round(paidRatio * width, MidpointRounding.AwayFromZero);
        if (filled < 0)
        {
            filled = 0;
        }
        else if (filled > width)
        {
            filled = width;
        }

        return new string('▓', filled) + new string('░', width - filled);
    }

    public static int PercentPaid(decimal remaining, decimal total)
    {
        if (total <= 0)
        {
            return 100;
        }

        var paidRatio = 1m - (remaining / total);
        if (paidRatio < 0m)
        {
            paidRatio = 0m;
        }
        else if (paidRatio > 1m)
        {
            paidRatio = 1m;
        }

        return (int)Math.Round(paidRatio * 100m, MidpointRounding.AwayFromZero);
    }

    public static string FitMessage(
        string header,
        IReadOnlyList<string> sections,
        Func<int, string> truncatedFooter,
        int maxLength)
    {
        if (sections.Count == 0)
        {
            return header;
        }

        var included = new List<string>();
        for (var i = 0; i < sections.Count; i++)
        {
            included.Add(sections[i]);
            var omitted = sections.Count - included.Count;
            var candidate = Build(header, included, omitted > 0 ? truncatedFooter(omitted) : null);
            if (candidate.Length <= maxLength)
            {
                continue;
            }

            included.RemoveAt(included.Count - 1);
            omitted = sections.Count - included.Count;
            if (included.Count == 0)
            {
                var forced = header + "\n\n" + sections[0];
                if (forced.Length <= maxLength)
                {
                    return forced;
                }

                return forced[..maxLength];
            }

            return Build(header, included, omitted > 0 ? truncatedFooter(omitted) : null);
        }

        return Build(header, included, null);
    }

    private string FitMessage(
        string header,
        IReadOnlyList<string> sections,
        string lang,
        int maxLength) =>
        FitMessage(
            header,
            sections,
            omitted => _localizer.Get(LocaleKeys.HistoryTruncated, lang, omitted),
            maxLength);

    private string FormatDebtSection(DebtSummary debt, string lang)
    {
        var sb = new StringBuilder();
        sb.Append(
            _localizer.Get(
                LocaleKeys.HistoryDebtItem,
                lang,
                StatusLabel(debt.Status, lang),
                debt.Remaining,
                debt.Currency,
                debt.TotalOwed,
                debt.BorrowedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                debt.DueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));

        if (debt.Status is DebtStatus.Open or DebtStatus.PartiallyPaid)
        {
            sb.Append('\n');
            sb.Append(
                _localizer.Get(
                    LocaleKeys.HistoryProgress,
                    lang,
                    ProgressBar(debt.Remaining, debt.TotalOwed),
                    PercentPaid(debt.Remaining, debt.TotalOwed)));
        }

        if (debt.Payments.Count > 0)
        {
            sb.Append('\n');
            sb.Append(_localizer.Get(LocaleKeys.PaymentHistoryHeader, lang));
            foreach (var payment in debt.Payments)
            {
                sb.Append('\n');
                sb.Append(FormatPaymentLine(debt, payment, lang));
            }
        }

        return sb.ToString();
    }

    private string FormatPaymentLine(DebtSummary debt, PaymentLine payment, string lang)
    {
        var date = payment.PaidAt.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var method = _ui.PaymentMethodLabel(payment.Method, lang);
        if (!string.IsNullOrWhiteSpace(payment.Note) && payment.Method == PaymentMethod.Other)
        {
            return _localizer.Get(
                LocaleKeys.PaymentHistoryItemWithNote,
                lang,
                payment.Amount,
                debt.Currency,
                method,
                payment.Note,
                date);
        }

        return _localizer.Get(
            LocaleKeys.PaymentHistoryItem,
            lang,
            payment.Amount,
            debt.Currency,
            method,
            date);
    }

    private string StatusLabel(DebtStatus status, string lang) =>
        status switch
        {
            DebtStatus.Open => _localizer.Get(LocaleKeys.HistoryStatusOpen, lang),
            DebtStatus.PartiallyPaid => _localizer.Get(LocaleKeys.HistoryStatusPartiallyPaid, lang),
            DebtStatus.Paid => _localizer.Get(LocaleKeys.HistoryStatusPaid, lang),
            DebtStatus.Cancelled => _localizer.Get(LocaleKeys.HistoryStatusCancelled, lang),
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
        };

    private static string Build(string header, IReadOnlyList<string> sections, string? footer)
    {
        var sb = new StringBuilder(header);
        foreach (var section in sections)
        {
            sb.Append("\n\n");
            sb.Append(section);
        }

        if (footer is not null)
        {
            sb.Append("\n\n");
            sb.Append(footer);
        }

        return sb.ToString();
    }
}
