using System.Globalization;
using DebtorsBot.Application.Abstractions;
using DebtorsBot.Application.Localization;
using DebtorsBot.Domain.Enums;

namespace DebtorsBot.Application.Bot;

public sealed class FindDebtsWizard
{
    private const string KeyStatus = "status";
    private const string KeyCurrency = "currency";
    private const string KeyHealth = "health";
    private const string KeyDebtorId = "debtorId";
    private const string KeyDueFrom = "dueFrom";
    private const string KeyDueTo = "dueTo";

    private readonly IDebtService _debts;
    private readonly IConversationStateStore _state;
    private readonly IBotLocalizer _localizer;

    public FindDebtsWizard(
        IDebtService debts,
        IConversationStateStore state,
        IBotLocalizer localizer)
    {
        _debts = debts;
        _state = state;
        _localizer = localizer;
    }

    public async Task<BotReply> StartAsync(long telegramUserId, string lang, CancellationToken ct)
    {
        var state = DefaultState();
        await _state.SetAsync(telegramUserId, state, ct: ct);
        return await HubAsync(telegramUserId, lang, state, ct);
    }

    public async Task<BotReply> ContinueAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        return state.Step switch
        {
            WizardSteps.Menu => await HandleHubAsync(user, lang, state, update, ct),
            WizardSteps.PickDebtor => await HandlePickDebtorAsync(user, lang, state, update, ct),
            WizardSteps.DueFrom => await HandleDueFromAsync(user, lang, state, update, ct),
            WizardSteps.DueTo => await HandleDueToAsync(user, lang, state, update, ct),
            WizardSteps.Results => await HandleResultsAsync(user, lang, state, update, ct),
            _ => await HubAsync(user.TelegramUserId, lang, state, ct)
        };
    }

    public async Task<BotReply> StepBackAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        CancellationToken ct)
    {
        if (state.Step is WizardSteps.PickDebtor or WizardSteps.DueFrom or WizardSteps.DueTo or WizardSteps.Results)
        {
            state.Step = WizardSteps.Menu;
            await _state.SetAsync(user.TelegramUserId, state, ct: ct);
            return await HubAsync(user.TelegramUserId, lang, state, ct);
        }

        await _state.ClearAsync(user.TelegramUserId, ct);
        return new BotReply
        {
            Text = _localizer.Get(LocaleKeys.SteppedBack, lang) + "\n" + _localizer.Get(LocaleKeys.MainMenu, lang)
        };
    }

    private async Task<BotReply> HandleHubAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        var data = update.CallbackData;
        if (string.IsNullOrEmpty(data))
        {
            return await HubAsync(user.TelegramUserId, lang, state, ct);
        }

        if (data.StartsWith(CallbackData.FindStatusPrefix, StringComparison.Ordinal))
        {
            var code = data[CallbackData.FindStatusPrefix.Length..];
            if (Enum.TryParse<DebtStatusScope>(code, true, out var scope))
            {
                state.Data[KeyStatus] = scope.ToString();
            }

            await _state.SetAsync(user.TelegramUserId, state, ct: ct);
            return await HubAsync(user.TelegramUserId, lang, state, ct);
        }

        if (data.StartsWith(CallbackData.FindCurrencyPrefix, StringComparison.Ordinal))
        {
            var code = data[CallbackData.FindCurrencyPrefix.Length..];
            if (code.Equals("any", StringComparison.OrdinalIgnoreCase))
            {
                state.Data.Remove(KeyCurrency);
            }
            else if (Enum.TryParse<CurrencyCode>(code, true, out _))
            {
                state.Data[KeyCurrency] = code.ToUpperInvariant();
            }

            await _state.SetAsync(user.TelegramUserId, state, ct: ct);
            return await HubAsync(user.TelegramUserId, lang, state, ct);
        }

        if (data.StartsWith(CallbackData.FindHealthPrefix, StringComparison.Ordinal))
        {
            var code = data[CallbackData.FindHealthPrefix.Length..];
            if (code.Equals("any", StringComparison.OrdinalIgnoreCase))
            {
                state.Data.Remove(KeyHealth);
            }
            else if (Enum.TryParse<DebtTrackHealth>(code, true, out var health))
            {
                state.Data[KeyHealth] = health.ToString();
            }

            await _state.SetAsync(user.TelegramUserId, state, ct: ct);
            return await HubAsync(user.TelegramUserId, lang, state, ct);
        }

        if (data == CallbackData.FindAnyDebtor)
        {
            state.Data.Remove(KeyDebtorId);
            await _state.SetAsync(user.TelegramUserId, state, ct: ct);
            return await HubAsync(user.TelegramUserId, lang, state, ct);
        }

        if (data == CallbackData.FindPickDebtor)
        {
            return await BeginPickDebtorAsync(user.TelegramUserId, lang, state, ct);
        }

        if (data == CallbackData.FindDueFrom)
        {
            state.Step = WizardSteps.DueFrom;
            await _state.SetAsync(user.TelegramUserId, state, ct: ct);
            return DuePrompt(lang, LocaleKeys.FindAskDueFrom);
        }

        if (data == CallbackData.FindDueTo)
        {
            state.Step = WizardSteps.DueTo;
            await _state.SetAsync(user.TelegramUserId, state, ct: ct);
            return DuePrompt(lang, LocaleKeys.FindAskDueTo);
        }

        if (data == CallbackData.FindClearDue)
        {
            state.Data.Remove(KeyDueFrom);
            state.Data.Remove(KeyDueTo);
            await _state.SetAsync(user.TelegramUserId, state, ct: ct);
            return await HubAsync(user.TelegramUserId, lang, state, ct);
        }

        if (data == CallbackData.FindClear)
        {
            state = DefaultState();
            await _state.SetAsync(user.TelegramUserId, state, ct: ct);
            return await HubAsync(user.TelegramUserId, lang, state, ct);
        }

        if (data == CallbackData.FindResults)
        {
            return await ShowResultsAsync(user, lang, state, ct);
        }

        if (data == CallbackData.FindExport)
        {
            return await ExportAsync(user, lang, state, returnToResults: false, ct);
        }

        return await HubAsync(user.TelegramUserId, lang, state, ct);
    }

    private async Task<BotReply> HandlePickDebtorAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        var data = update.CallbackData;
        if (data == CallbackData.FindAnyDebtor)
        {
            state.Data.Remove(KeyDebtorId);
            state.Step = WizardSteps.Menu;
            await _state.SetAsync(user.TelegramUserId, state, ct: ct);
            return await HubAsync(user.TelegramUserId, lang, state, ct);
        }

        if (data?.StartsWith(CallbackData.FindDebtorPrefix, StringComparison.Ordinal) == true
            && Guid.TryParse(data[CallbackData.FindDebtorPrefix.Length..], out var debtorId))
        {
            var debtor = await _debts.GetDebtorAsync(user.TelegramUserId, debtorId, ct);
            if (debtor is null)
            {
                return await BeginPickDebtorAsync(user.TelegramUserId, lang, state, ct);
            }

            state.Data[KeyDebtorId] = debtorId.ToString();
            state.Step = WizardSteps.Menu;
            await _state.SetAsync(user.TelegramUserId, state, ct: ct);
            return await HubAsync(user.TelegramUserId, lang, state, ct);
        }

        return await BeginPickDebtorAsync(user.TelegramUserId, lang, state, ct);
    }

    private async Task<BotReply> HandleDueFromAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        if (!BotInput.TryParseDate(update, UserDate.Today(user), out var date))
        {
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.InvalidDate, lang) + "\n" + _localizer.Get(LocaleKeys.FindAskDueFrom, lang),
                InlineKeyboard = DueInline(lang)
            };
        }

        state.Data[KeyDueFrom] = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        state.Step = WizardSteps.Menu;
        await _state.SetAsync(user.TelegramUserId, state, ct: ct);
        return await HubAsync(user.TelegramUserId, lang, state, ct);
    }

    private async Task<BotReply> HandleDueToAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        if (!BotInput.TryParseDate(update, UserDate.Today(user), out var date))
        {
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.InvalidDate, lang) + "\n" + _localizer.Get(LocaleKeys.FindAskDueTo, lang),
                InlineKeyboard = DueInline(lang)
            };
        }

        state.Data[KeyDueTo] = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        state.Step = WizardSteps.Menu;
        await _state.SetAsync(user.TelegramUserId, state, ct: ct);
        return await HubAsync(user.TelegramUserId, lang, state, ct);
    }

    private async Task<BotReply> HandleResultsAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        var data = update.CallbackData;
        if (data == CallbackData.FindBackToFilters || data == CallbackData.NavBack)
        {
            state.Step = WizardSteps.Menu;
            await _state.SetAsync(user.TelegramUserId, state, ct: ct);
            return await HubAsync(user.TelegramUserId, lang, state, ct);
        }

        if (data == CallbackData.FindExport)
        {
            return await ExportAsync(user, lang, state, returnToResults: true, ct);
        }

        return await ShowResultsAsync(user, lang, state, ct);
    }

    private async Task<BotReply> BeginPickDebtorAsync(
        long ownerId,
        string lang,
        ConversationState state,
        CancellationToken ct)
    {
        var debtors = await _debts.ListDebtorsAsync(ownerId, ct);
        state.Step = WizardSteps.PickDebtor;
        await _state.SetAsync(ownerId, state, ct: ct);

        if (debtors.Count == 0)
        {
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.HistoryNoDebtors, lang),
                InlineKeyboard =
                [
                    [
                        new BotButton
                        {
                            Text = _localizer.Get(LocaleKeys.FindAnyDebtor, lang),
                            CallbackData = CallbackData.FindAnyDebtor
                        }
                    ]
                ]
            };
        }

        var rows = debtors
            .Take(DebtCsvExporter.MaxInlineResults)
            .Select(d => new[]
            {
                new BotButton
                {
                    Text = string.IsNullOrWhiteSpace(d.TelegramUsername)
                        ? d.DisplayName
                        : $"{d.DisplayName} (@{d.TelegramUsername})",
                    CallbackData = CallbackData.FindDebtorPrefix + d.Id
                }
            })
            .ToList();

        rows.Add(
        [
            new BotButton
            {
                Text = _localizer.Get(LocaleKeys.FindAnyDebtor, lang),
                CallbackData = CallbackData.FindAnyDebtor
            }
        ]);

        return new BotReply
        {
            Text = _localizer.Get(LocaleKeys.FindAskDebtor, lang),
            InlineKeyboard = rows
        };
    }

    private async Task<BotReply> ShowResultsAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        CancellationToken ct)
    {
        var filter = ReadFilter(state);
        var today = UserDate.Today(user);
        var debts = await _debts.SearchDebtsAsync(user.TelegramUserId, filter, today, ct);
        state.Step = WizardSteps.Results;
        await _state.SetAsync(user.TelegramUserId, state, ct: ct);

        if (debts.Count == 0)
        {
            state.Step = WizardSteps.Menu;
            await _state.SetAsync(user.TelegramUserId, state, ct: ct);
            var emptyHub = await HubAsync(user.TelegramUserId, lang, state, ct);
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.FindEmpty, lang) + "\n\n" + emptyHub.Text,
                InlineKeyboard = emptyHub.InlineKeyboard
            };
        }

        var shown = debts.Take(DebtCsvExporter.MaxInlineResults).ToList();
        var lines = shown.Select(d =>
            _localizer.Get(
                LocaleKeys.DebtListItem,
                lang,
                d.DebtorDisplayName,
                d.Remaining,
                d.Currency,
                d.EffectiveDueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                HealthLabel(d.TrackHealth, lang)));

        var header = _localizer.Get(LocaleKeys.FindResultsHeader, lang, debts.Count);
        if (debts.Count > shown.Count)
        {
            header += "\n" + _localizer.Get(LocaleKeys.FindResultsTruncated, lang, shown.Count);
        }

        var buttons = shown.Select(d => new[]
        {
            new BotButton
            {
                Text = $"{HealthEmoji(d.TrackHealth)} {d.DebtorDisplayName}: {d.Remaining} {d.Currency}",
                CallbackData = CallbackData.DebtPrefix + d.Id
            }
        }).ToList();

        buttons.Add(
        [
            new BotButton
            {
                Text = _localizer.Get(LocaleKeys.FindExportCsv, lang),
                CallbackData = CallbackData.FindExport
            }
        ]);
        buttons.Add(
        [
            new BotButton
            {
                Text = _localizer.Get(LocaleKeys.FindBackToFilters, lang),
                CallbackData = CallbackData.FindBackToFilters
            }
        ]);

        return new BotReply
        {
            Text = header + "\n\n" + string.Join("\n", lines),
            InlineKeyboard = buttons
        };
    }

    private async Task<BotReply> ExportAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        bool returnToResults,
        CancellationToken ct)
    {
        var filter = ReadFilter(state);
        var today = UserDate.Today(user);
        var debts = await _debts.SearchDebtsAsync(user.TelegramUserId, filter, today, ct);
        var fileName = DebtCsvExporter.BuildFileName(DateTimeOffset.UtcNow);
        var csv = DebtCsvExporter.BuildCsv(debts);
        var caption = _localizer.Get(LocaleKeys.FindExportCaption, lang, debts.Count);

        BotReply followUp;
        if (returnToResults)
        {
            followUp = await ShowResultsAsync(user, lang, state, ct);
        }
        else
        {
            followUp = await HubAsync(user.TelegramUserId, lang, state, ct);
        }

        return new BotReply
        {
            Text = followUp.Text,
            InlineKeyboard = followUp.InlineKeyboard,
            Document = new BotDocument
            {
                FileName = fileName,
                Content = csv,
                Caption = caption
            }
        };
    }

    private async Task<BotReply> HubAsync(
        long ownerId,
        string lang,
        ConversationState state,
        CancellationToken ct)
    {
        state.Step = WizardSteps.Menu;
        await _state.SetAsync(ownerId, state, ct: ct);

        var filter = ReadFilter(state);
        var debtorLabel = await DebtorLabelAsync(ownerId, filter.DebtorId, lang, ct);
        var summary = _localizer.Get(
            LocaleKeys.FindHubSummary,
            lang,
            StatusLabel(filter.Status, lang),
            filter.Currency?.ToString() ?? _localizer.Get(LocaleKeys.FindAny, lang),
            filter.Health is { } health ? HealthLabel(health, lang) : _localizer.Get(LocaleKeys.FindAny, lang),
            debtorLabel,
            filter.DueFrom?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                ?? _localizer.Get(LocaleKeys.FindAny, lang),
            filter.DueTo?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                ?? _localizer.Get(LocaleKeys.FindAny, lang));

        return new BotReply
        {
            Text = _localizer.Get(LocaleKeys.FindHub, lang) + "\n\n" + summary,
            InlineKeyboard = HubKeyboard(filter, lang)
        };
    }

    private IReadOnlyList<IReadOnlyList<BotButton>> HubKeyboard(DebtSearchFilter filter, string lang)
    {
        var statusMark = (DebtStatusScope scope) =>
            filter.Status == scope ? "✓ " : "";
        var currencyMark = (string? code) =>
            (code is null && filter.Currency is null)
            || (code is not null && filter.Currency?.ToString() == code)
                ? "✓ "
                : "";
        var healthMark = (DebtTrackHealth? health) =>
            filter.Health == health ? "✓ " : "";

        return
        [
            [
                new BotButton
                {
                    Text = statusMark(DebtStatusScope.OpenActive) + _localizer.Get(LocaleKeys.FindStatusOpen, lang),
                    CallbackData = CallbackData.FindStatusPrefix + DebtStatusScope.OpenActive
                },
                new BotButton
                {
                    Text = statusMark(DebtStatusScope.All) + _localizer.Get(LocaleKeys.FindStatusAll, lang),
                    CallbackData = CallbackData.FindStatusPrefix + DebtStatusScope.All
                }
            ],
            [
                new BotButton
                {
                    Text = statusMark(DebtStatusScope.Paid) + _localizer.Get(LocaleKeys.FindStatusPaid, lang),
                    CallbackData = CallbackData.FindStatusPrefix + DebtStatusScope.Paid
                },
                new BotButton
                {
                    Text = statusMark(DebtStatusScope.Cancelled) + _localizer.Get(LocaleKeys.FindStatusCancelled, lang),
                    CallbackData = CallbackData.FindStatusPrefix + DebtStatusScope.Cancelled
                }
            ],
            [
                new BotButton
                {
                    Text = currencyMark(null) + _localizer.Get(LocaleKeys.FindCurrencyAny, lang),
                    CallbackData = CallbackData.FindCurrencyPrefix + "any"
                },
                new BotButton
                {
                    Text = currencyMark("UAH") + "UAH",
                    CallbackData = CallbackData.FindCurrencyPrefix + "UAH"
                },
                new BotButton
                {
                    Text = currencyMark("EUR") + "EUR",
                    CallbackData = CallbackData.FindCurrencyPrefix + "EUR"
                },
                new BotButton
                {
                    Text = currencyMark("USD") + "USD",
                    CallbackData = CallbackData.FindCurrencyPrefix + "USD"
                }
            ],
            [
                new BotButton
                {
                    Text = healthMark(null) + _localizer.Get(LocaleKeys.FindHealthAny, lang),
                    CallbackData = CallbackData.FindHealthPrefix + "any"
                },
                new BotButton
                {
                    Text = healthMark(DebtTrackHealth.OffTrack) + _localizer.Get(LocaleKeys.HealthOffTrack, lang),
                    CallbackData = CallbackData.FindHealthPrefix + DebtTrackHealth.OffTrack
                }
            ],
            [
                new BotButton
                {
                    Text = healthMark(DebtTrackHealth.AtRisk) + _localizer.Get(LocaleKeys.HealthAtRisk, lang),
                    CallbackData = CallbackData.FindHealthPrefix + DebtTrackHealth.AtRisk
                },
                new BotButton
                {
                    Text = healthMark(DebtTrackHealth.OnTrack) + _localizer.Get(LocaleKeys.HealthOnTrack, lang),
                    CallbackData = CallbackData.FindHealthPrefix + DebtTrackHealth.OnTrack
                }
            ],
            [
                new BotButton
                {
                    Text = _localizer.Get(LocaleKeys.FindPickDebtor, lang),
                    CallbackData = CallbackData.FindPickDebtor
                },
                new BotButton
                {
                    Text = _localizer.Get(LocaleKeys.FindAnyDebtor, lang),
                    CallbackData = CallbackData.FindAnyDebtor
                }
            ],
            [
                new BotButton
                {
                    Text = _localizer.Get(LocaleKeys.FindDueFrom, lang),
                    CallbackData = CallbackData.FindDueFrom
                },
                new BotButton
                {
                    Text = _localizer.Get(LocaleKeys.FindDueTo, lang),
                    CallbackData = CallbackData.FindDueTo
                },
                new BotButton
                {
                    Text = _localizer.Get(LocaleKeys.FindClearDue, lang),
                    CallbackData = CallbackData.FindClearDue
                }
            ],
            [
                new BotButton
                {
                    Text = _localizer.Get(LocaleKeys.FindShowResults, lang),
                    CallbackData = CallbackData.FindResults
                },
                new BotButton
                {
                    Text = _localizer.Get(LocaleKeys.FindExportCsv, lang),
                    CallbackData = CallbackData.FindExport
                }
            ],
            [
                new BotButton
                {
                    Text = _localizer.Get(LocaleKeys.FindClearFilters, lang),
                    CallbackData = CallbackData.FindClear
                }
            ]
        ];
    }

    private BotReply DuePrompt(string lang, string promptKey) =>
        new()
        {
            Text = _localizer.Get(promptKey, lang),
            InlineKeyboard = DueInline(lang)
        };

    private IReadOnlyList<IReadOnlyList<BotButton>> DueInline(string lang) =>
    [
        [new BotButton { Text = _localizer.Get(LocaleKeys.Today, lang), CallbackData = CallbackData.DateToday }]
    ];

    private static ConversationState DefaultState() =>
        new()
        {
            Wizard = WizardNames.FindDebts,
            Step = WizardSteps.Menu,
            Data = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [KeyStatus] = DebtStatusScope.OpenActive.ToString()
            }
        };

    private static DebtSearchFilter ReadFilter(ConversationState state)
    {
        var status = DebtStatusScope.OpenActive;
        if (state.Data.TryGetValue(KeyStatus, out var statusRaw)
            && Enum.TryParse(statusRaw, true, out DebtStatusScope parsedStatus))
        {
            status = parsedStatus;
        }

        CurrencyCode? currency = null;
        if (state.Data.TryGetValue(KeyCurrency, out var currencyRaw)
            && Enum.TryParse(currencyRaw, true, out CurrencyCode parsedCurrency))
        {
            currency = parsedCurrency;
        }

        DebtTrackHealth? health = null;
        if (state.Data.TryGetValue(KeyHealth, out var healthRaw)
            && Enum.TryParse(healthRaw, true, out DebtTrackHealth parsedHealth))
        {
            health = parsedHealth;
        }

        Guid? debtorId = null;
        if (state.Data.TryGetValue(KeyDebtorId, out var debtorRaw)
            && Guid.TryParse(debtorRaw, out var parsedDebtor))
        {
            debtorId = parsedDebtor;
        }

        DateOnly? dueFrom = null;
        if (state.Data.TryGetValue(KeyDueFrom, out var fromRaw)
            && DateOnly.TryParseExact(fromRaw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedFrom))
        {
            dueFrom = parsedFrom;
        }

        DateOnly? dueTo = null;
        if (state.Data.TryGetValue(KeyDueTo, out var toRaw)
            && DateOnly.TryParseExact(toRaw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedTo))
        {
            dueTo = parsedTo;
        }

        return new DebtSearchFilter(status, currency, health, debtorId, dueFrom, dueTo);
    }

    private async Task<string> DebtorLabelAsync(
        long ownerId,
        Guid? debtorId,
        string lang,
        CancellationToken ct)
    {
        if (debtorId is null)
        {
            return _localizer.Get(LocaleKeys.FindAny, lang);
        }

        var debtor = await _debts.GetDebtorAsync(ownerId, debtorId.Value, ct);
        return debtor?.DisplayName ?? _localizer.Get(LocaleKeys.FindAny, lang);
    }

    private string StatusLabel(DebtStatusScope scope, string lang) =>
        scope switch
        {
            DebtStatusScope.All => _localizer.Get(LocaleKeys.FindStatusAll, lang),
            DebtStatusScope.OpenActive => _localizer.Get(LocaleKeys.FindStatusOpen, lang),
            DebtStatusScope.Paid => _localizer.Get(LocaleKeys.FindStatusPaid, lang),
            DebtStatusScope.Cancelled => _localizer.Get(LocaleKeys.FindStatusCancelled, lang),
            _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, null)
        };

    private string HealthLabel(DebtTrackHealth health, string lang) =>
        health switch
        {
            DebtTrackHealth.OnTrack => _localizer.Get(LocaleKeys.HealthOnTrack, lang),
            DebtTrackHealth.AtRisk => _localizer.Get(LocaleKeys.HealthAtRisk, lang),
            DebtTrackHealth.OffTrack => _localizer.Get(LocaleKeys.HealthOffTrack, lang),
            _ => throw new ArgumentOutOfRangeException(nameof(health), health, null)
        };

    private static string HealthEmoji(DebtTrackHealth health) =>
        health switch
        {
            DebtTrackHealth.OnTrack => "🟢",
            DebtTrackHealth.AtRisk => "🟡",
            DebtTrackHealth.OffTrack => "🔴",
            _ => throw new ArgumentOutOfRangeException(nameof(health), health, null)
        };
}
