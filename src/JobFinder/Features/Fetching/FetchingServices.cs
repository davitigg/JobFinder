using JobFinder.Features.Fetching.LinkedPages;
using JobFinder.Features.Fetching.Sources;
using JobFinder.Features.Fetching.Sources.HrGe;
using JobFinder.Features.Fetching.Sources.JobsGe;
using JobFinder.Features.Fetching.Sources.LinkedIn;
using JobFinder.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace JobFinder.Features.Fetching;

public static class FetchingServices
{
    public static IServiceCollection AddFetching(this IServiceCollection services)
    {
        services.AddValidatedOptions<FetchingOptions>(FetchingOptions.Section);
        services.AddValidatedOptions<HrGeOptions>(HrGeOptions.Section);
        services.AddValidatedOptions<JobsGeOptions>(JobsGeOptions.Section);
        services.AddValidatedOptions<LinkedInOptions>(LinkedInOptions.Section);
        services.AddValidatedOptions<LinkedPagesOptions>(LinkedPagesOptions.Section);

        services.AddHttpClient<HrGeSource>((provider, client) =>
                client.BaseAddress = provider.GetRequiredService<IOptions<HrGeOptions>>().Value.ApiBaseUrl)
            .AddStandardResilienceHandler();
        services.AddHttpClient<JobsGeSource>((provider, client) =>
                client.BaseAddress = provider.GetRequiredService<IOptions<JobsGeOptions>>().Value.BaseUrl)
            .AddStandardResilienceHandler();
        services.AddTransient<IJobSource>(provider => provider.GetRequiredService<HrGeSource>());
        services.AddTransient<IJobSource>(provider => provider.GetRequiredService<JobsGeSource>());
        services.AddTransient<IJobSource, LinkedInSource>();

        services.AddHttpClient<LinkedPageReader>().AddStandardResilienceHandler();
        services.AddHttpClient<RobotsRules>().AddStandardResilienceHandler();
        services.AddSingleton<LinkPicker>();

        // Scoped so the headless browser closes when the command's scope ends.
        services.AddScoped<PageRenderer>();
        services.AddScoped<LinkFollower>();
        services.AddScoped<JobCollector>();
        services.AddScoped<FetchCommand>();
        services.AddScoped<InstallBrowserCommand>();

        return services;
    }
}
