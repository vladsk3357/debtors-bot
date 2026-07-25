namespace DebtorsBot.Application.Abstractions;

public interface IConversationStateStore
{
    Task<ConversationState?> GetAsync(long telegramUserId, CancellationToken ct = default);
    Task SetAsync(long telegramUserId, ConversationState state, TimeSpan? ttl = null, CancellationToken ct = default);
    Task ClearAsync(long telegramUserId, CancellationToken ct = default);
}

public sealed class ConversationState
{
    public string Wizard { get; set; } = string.Empty;
    public string Step { get; set; } = string.Empty;
    public Dictionary<string, string> Data { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
