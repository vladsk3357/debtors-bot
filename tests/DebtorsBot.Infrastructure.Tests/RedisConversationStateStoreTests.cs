using DebtorsBot.Application.Abstractions;
using DebtorsBot.Infrastructure.Tests.Fixtures;

namespace DebtorsBot.Infrastructure.Tests;

[Collection(nameof(RedisCollection))]
public sealed class RedisConversationStateStoreTests
{
    private readonly RedisFixture _fx;

    public RedisConversationStateStoreTests(RedisFixture fx) => _fx = fx;

    [Fact]
    public async Task Set_get_and_clear_roundtrip_per_user()
    {
        await _fx.ResetAsync();
        var store = _fx.CreateStore();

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
}
