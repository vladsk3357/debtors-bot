using DebtorsBot.Application.Abstractions;
using DebtorsBot.Application.Localization;
using DebtorsBot.Infrastructure.Jobs;
using DebtorsBot.Infrastructure.Localization;
using DebtorsBot.Infrastructure.Persistence;
using DebtorsBot.Infrastructure.Redis;
using DebtorsBot.Infrastructure.Services;
using DebtorsBot.Infrastructure.Telegram;
using Hangfire;
using Hangfire.Redis.StackExchange;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using Telegram.Bot;

namespace DebtorsBot.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<TelegramOptions>(configuration.GetSection(TelegramOptions.SectionName));

        var postgres = configuration.GetConnectionString("Postgres")
                       ?? throw new InvalidOperationException("ConnectionStrings:Postgres is required");
        var redis = configuration.GetConnectionString("Redis")
                    ?? throw new InvalidOperationException("ConnectionStrings:Redis is required");

        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(postgres));

        services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redis));
        services.AddSingleton<IConversationStateStore, RedisConversationStateStore>();
        services.AddSingleton<IBotLocalizer, JsonBotLocalizer>();

        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IDebtService, DebtService>();
        services.AddSingleton<TelegramUpdateProcessor>();
        services.AddTransient<DebtReminderJob>();

        var telegram = configuration.GetSection(TelegramOptions.SectionName).Get<TelegramOptions>() ?? new TelegramOptions();
        services.AddSingleton<ITelegramBotClient>(sp =>
            TelegramBotClientFactory.Create(sp.GetRequiredService<IOptions<TelegramOptions>>()));

        services.AddHangfire(config => config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UseRedisStorage(redis));

        services.AddHangfireServer();

        var mode = telegram.Mode;
        if (string.Equals(mode, "LongPolling", StringComparison.OrdinalIgnoreCase))
        {
            services.AddHostedService<TelegramLongPollingService>();
        }
        else if (string.Equals(mode, "Webhook", StringComparison.OrdinalIgnoreCase))
        {
            services.AddHostedService<TelegramWebhookSetupService>();
        }

        return services;
    }

    public static async Task MigrateDatabaseAsync(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();
    }

    public static void ConfigureRecurringJobs(this WebApplication app)
    {
        var recurringJobs = app.Services.GetRequiredService<IRecurringJobManager>();
        recurringJobs.AddOrUpdate<DebtReminderJob>(
            "debt-reminders-daily",
            job => job.RunAsync(),
            Cron.Daily(9, 0));
    }
}
