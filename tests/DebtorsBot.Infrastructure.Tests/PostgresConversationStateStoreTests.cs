using DebtorsBot.Application.Abstractions;
using DebtorsBot.Infrastructure.Persistence;
using DebtorsBot.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace DebtorsBot.Infrastructure.Tests;

[Collection(nameof(PostgresCollection))]
public sealed class PostgresConversationStateStoreTests
{
    private readonly PostgresFixture _fx;

    public PostgresConversationStateStoreTests(PostgresFixture fx) => _fx = fx;

    [Fact]
    public async Task Set_get_and_clear_roundtrip_per_user()
    {
        await _fx.ResetAsync();
        await using var db = _fx.CreateDbContext();
        var store = new PostgresConversationStateStore(db);

        const long userA = 42;
        const long userB = 43;
        var state = new ConversationState
        {
            Wizard = "AddDebt",
            Step = "Amount",
            Data = { ["principal"] = "100.50", ["currency"] = "UAH" }
        };

        await store.SetAsync(userA, state);
        await store.SetAsync(userB, new ConversationState { Wizard = "FindDebts", Step = "Filters" });

        var loadedA = await store.GetAsync(userA);
        Assert.NotNull(loadedA);
        Assert.Equal("AddDebt", loadedA.Wizard);
        Assert.Equal("Amount", loadedA.Step);
        Assert.Equal("100.50", loadedA.Data["principal"]);
        Assert.Equal("UAH", loadedA.Data["currency"]);

        var loadedB = await store.GetAsync(userB);
        Assert.NotNull(loadedB);
        Assert.Equal("FindDebts", loadedB.Wizard);

        await store.ClearAsync(userA);
        Assert.Null(await store.GetAsync(userA));
        Assert.NotNull(await store.GetAsync(userB));
    }

    [Fact]
    public async Task Get_returns_null_and_deletes_expired_row()
    {
        await _fx.ResetAsync();
        await using var db = _fx.CreateDbContext();
        var store = new PostgresConversationStateStore(db);

        const long userId = 99;
        await store.SetAsync(
            userId,
            new ConversationState { Wizard = "AddDebt", Step = "Amount" },
            ttl: TimeSpan.FromMinutes(-1));

        Assert.Null(await store.GetAsync(userId));
        Assert.False(await db.ConversationStates.AnyAsync(x => x.TelegramUserId == userId));
    }
}
