using DebtorsBot.Application.Abstractions;
using DebtorsBot.Application.Localization;
using DebtorsBot.Domain.Enums;

namespace DebtorsBot.Application.Bot;

internal static class FindFilterKeyboard
{
    public static IReadOnlyList<IReadOnlyList<BotButton>> Build(DebtSearchFilter filter, IBotLocalizer localizer, string lang)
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
                    Text = statusMark(DebtStatusScope.OpenActive) + localizer.Get(LocaleKeys.FindStatusOpen, lang),
                    CallbackData = CallbackData.FindStatusPrefix + DebtStatusScope.OpenActive
                },
                new BotButton
                {
                    Text = statusMark(DebtStatusScope.All) + localizer.Get(LocaleKeys.FindStatusAll, lang),
                    CallbackData = CallbackData.FindStatusPrefix + DebtStatusScope.All
                }
            ],
            [
                new BotButton
                {
                    Text = statusMark(DebtStatusScope.Paid) + localizer.Get(LocaleKeys.FindStatusPaid, lang),
                    CallbackData = CallbackData.FindStatusPrefix + DebtStatusScope.Paid
                },
                new BotButton
                {
                    Text = statusMark(DebtStatusScope.Cancelled) + localizer.Get(LocaleKeys.FindStatusCancelled, lang),
                    CallbackData = CallbackData.FindStatusPrefix + DebtStatusScope.Cancelled
                }
            ],
            [
                new BotButton
                {
                    Text = currencyMark(null) + localizer.Get(LocaleKeys.FindCurrencyAny, lang),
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
                    Text = healthMark(null) + localizer.Get(LocaleKeys.FindHealthAny, lang),
                    CallbackData = CallbackData.FindHealthPrefix + "any"
                },
                new BotButton
                {
                    Text = healthMark(DebtTrackHealth.OffTrack) + localizer.Get(LocaleKeys.HealthOffTrack, lang),
                    CallbackData = CallbackData.FindHealthPrefix + DebtTrackHealth.OffTrack
                }
            ],
            [
                new BotButton
                {
                    Text = healthMark(DebtTrackHealth.AtRisk) + localizer.Get(LocaleKeys.HealthAtRisk, lang),
                    CallbackData = CallbackData.FindHealthPrefix + DebtTrackHealth.AtRisk
                },
                new BotButton
                {
                    Text = healthMark(DebtTrackHealth.OnTrack) + localizer.Get(LocaleKeys.HealthOnTrack, lang),
                    CallbackData = CallbackData.FindHealthPrefix + DebtTrackHealth.OnTrack
                }
            ],
            [
                new BotButton
                {
                    Text = localizer.Get(LocaleKeys.FindPickDebtor, lang),
                    CallbackData = CallbackData.FindPickDebtor
                },
                new BotButton
                {
                    Text = localizer.Get(LocaleKeys.FindAnyDebtor, lang),
                    CallbackData = CallbackData.FindAnyDebtor
                }
            ],
            [
                new BotButton
                {
                    Text = localizer.Get(LocaleKeys.FindDueFrom, lang),
                    CallbackData = CallbackData.FindDueFrom
                },
                new BotButton
                {
                    Text = localizer.Get(LocaleKeys.FindDueTo, lang),
                    CallbackData = CallbackData.FindDueTo
                },
                new BotButton
                {
                    Text = localizer.Get(LocaleKeys.FindClearDue, lang),
                    CallbackData = CallbackData.FindClearDue
                }
            ],
            [
                new BotButton
                {
                    Text = localizer.Get(LocaleKeys.FindShowResults, lang),
                    CallbackData = CallbackData.FindResults
                },
                new BotButton
                {
                    Text = localizer.Get(LocaleKeys.FindExportCsv, lang),
                    CallbackData = CallbackData.FindExport
                }
            ],
            [
                new BotButton
                {
                    Text = localizer.Get(LocaleKeys.FindClearFilters, lang),
                    CallbackData = CallbackData.FindClear
                }
            ]
        ];
    }
}
