using Microsoft.Extensions.DependencyInjection;

namespace JobFinder.Features.Admin;

public static class AdminServices
{
    public static IServiceCollection AddAdmin(this IServiceCollection services) => services
        .AddScoped<ThresholdCommand>()
        .AddScoped<StatsCommand>()
        .AddScoped<DoctorCommand>()
        .AddScoped<TelegramSetupCommands>();
}
