using DebtorsBot.Application.Bot;
using Microsoft.Extensions.DependencyInjection;

namespace DebtorsBot.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<BotUi>();
        services.AddScoped<DebtViews>();
        services.AddScoped<SettingsUi>();
        services.AddScoped<UpdateRouter>();
        services.AddScoped<AddDebtWizard>();
        services.AddScoped<PaymentWizard>();
        services.AddScoped<EditDebtWizard>();
        services.AddScoped<PaymentCorrectionWizard>();
        services.AddScoped<SettingsInterestWizard>();
        services.AddScoped<FindDebtsWizard>();
        services.AddScoped<InstallmentPlanWizard>();
        services.AddScoped<DebtorHistoryFormatter>();
        return services;
    }
}
