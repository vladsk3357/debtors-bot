namespace DebtorsBot.Infrastructure.Persistence;

/// <summary>
/// Ephemeral wizard FSM row (not domain ledger). See ADR 0018.
/// </summary>
public sealed class ConversationStateRecord
{
    public long TelegramUserId { get; set; }
    public string Payload { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
