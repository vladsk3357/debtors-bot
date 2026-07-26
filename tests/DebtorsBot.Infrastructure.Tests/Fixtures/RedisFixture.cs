using DebtorsBot.Infrastructure.Redis;
using StackExchange.Redis;
using Testcontainers.Redis;

namespace DebtorsBot.Infrastructure.Tests.Fixtures;

public sealed class RedisFixture : IAsyncLifetime
{
    private readonly RedisContainer _container = new RedisBuilder("redis:7-alpine").Build();

    private IConnectionMultiplexer? _multiplexer;

    public IConnectionMultiplexer Multiplexer =>
        _multiplexer ?? throw new InvalidOperationException("Redis fixture not initialized.");

    public RedisConversationStateStore CreateStore() => new(Multiplexer);

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        var connectionString = $"{_container.GetConnectionString()},allowAdmin=true";
        _multiplexer = await ConnectionMultiplexer.ConnectAsync(connectionString);
    }

    public async Task DisposeAsync()
    {
        if (_multiplexer is not null)
        {
            await _multiplexer.DisposeAsync();
        }

        await _container.DisposeAsync().AsTask();
    }

    public async Task ResetAsync()
    {
        var endpoints = Multiplexer.GetEndPoints();
        foreach (var endpoint in endpoints)
        {
            var server = Multiplexer.GetServer(endpoint);
            await server.FlushDatabaseAsync();
        }
    }
}

[CollectionDefinition(nameof(RedisCollection))]
public sealed class RedisCollection : ICollectionFixture<RedisFixture>;
