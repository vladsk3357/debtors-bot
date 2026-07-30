using System.Text.Json;
using DebtorsBot.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace DebtorsBot.Infrastructure.Persistence;

public sealed class PostgresConversationStateStore : IConversationStateStore
{
    private static readonly TimeSpan DefaultTtl = TimeSpan.FromMinutes(45);
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly AppDbContext _db;

    public PostgresConversationStateStore(AppDbContext db)
    {
        _db = db;
    }

    public async Task<ConversationState?> GetAsync(long telegramUserId, CancellationToken ct = default)
    {
        var row = await _db.ConversationStates
            .FirstOrDefaultAsync(x => x.TelegramUserId == telegramUserId, ct);

        if (row is null)
        {
            return null;
        }

        if (row.ExpiresAt <= DateTimeOffset.UtcNow)
        {
            _db.ConversationStates.Remove(row);
            await _db.SaveChangesAsync(ct);
            return null;
        }

        return JsonSerializer.Deserialize<ConversationState>(row.Payload, JsonOptions);
    }

    public async Task SetAsync(
        long telegramUserId,
        ConversationState state,
        TimeSpan? ttl = null,
        CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var payload = JsonSerializer.Serialize(state, JsonOptions);
        var expiresAt = now + (ttl ?? DefaultTtl);

        var row = await _db.ConversationStates
            .FirstOrDefaultAsync(x => x.TelegramUserId == telegramUserId, ct);

        if (row is null)
        {
            _db.ConversationStates.Add(new ConversationStateRecord
            {
                TelegramUserId = telegramUserId,
                Payload = payload,
                ExpiresAt = expiresAt,
                UpdatedAt = now
            });
        }
        else
        {
            row.Payload = payload;
            row.ExpiresAt = expiresAt;
            row.UpdatedAt = now;
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task ClearAsync(long telegramUserId, CancellationToken ct = default)
    {
        var row = await _db.ConversationStates
            .FirstOrDefaultAsync(x => x.TelegramUserId == telegramUserId, ct);
        if (row is null)
        {
            return;
        }

        _db.ConversationStates.Remove(row);
        await _db.SaveChangesAsync(ct);
    }
}
