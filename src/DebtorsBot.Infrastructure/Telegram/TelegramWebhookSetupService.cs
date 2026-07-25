using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Telegram.Bot;

namespace DebtorsBot.Infrastructure.Telegram;

public sealed class TelegramWebhookSetupService : IHostedService
{
    private readonly ITelegramBotClient _bot;
    private readonly IOptions<TelegramOptions> _options;
    private readonly ILogger<TelegramWebhookSetupService> _logger;

    public TelegramWebhookSetupService(
        ITelegramBotClient bot,
        IOptions<TelegramOptions> options,
        ILogger<TelegramWebhookSetupService> logger)
    {
        _bot = bot;
        _options = options;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var options = _options.Value;
        if (!string.Equals(options.Mode, "Webhook", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(options.BotToken) ||
            options.BotToken.Contains("YOUR_BOT_TOKEN", StringComparison.Ordinal))
        {
            _logger.LogWarning("Telegram bot token is not configured; webhook will not be set");
            return;
        }

        if (string.IsNullOrWhiteSpace(options.WebhookUrl))
        {
            _logger.LogWarning("Telegram:WebhookUrl is empty; skipping setWebhook");
            return;
        }

        var url = options.WebhookUrl.TrimEnd('/') + "/telegram/webhook";
        await _bot.SetWebhook(
            url: url,
            secretToken: string.IsNullOrWhiteSpace(options.WebhookSecret) ? null : options.WebhookSecret,
            cancellationToken: cancellationToken);

        _logger.LogInformation("Telegram webhook set to {WebhookUrl}", url);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
