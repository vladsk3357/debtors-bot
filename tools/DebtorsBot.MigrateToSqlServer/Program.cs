using DebtorsBot.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

if (!TryGetArg(args, "--postgres", out var postgres) ||
    !TryGetArg(args, "--sqlserver", out var sqlServer))
{
    Console.Error.WriteLine(
        """
        Usage:
          dotnet run --project tools/DebtorsBot.MigrateToSqlServer -- \
            --postgres "Host=localhost;Port=5432;Database=debtorsbot;Username=debtors;Password=debtors" \
            --sqlserver "Server=localhost,1433;Database=debtorsbot;User Id=sa;Password=...;TrustServerCertificate=True"
        """);
    return 1;
}

await using var source = CreatePostgres(postgres);
await using var target = CreateSqlServer(sqlServer);

Console.WriteLine("Applying SQL Server migrations...");
await target.Database.MigrateAsync();

if (await target.Users.AnyAsync() ||
    await target.Debtors.AnyAsync() ||
    await target.Debts.AnyAsync() ||
    await target.DebtInstallments.AnyAsync() ||
    await target.Payments.AnyAsync() ||
    await target.ReminderLogs.AnyAsync() ||
    await target.ConversationStates.AnyAsync())
{
    Console.Error.WriteLine("Target SQL Server already has rows. Refusing to overwrite.");
    return 2;
}

Console.WriteLine("Reading from Postgres...");
var users = await source.Users.AsNoTracking().ToListAsync();
var debtors = await source.Debtors.AsNoTracking().ToListAsync();
var debts = await source.Debts.AsNoTracking().ToListAsync();
var installments = await source.DebtInstallments.AsNoTracking().ToListAsync();
var payments = await source.Payments.AsNoTracking().ToListAsync();
var reminderLogs = await source.ReminderLogs.AsNoTracking().ToListAsync();
var conversationStates = await LoadConversationStatesIfPresentAsync(source);

// Clear navigation graphs so EF treats rows as new inserts.
foreach (var u in users)
{
    u.Debtors = [];
    u.Debts = [];
}

foreach (var d in debtors)
{
    d.Owner = null!;
    d.Debts = [];
}

foreach (var d in debts)
{
    d.Owner = null!;
    d.Debtor = null!;
    d.Payments = [];
    d.Installments = [];
    d.ReminderLogs = [];
}

foreach (var i in installments)
{
    i.Debt = null!;
}

foreach (var p in payments)
{
    p.Debt = null!;
}

foreach (var r in reminderLogs)
{
    r.Debt = null!;
}

Console.WriteLine(
    $"Copying users={users.Count}, debtors={debtors.Count}, debts={debts.Count}, " +
    $"installments={installments.Count}, payments={payments.Count}, " +
    $"reminder_logs={reminderLogs.Count}, conversation_states={conversationStates.Count}");

await using var tx = await target.Database.BeginTransactionAsync();

target.Users.AddRange(users);
await target.SaveChangesAsync();

target.Debtors.AddRange(debtors);
await target.SaveChangesAsync();

target.Debts.AddRange(debts);
await target.SaveChangesAsync();

target.DebtInstallments.AddRange(installments);
target.Payments.AddRange(payments);
target.ReminderLogs.AddRange(reminderLogs);
target.ConversationStates.AddRange(conversationStates);
await target.SaveChangesAsync();

await tx.CommitAsync();

Console.WriteLine("Migration completed. Hangfire tables were not copied; the bot re-registers jobs on startup.");
return 0;

static async Task<List<ConversationStateRecord>> LoadConversationStatesIfPresentAsync(AppDbContext source)
{
    var conn = source.Database.GetDbConnection();
    await conn.OpenAsync();
    await using var cmd = conn.CreateCommand();
    cmd.CommandText =
        """
        SELECT EXISTS (
          SELECT 1
          FROM information_schema.tables
          WHERE table_schema = 'public' AND table_name = 'conversation_states'
        )
        """;
    var exists = (bool)(await cmd.ExecuteScalarAsync() ?? false);
    if (!exists)
    {
        Console.WriteLine("Source has no conversation_states table (pre-Redis-removal DB); skipping wizard rows.");
        return [];
    }

    return await source.ConversationStates.AsNoTracking().ToListAsync();
}

static AppDbContext CreatePostgres(string connectionString)
{
    var options = new DbContextOptionsBuilder<AppDbContext>()
        .UseNpgsql(connectionString)
        .Options;
    return new AppDbContext(options);
}

static AppDbContext CreateSqlServer(string connectionString)
{
    var options = new DbContextOptionsBuilder<AppDbContext>()
        .UseSqlServer(connectionString)
        .Options;
    return new AppDbContext(options);
}

static bool TryGetArg(string[] args, string name, out string value)
{
    for (var i = 0; i < args.Length - 1; i++)
    {
        if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
        {
            value = args[i + 1];
            return !string.IsNullOrWhiteSpace(value);
        }
    }

    value = string.Empty;
    return false;
}
