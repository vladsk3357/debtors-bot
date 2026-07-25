using DebtorsBot.Application.Bot;
using Microsoft.Extensions.DependencyInjection;

namespace DebtorsBot.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<UpdateRouter>();
        services.AddScoped<EditDebtWizard>();
        return services;
    }
}
