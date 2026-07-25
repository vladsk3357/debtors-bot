using DebtorsBot.Application;
using DebtorsBot.Infrastructure;
using DebtorsBot.Infrastructure.Telegram;
using Hangfire;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Serilog;
using Telegram.Bot.Types;

var builder = WebApplication.CreateBuilder(args);

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateLogger();

builder.Host.UseSerilog();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var postgres = builder.Configuration.GetConnectionString("Postgres")!;
var redis = builder.Configuration.GetConnectionString("Redis")!;

builder.Services.AddHealthChecks()
    .AddNpgSql(postgres, name: "postgres")
    .AddRedis(redis, name: "redis");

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

app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = [new HangfireDashboardAuthFilter(app.Environment)]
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

internal sealed class HangfireDashboardAuthFilter : Hangfire.Dashboard.IDashboardAuthorizationFilter
{
    private readonly IHostEnvironment _environment;

    public HangfireDashboardAuthFilter(IHostEnvironment environment)
    {
        _environment = environment;
    }

    public bool Authorize(Hangfire.Dashboard.DashboardContext context) =>
        _environment.IsDevelopment();
}
