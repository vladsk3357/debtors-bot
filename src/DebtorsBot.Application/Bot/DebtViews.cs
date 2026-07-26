using System.Globalization;
using DebtorsBot.Application.Abstractions;
using DebtorsBot.Application.Localization;
using DebtorsBot.Domain.Enums;
using DebtorsBot.Domain.Services;

namespace DebtorsBot.Application.Bot;

public sealed class DebtViews
{
    private readonly IDebtService _debts;
    private readonly IBotLocalizer _localizer;
    private readonly BotUi _ui;
    private readonly DebtorHistoryFormatter _history;

    public DebtViews(
        IDebtService debts,
        IBotLocalizer localizer,
        BotUi ui,
        DebtorHistoryFormatter history)
    {
        _debts = debts;
        _localizer = localizer;
        _ui = ui;
        _history = history;
    }

    public async Task<BotReply> ListOpenAsync(long ownerId, string lang, bool forPayment, CancellationToken ct)
    {
        var debts = await _debts.ListOpenDebtsAsync(ownerId, ct);
        if (debts.Count == 0)
        {
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.NoOpenDebts, lang),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        var lines = debts.Select(d =>
            _localizer.Get(
                LocaleKeys.DebtListItem,
                lang,
                d.DebtorDisplayName,
                d.Remaining,
                d.Currency,
                d.EffectiveDueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                HealthLabel(d.TrackHealth, lang)));

        var buttons = debts.Select(d => new[]
        {
            new BotButton
            {
                Text = $"{HealthEmoji(d.TrackHealth)} {d.DebtorDisplayName}: {d.Remaining} {d.Currency}",
                CallbackData = forPayment ? $"{CallbackData.PayPrefix}{d.Id}" : $"{CallbackData.DebtPrefix}{d.Id}"
            }
        }).ToList();

        return new BotReply
        {
            Text = string.Join('\n', lines),
            InlineKeyboard = buttons,
            ReplyKeyboard = _ui.MainReplyKeyboard(lang)
        };
    }

    public async Task<BotReply> ListHistoryDebtorsAsync(long ownerId, string lang, CancellationToken ct)
    {
        var debtors = await _debts.ListDebtorsAsync(ownerId, ct);
        if (debtors.Count == 0)
        {
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.HistoryNoDebtors, lang),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        var buttons = debtors.Select(d =>
        {
            var label = string.IsNullOrWhiteSpace(d.TelegramUsername)
                ? d.DisplayName
                : $"{d.DisplayName} (@{d.TelegramUsername})";
            return new[]
            {
                new BotButton
                {
                    Text = label,
                    CallbackData = $"{CallbackData.HistoryDebtorPrefix}{d.Id}"
                }
            };
        }).ToList();

        return new BotReply
        {
            Text = _localizer.Get(LocaleKeys.HistoryAskDebtor, lang),
            InlineKeyboard = buttons,
            ReplyKeyboard = _ui.MainReplyKeyboard(lang)
        };
    }

    public async Task<BotReply> DebtorHistoryAsync(long ownerId, Guid debtorId, string lang, CancellationToken ct)
    {
        var debtor = await _debts.GetDebtorAsync(ownerId, debtorId, ct);
        if (debtor is null)
        {
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.DebtNotFound, lang),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        var debts = await _debts.ListDebtsForDebtorAsync(ownerId, debtorId, ct);
        var text = _history.FormatLedger(debtor, debts, lang);
        var buttons = debts.Select(d => new[]
        {
            new BotButton
            {
                Text = $"{StatusEmoji(d.Status)} {d.Remaining} {d.Currency} · {d.BorrowedOn:yyyy-MM-dd}",
                CallbackData = $"{CallbackData.DebtPrefix}{d.Id}"
            }
        }).ToList();

        return new BotReply
        {
            Text = text,
            InlineKeyboard = buttons.Count == 0 ? null : buttons,
            ReplyKeyboard = _ui.MainReplyKeyboard(lang)
        };
    }

