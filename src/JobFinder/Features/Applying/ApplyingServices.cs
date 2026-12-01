using JobFinder.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace JobFinder.Features.Applying;

public static class ApplyingServices
{
    public static IServiceCollection AddApplying(this IServiceCollection services)
    {
        services.AddValidatedOptions<ApplyingOptions>(ApplyingOptions.Section);
        return services.AddScoped<ApplicationService>();
    }
}
