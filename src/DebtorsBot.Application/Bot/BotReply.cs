namespace DebtorsBot.Application.Bot;

public sealed class BotReply
{
    public string Text { get; init; } = string.Empty;
    public IReadOnlyList<IReadOnlyList<BotButton>>? InlineKeyboard { get; init; }
    public IReadOnlyList<IReadOnlyList<string>>? ReplyKeyboard { get; init; }
    public bool RemoveReplyKeyboard { get; init; }
    public BotDocument? Document { get; init; }
}

public sealed class BotDocument
{
    public required string FileName { get; init; }
    public required byte[] Content { get; init; }
    public string? Caption { get; init; }
    public string MimeType { get; init; } = "text/csv";
}

public sealed class BotButton
{
    public required string Text { get; init; }
    public required string CallbackData { get; init; }
}
