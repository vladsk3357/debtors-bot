using DebtorsBot.Infrastructure.Persistence;
using DebtorsBot.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;

namespace DebtorsBot.Infrastructure.Tests.Fixtures;

public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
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
            .UseSqlServer(ConnectionString)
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
            DELETE FROM conversation_states;
            DELETE FROM reminder_logs;
            DELETE FROM payments;
            DELETE FROM debt_installments;
            DELETE FROM debts;
            DELETE FROM debtors;
            DELETE FROM users;
            """);
    }
}

[CollectionDefinition(nameof(SqlServerCollection))]
public sealed class SqlServerCollection : ICollectionFixture<SqlServerFixture>;
