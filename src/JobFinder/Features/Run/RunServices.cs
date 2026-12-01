using Microsoft.Extensions.DependencyInjection;

namespace JobFinder.Features.Run;

public static class RunServices
{
    public static IServiceCollection AddRun(this IServiceCollection services) => services.AddScoped<RunCommand>();
}