    public BotReply Details(DebtSummary summary, string lang)
    {
        var text = _localizer.Get(
            LocaleKeys.DebtListItem,
            lang,
            summary.DebtorDisplayName,
            summary.Remaining,
            summary.Currency,
            summary.EffectiveDueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            HealthLabel(summary.TrackHealth, lang));

        var extra = new List<string>();
        if (summary.PromisedOn is { } promised && !summary.HasInstallmentPlan)
        {
            extra.Add(_localizer.Get(
                LocaleKeys.DebtPromisedLine,
                lang,
                promised.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                summary.DueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
        }

        if (summary.HasInstallmentPlan)
        {
            extra.Add(_localizer.Get(LocaleKeys.PlanHeader, lang));
            if (summary.NextInstallmentDueOn is { } nextDue && summary.NextInstallmentAmount is { } nextAmount)
            {
                var nextSeq = summary.Installments
                    .FirstOrDefault(i => i.Status != InstallmentProgressStatus.Covered)
                    ?.Sequence ?? summary.Installments.Count;
                extra.Add(_localizer.Get(
                    LocaleKeys.PlanNext,
                    lang,
                    nextAmount,
                    summary.Currency,
                    nextDue.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    nextSeq,
                    summary.Installments.Count));
            }

            foreach (var item in summary.Installments)
            {
                var statusLabel = item.Status switch
                {
                    InstallmentProgressStatus.Covered => _localizer.Get(LocaleKeys.PlanStatusCovered, lang),
                    InstallmentProgressStatus.Partial => _localizer.Get(LocaleKeys.PlanStatusPartial, lang),
                    InstallmentProgressStatus.Unpaid => _localizer.Get(LocaleKeys.PlanStatusUnpaid, lang),
                    _ => throw new ArgumentOutOfRangeException(nameof(item.Status), item.Status, null)
                };
                extra.Add(_localizer.Get(
                    LocaleKeys.PlanItem,
                    lang,
                    item.Sequence,
                    item.Amount,
                    summary.Currency,
                    item.DueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    statusLabel));
            }
        }

        if (extra.Count > 0)
        {
            text = text + "\n" + string.Join('\n', extra);
        }

        if (summary.Payments.Count > 0)
        {
            var lines = new List<string>
            {
                text,
                string.Empty,
                _localizer.Get(LocaleKeys.PaymentHistoryHeader, lang)
            };
            lines.AddRange(summary.Payments.Select(p =>
            {
                var date = p.PaidAt.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var method = _ui.PaymentMethodLabel(p.Method, lang);
                if (!string.IsNullOrWhiteSpace(p.Note) && p.Method == PaymentMethod.Other)
                {
                    return _localizer.Get(
                        LocaleKeys.PaymentHistoryItemWithNote,
                        lang,
                        p.Amount,
                        summary.Currency,
                        method,
                        p.Note,
                        date);
                }

                return _localizer.Get(
                    LocaleKeys.PaymentHistoryItem,
                    lang,
                    p.Amount,
                    summary.Currency,
                    method,
                    date);
            }));
            text = string.Join('\n', lines);
        }

        var actions = ActionKeyboard(summary, lang);
        return new BotReply
        {
            Text = text,
            InlineKeyboard = actions.Count == 0 ? null : actions,
            ReplyKeyboard = _ui.MainReplyKeyboard(lang)
        };
    }

    public async Task<BotReply> PortfolioHealthAsync(long ownerId, string lang, CancellationToken ct)
    {
        var debts = await _debts.ListOpenDebtsAsync(ownerId, ct);
        if (debts.Count == 0)
        {
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.NoOpenDebts, lang),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        var offTrack = debts.Where(d => d.TrackHealth == DebtTrackHealth.OffTrack).ToList();
        var atRisk = debts.Where(d => d.TrackHealth == DebtTrackHealth.AtRisk).ToList();
        var onTrack = debts.Where(d => d.TrackHealth == DebtTrackHealth.OnTrack).ToList();
        var overall = DebtHealthEvaluator.Aggregate(debts.Select(d => d.TrackHealth));

        var lines = new List<string>
        {
            _localizer.Get(
                LocaleKeys.HealthSummary,
                lang,
                HealthLabel(overall, lang),
                offTrack.Count,
                atRisk.Count,
                onTrack.Count)
        };

        if (offTrack.Count == 0 && atRisk.Count == 0)
        {
            lines.Add(_localizer.Get(LocaleKeys.HealthAllClear, lang));
        }

        if (offTrack.Count > 0)
        {
            lines.Add(string.Empty);
            lines.Add(_localizer.Get(LocaleKeys.HealthSectionOffTrack, lang));
            lines.AddRange(offTrack.Select(d => FormatHealthDebtLine(d, lang)));
        }

        if (atRisk.Count > 0)
        {
            lines.Add(string.Empty);
            lines.Add(_localizer.Get(LocaleKeys.HealthSectionAtRisk, lang));
            lines.AddRange(atRisk.Select(d => FormatHealthDebtLine(d, lang)));
        }

        var attention = offTrack.Concat(atRisk).ToList();
        var buttons = attention.Select(d => new[]
        {
            new BotButton
            {
                Text = $"{HealthEmoji(d.TrackHealth)} {d.DebtorDisplayName}: {d.Remaining} {d.Currency}",
                CallbackData = $"{CallbackData.DebtPrefix}{d.Id}"
            }
        }).ToList();

        return new BotReply
        {
            Text = string.Join('\n', lines),
            InlineKeyboard = buttons.Count > 0 ? buttons : null,
            ReplyKeyboard = _ui.MainReplyKeyboard(lang)
        };
    }

    public IReadOnlyList<IReadOnlyList<BotButton>> ActionKeyboard(DebtSummary summary, string lang)
    {
        if (summary.Status == DebtStatus.Cancelled)
        {
            return [];
        }

        var rows = new List<IReadOnlyList<BotButton>>();

        if (summary.Status is DebtStatus.Open or DebtStatus.PartiallyPaid)
        {
            rows.Add(
            [
                new BotButton { Text = _localizer.Get(LocaleKeys.MenuRecordPayment, lang), CallbackData = $"{CallbackData.PayPrefix}{summary.Id}" },
                new BotButton { Text = _localizer.Get(LocaleKeys.MarkAsPaid, lang), CallbackData = $"{CallbackData.MarkPaidPrefix}{summary.Id}" }
            ]);
            rows.Add(
            [
                new BotButton { Text = _localizer.Get(LocaleKeys.EditDebt, lang), CallbackData = $"{CallbackData.EditPrefix}{summary.Id}" },
                new BotButton { Text = _localizer.Get(LocaleKeys.PlanButton, lang), CallbackData = $"{CallbackData.PlanPrefix}{summary.Id}" }
            ]);
        }

        if (summary.Payments.Count > 0)
        {
            rows.Add(
            [
                new BotButton
                {
                    Text = _localizer.Get(LocaleKeys.FixPayments, lang),
                    CallbackData = $"{CallbackData.FixPaymentsPrefix}{summary.Id}"
                }
            ]);
        }

        if (summary.Status is DebtStatus.Open or DebtStatus.PartiallyPaid)
        {
            rows.Add(
            [
                new BotButton
                {
                    Text = _localizer.Get(LocaleKeys.CancelDebt, lang),
                    CallbackData = $"{CallbackData.CancelDebtPrefix}{summary.Id}"
                }
            ]);
        }

        return rows;
    }

    public string HealthLabel(DebtTrackHealth health, string lang) =>
        health switch
        {
            DebtTrackHealth.OnTrack => _localizer.Get(LocaleKeys.HealthOnTrack, lang),
            DebtTrackHealth.AtRisk => _localizer.Get(LocaleKeys.HealthAtRisk, lang),
            DebtTrackHealth.OffTrack => _localizer.Get(LocaleKeys.HealthOffTrack, lang),
            _ => throw new ArgumentOutOfRangeException(nameof(health), health, null)
        };

    public static string HealthEmoji(DebtTrackHealth health) =>
        health switch
        {
            DebtTrackHealth.OnTrack => "🟢",
            DebtTrackHealth.AtRisk => "🟡",
            DebtTrackHealth.OffTrack => "🔴",
            _ => throw new ArgumentOutOfRangeException(nameof(health), health, null)
        };

    public async Task<BotReply> DetailsOrNotFoundAsync(long ownerId, Guid debtId, string lang, CancellationToken ct)
    {
        var summary = await _debts.GetDebtAsync(ownerId, debtId, ct);
        return summary is null
            ? new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) }
            : Details(summary, lang);
    }

