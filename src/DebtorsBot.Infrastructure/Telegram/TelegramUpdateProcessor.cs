using DebtorsBot.Application.Bot;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace DebtorsBot.Infrastructure.Telegram;

public sealed class TelegramOptions
{
    public const string SectionName = "Telegram";

    public string BotToken { get; set; } = string.Empty;
    public string Mode { get; set; } = "LongPolling";
    public string? WebhookUrl { get; set; }
    public string WebhookSecret { get; set; } = string.Empty;
}

public sealed class TelegramUpdateProcessor
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ITelegramBotClient _bot;
    private readonly ILogger<TelegramUpdateProcessor> _logger;

    public TelegramUpdateProcessor(
        IServiceScopeFactory scopeFactory,
        ITelegramBotClient bot,
        ILogger<TelegramUpdateProcessor> logger)
    {
        _scopeFactory = scopeFactory;
        _bot = bot;
        _logger = logger;
    }

    public async Task ProcessAsync(Update update, CancellationToken ct = default)
    {
        var botUpdate = Map(update);
        if (botUpdate is null)
        {
            return;
        }

        if (!string.IsNullOrEmpty(botUpdate.CallbackQueryIdString))
        {
            await _bot.AnswerCallbackQuery(botUpdate.CallbackQueryIdString, cancellationToken: ct);
        }

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var router = scope.ServiceProvider.GetRequiredService<UpdateRouter>();
            var reply = await router.HandleAsync(botUpdate, ct);
            await SendReplyAsync(botUpdate.ChatId, reply, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process Telegram update {UpdateId}", update.Id);
            await _bot.SendMessage(botUpdate.ChatId, "Something went wrong. Try /start or /cancel.", cancellationToken: ct);
        }
    }

    private async Task SendReplyAsync(long chatId, BotReply reply, CancellationToken ct)
    {
        if (reply.Document is { } document)
        {
            await using var stream = new MemoryStream(document.Content, writable: false);
            var input = InputFile.FromStream(stream, document.FileName);
            await _bot.SendDocument(
                chatId,
                input,
                caption: document.Caption,
                cancellationToken: ct);
        }

        if (string.IsNullOrEmpty(reply.Text)
            && reply.InlineKeyboard is null
            && reply.ReplyKeyboard is null
            && !reply.RemoveReplyKeyboard)
        {
            return;
        }

        ReplyMarkup? markup = null;
        if (reply.InlineKeyboard is { Count: > 0 })
        {
            markup = new InlineKeyboardMarkup(
                reply.InlineKeyboard.Select(row =>
                    row.Select(b => InlineKeyboardButton.WithCallbackData(b.Text, b.CallbackData))));
        }
        else if (reply.ReplyKeyboard is { Count: > 0 })
        {
            markup = new ReplyKeyboardMarkup(
                reply.ReplyKeyboard.Select(row => row.Select(t => new KeyboardButton(t))))
            {
                ResizeKeyboard = true
            };
        }
        else if (reply.RemoveReplyKeyboard)
        {
            markup = new ReplyKeyboardRemove();
        }

        var text = string.IsNullOrEmpty(reply.Text) ? "\u200B" : reply.Text;
        await _bot.SendMessage(chatId, text, replyMarkup: markup, cancellationToken: ct);
    }

    private static BotUpdate? Map(Update update)
    {
        if (update.Message is { From: not null } message)
        {
            return new BotUpdate
            {
                TelegramUserId = message.From.Id,
                ChatId = message.Chat.Id,
                LanguageCode = message.From.LanguageCode,
                Text = message.Text
            };
        }

        if (update.CallbackQuery is { From: not null, Message: not null } callback)
        {
            return new BotUpdate
            {
                TelegramUserId = callback.From.Id,
                ChatId = callback.Message.Chat.Id,
                LanguageCode = callback.From.LanguageCode,
                CallbackData = callback.Data,
                CallbackQueryIdString = callback.Id
            };
        }

        return null;
    }
}

public sealed class TelegramLongPollingService : BackgroundService
{
    private readonly ITelegramBotClient _bot;
    private readonly TelegramUpdateProcessor _processor;
    private readonly IOptions<TelegramOptions> _options;
    private readonly ILogger<TelegramLongPollingService> _logger;

    public TelegramLongPollingService(
        ITelegramBotClient bot,
        TelegramUpdateProcessor processor,
        IOptions<TelegramOptions> options,
        ILogger<TelegramLongPollingService> logger)
    {
        _bot = bot;
        _processor = processor;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!string.Equals(_options.Value.Mode, "LongPolling", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogInformation("Telegram mode is {Mode}; long polling disabled", _options.Value.Mode);
            return;
        }

        if (string.IsNullOrWhiteSpace(_options.Value.BotToken) ||
            _options.Value.BotToken.Contains("YOUR_BOT_TOKEN", StringComparison.Ordinal))
        {
            _logger.LogWarning("Telegram bot token is not configured; long polling will not start");
            return;
        }

        _logger.LogInformation("Starting Telegram long polling");

        var receiverOptions = new ReceiverOptions
        {
            AllowedUpdates = [UpdateType.Message, UpdateType.CallbackQuery]
        };

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await _bot.DeleteWebhook(dropPendingUpdates: false, cancellationToken: stoppingToken);
                await _bot.ReceiveAsync(
                    async (_, update, ct) => await _processor.ProcessAsync(update, ct),
                    (_, ex, _) =>
                    {
                        _logger.LogError(ex, "Telegram polling error");
                        return Task.CompletedTask;
                    },
                    receiverOptions,
                    stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Telegram long polling stopped unexpectedly; retrying in 5s");
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }
    }
}
