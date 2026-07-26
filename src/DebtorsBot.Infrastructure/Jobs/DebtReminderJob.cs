using DebtorsBot.Application.Abstractions;
using DebtorsBot.Application.Bot;
using DebtorsBot.Application.Localization;
using DebtorsBot.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Types.ReplyMarkups;

namespace DebtorsBot.Infrastructure.Jobs;

public sealed class DebtReminderJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DebtReminderJob> _logger;

    public DebtReminderJob(IServiceScopeFactory scopeFactory, ILogger<DebtReminderJob> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task RunAsync()
    {
        using var scope = _scopeFactory.CreateScope();
        var debts = scope.ServiceProvider.GetRequiredService<IDebtService>();
        var bot = scope.ServiceProvider.GetRequiredService<ITelegramBotClient>();
        var localizer = scope.ServiceProvider.GetRequiredService<IBotLocalizer>();

        var utcNow = DateTimeOffset.UtcNow;
        var candidates = await debts.GetReminderCandidatesAsync(utcNow);
        foreach (var candidate in candidates)
        {
            var logged = await debts.TryLogReminderAsync(candidate.DebtId, candidate.Kind, candidate.LocalToday);
            if (!logged)
            {
                continue;
            }

            var lang = candidate.OwnerLanguage ?? "uk";
            var key = candidate.Kind switch
            {
                ReminderKind.DueInThreeDays => LocaleKeys.ReminderDueSoon,
                ReminderKind.DueToday => LocaleKeys.ReminderDueToday,
                ReminderKind.Overdue => LocaleKeys.ReminderOverdue,
                _ => throw new ArgumentOutOfRangeException(nameof(candidate.Kind), candidate.Kind, null)
            };

            var text = localizer.Get(
                key,
                lang,
                candidate.DebtorDisplayName,
                candidate.Remaining,
                candidate.Currency,
                candidate.DueOn.ToString("yyyy-MM-dd"));

            var markup = new InlineKeyboardMarkup(
            [
                [
                    InlineKeyboardButton.WithCallbackData(
                        localizer.Get(LocaleKeys.MenuRecordPayment, lang),
                        $"{CallbackData.PayPrefix}{candidate.DebtId}")
                ]
            ]);

            try
            {
                await bot.SendMessage(candidate.OwnerTelegramUserId, text, replyMarkup: markup);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to send reminder for debt {DebtId}", candidate.DebtId);
            }
        }
    }
}