    public async Task<BotReply?> TryHandleCancelCallbackAsync(
        long ownerId,
        string lang,
        string data,
        CancellationToken ct)
    {
        if (data.StartsWith(CallbackData.CancelDebtYesPrefix, StringComparison.Ordinal))
        {
            if (!Guid.TryParse(data[CallbackData.CancelDebtYesPrefix.Length..], out var debtId))
            {
                return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
            }

            var cancelled = await _debts.CancelDebtAsync(ownerId, debtId, ct);
            if (cancelled is null)
            {
                return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotEditable, lang) };
            }

            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.DebtCancelledSuccess, lang, cancelled.DebtorDisplayName),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        if (data.StartsWith(CallbackData.CancelDebtNoPrefix, StringComparison.Ordinal))
        {
            if (!Guid.TryParse(data[CallbackData.CancelDebtNoPrefix.Length..], out var debtId))
            {
                return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
            }

            return await DetailsOrNotFoundAsync(ownerId, debtId, lang, ct);
        }

        if (data.StartsWith(CallbackData.CancelDebtPrefix, StringComparison.Ordinal))
        {
            if (!Guid.TryParse(data[CallbackData.CancelDebtPrefix.Length..], out var debtId))
            {
                return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
            }

            var summary = await _debts.GetDebtAsync(ownerId, debtId, ct);
            if (summary is null || summary.Status is DebtStatus.Paid or DebtStatus.Cancelled)
            {
                return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotEditable, lang) };
            }

            return new BotReply
            {
                Text = _localizer.Get(
                    LocaleKeys.CancelDebtConfirm,
                    lang,
                    summary.DebtorDisplayName,
                    summary.Remaining,
                    summary.Currency),
                InlineKeyboard =
                [
                    [
                        new BotButton
                        {
                            Text = _localizer.Get(LocaleKeys.CommonYes, lang),
                            CallbackData = $"{CallbackData.CancelDebtYesPrefix}{summary.Id}"
                        },
                        new BotButton
                        {
                            Text = _localizer.Get(LocaleKeys.CommonNo, lang),
                            CallbackData = $"{CallbackData.CancelDebtNoPrefix}{summary.Id}"
                        }
                    ]
                ],
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        return null;
    }

    private string FormatHealthDebtLine(DebtSummary d, string lang) =>
        _localizer.Get(
            LocaleKeys.DebtListItem,
            lang,
            d.DebtorDisplayName,
            d.Remaining,
            d.Currency,
            d.EffectiveDueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            HealthLabel(d.TrackHealth, lang));

    private static string StatusEmoji(DebtStatus status) =>
        status switch
        {
            DebtStatus.Open => "🟢",
            DebtStatus.PartiallyPaid => "🟡",
            DebtStatus.Paid => "✅",
            DebtStatus.Cancelled => "✖️",
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
        };
}
