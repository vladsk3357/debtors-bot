namespace DebtorsBot.Application.Bot;

public sealed class BotUpdate
{
    public long TelegramUserId { get; init; }
    public long ChatId { get; init; }
    public string? LanguageCode { get; init; }
    public string? Text { get; init; }
    public string? CallbackData { get; init; }
    public int? CallbackQueryId { get; init; }
    public string? CallbackQueryIdString { get; init; }
}
