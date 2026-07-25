namespace DebtorsBot.Application.Bot;

public sealed class BotReply
{
    public string Text { get; init; } = string.Empty;
    public IReadOnlyList<IReadOnlyList<BotButton>>? InlineKeyboard { get; init; }
    public IReadOnlyList<IReadOnlyList<string>>? ReplyKeyboard { get; init; }
    public bool RemoveReplyKeyboard { get; init; }
}

public sealed class BotButton
{
    public required string Text { get; init; }
    public required string CallbackData { get; init; }
}
