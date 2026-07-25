using System.Text.Json;
using DebtorsBot.Application.Abstractions;
using StackExchange.Redis;

namespace DebtorsBot.Infrastructure.Redis;

public sealed class RedisConversationStateStore : IConversationStateStore
{
    private static readonly TimeSpan DefaultTtl = TimeSpan.FromMinutes(45);
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly IConnectionMultiplexer _redis;

    public RedisConversationStateStore(IConnectionMultiplexer redis)
    {
        _redis = redis;
    }

    public async Task<ConversationState?> GetAsync(long telegramUserId, CancellationToken ct = default)
    {
        var value = await _redis.GetDatabase().StringGetAsync(Key(telegramUserId));
        if (value.IsNullOrEmpty)
        {
            return null;
        }

        return JsonSerializer.Deserialize<ConversationState>((string)value!, JsonOptions);
    }

    public async Task SetAsync(
        long telegramUserId,
        ConversationState state,
        TimeSpan? ttl = null,
        CancellationToken ct = default)
    {
        var json = JsonSerializer.Serialize(state, JsonOptions);
        await _redis.GetDatabase().StringSetAsync(Key(telegramUserId), json, ttl ?? DefaultTtl);
    }

    public async Task ClearAsync(long telegramUserId, CancellationToken ct = default) =>
        await _redis.GetDatabase().KeyDeleteAsync(Key(telegramUserId));

    private static string Key(long telegramUserId) => $"debtors:wizard:{telegramUserId}";
}
