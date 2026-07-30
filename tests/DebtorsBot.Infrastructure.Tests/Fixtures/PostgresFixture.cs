using DebtorsBot.Infrastructure.Persistence;
using DebtorsBot.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace DebtorsBot.Infrastructure.Tests.Fixtures;

public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("debtorsbot_tests")
        .WithUsername("debtors")
        .WithPassword("debtors")
        .Build();

    public string ConnectionString => _container.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await _container.DisposeAsync().AsTask();

    public AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;
        return new AppDbContext(options);
    }

    /// <summary>
    /// Runs work in a fresh DI-like scope (one DbContext), matching Host/Telegram update lifetimes.
    /// </summary>
    public async Task<T> ExecuteAsync<T>(Func<UserService, DebtService, Task<T>> action)
    {
        await using var db = CreateDbContext();
        return await action(new UserService(db), new DebtService(db));
    }

    public Task ExecuteAsync(Func<UserService, DebtService, Task> action) =>
        ExecuteAsync(async (users, debts) =>
        {
            await action(users, debts);
            return true;
        });

    public async Task ResetAsync()
    {
        await using var db = CreateDbContext();
        await db.Database.ExecuteSqlRawAsync(
            """
            TRUNCATE TABLE conversation_states, reminder_logs, payments, debt_installments, debts, debtors, users CASCADE
            """);
    }
}

[CollectionDefinition(nameof(PostgresCollection))]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>;
