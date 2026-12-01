using Microsoft.Extensions.DependencyInjection;

namespace JobFinder.Features.Bot;

public static class BotServices
{
    public static IServiceCollection AddBot(this IServiceCollection services) => services
        .AddScoped<BotUpdateHandler>()
        .AddScoped<ListenCommand>();
}
