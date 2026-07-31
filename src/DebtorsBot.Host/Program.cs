using DebtorsBot.Application;
using DebtorsBot.Host;
using DebtorsBot.Infrastructure;
using DebtorsBot.Infrastructure.Telegram;
using Hangfire;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Serilog;
using Serilog.Sinks.MSSqlServer;
using Telegram.Bot.Types;

var builder = WebApplication.CreateBuilder(args);

var sqlServer = builder.Configuration.GetConnectionString("SqlServer")
                ?? throw new InvalidOperationException("ConnectionStrings:SqlServer is required");

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.MSSqlServer(
        connectionString: sqlServer,
        sinkOptions: new MSSqlServerSinkOptions
        {
            TableName = "AppLogs",
            SchemaName = "dbo",
            AutoCreateSqlTable = true
        })
    .CreateLogger();

builder.Host.UseSerilog();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddHealthChecks()
    .AddSqlServer(sqlServer, name: "sqlserver");

var app = builder.Build();

await app.Services.MigrateDatabaseAsync();
app.ConfigureRecurringJobs();

app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = _ => true
});

app.MapGet("/", () => Results.Ok(new { name = "DebtorsBot", status = "ok" }));

app.MapPost("/telegram/webhook", async (
    HttpRequest request,
    TelegramUpdateProcessor processor,
    IOptions<TelegramOptions> options,
    CancellationToken ct) =>
{
    if (!string.Equals(options.Value.Mode, "Webhook", StringComparison.OrdinalIgnoreCase))
    {
        return Results.NotFound();
    }

    var secret = options.Value.WebhookSecret;
    if (!string.IsNullOrWhiteSpace(secret))
    {
        if (!request.Headers.TryGetValue("X-Telegram-Bot-Api-Secret-Token", out var provided) ||
            !string.Equals(provided.ToString(), secret, StringComparison.Ordinal))
        {
            return Results.Unauthorized();
        }
    }

    var update = await request.ReadFromJsonAsync<Update>(cancellationToken: ct);
    if (update is null)
    {
        return Results.BadRequest();
    }

    await processor.ProcessAsync(update, ct);
    return Results.Ok();
});

var hangfireDashboard = app.Configuration
    .GetSection(HangfireDashboardOptions.SectionName)
    .Get<HangfireDashboardOptions>() ?? new HangfireDashboardOptions();

app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = [new HangfireDashboardAuthFilter(app.Environment, hangfireDashboard)]
});

try
{
    Log.Information("Starting DebtorsBot");
    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "DebtorsBot terminated unexpectedly");
}
finally
{
    await Log.CloseAndFlushAsync();
}
