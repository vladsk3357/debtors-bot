using DebtorsBot.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

// Copies ledger (+ optional conversation_states) from a local SQL Server to a remote one.
// Hangfire tables are not copied.

if (!TryGetArg(args, "--source", out var sourceCs) ||
    !TryGetArg(args, "--target", out var targetCs))
{
    Console.Error.WriteLine(
        """
        Usage:
          dotnet run --project tools/DebtorsBot.PublishSqlServer -- \
            --source "Server=localhost,1433;Database=debtorsbot;User Id=sa;Password=...;TrustServerCertificate=True" \
            --target "Server=...;Database=...;User Id=...;Password=...;TrustServerCertificate=True"
        """);
    return 1;
}

await using var source = Create(sourceCs);
await using var target = Create(targetCs);

Console.WriteLine("Applying EF migrations on target...");
await target.Database.MigrateAsync();

if (await target.Users.AnyAsync() ||
    await target.Debtors.AnyAsync() ||
    await target.Debts.AnyAsync() ||
    await target.DebtInstallments.AnyAsync() ||
    await target.Payments.AnyAsync() ||
    await target.ReminderLogs.AnyAsync() ||
    await target.ConversationStates.AnyAsync())
{
    Console.Error.WriteLine("Target already has ledger rows. Refusing to overwrite.");
    return 2;
}

Console.WriteLine("Reading from source...");
var users = await source.Users.AsNoTracking().ToListAsync();
var debtors = await source.Debtors.AsNoTracking().ToListAsync();
var debts = await source.Debts.AsNoTracking().ToListAsync();
var installments = await source.DebtInstallments.AsNoTracking().ToListAsync();
var payments = await source.Payments.AsNoTracking().ToListAsync();
var reminderLogs = await source.ReminderLogs.AsNoTracking().ToListAsync();
var conversationStates = await source.ConversationStates.AsNoTracking().ToListAsync();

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

Console.WriteLine("Publish completed. Hangfire was not copied.");
return 0;

static AppDbContext Create(string connectionString)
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
