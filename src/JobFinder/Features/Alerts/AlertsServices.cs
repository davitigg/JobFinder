using JobFinder.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace JobFinder.Features.Alerts;

public static class AlertsServices
{
    public static IServiceCollection AddAlerts(this IServiceCollection services)
    {
        services.AddValidatedOptions<AlertOptions>(AlertOptions.Section);
        return services
            .AddScoped<JobNotifier>()
            .AddScoped<ProblemReporter>()
            .AddScoped<NotifyCommand>();
    }
}
