using JobFinder.Infrastructure.Email;
using JobFinder.Infrastructure.Http;
using JobFinder.Infrastructure.Persistence;
using JobFinder.Infrastructure.Telegram;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;

namespace JobFinder.Infrastructure;

public static class InfrastructureServices
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddPersistence(configuration);

        services.AddValidatedOptions<HttpOptions>(HttpOptions.Section);
        services.ConfigureHttpClientDefaults(http => http.ConfigureHttpClient((provider, client) =>
            client.DefaultRequestHeaders.UserAgent.ParseAdd(provider.GetRequiredService<IOptions<HttpOptions>>().Value.UserAgent)));

        services.AddValidatedOptions<EmailOptions>(EmailOptions.Section);
        services.AddTransient<MailInbox>();
        services.AddTransient<SmtpEmailSender>();
        services.AddTransient<IEmailSender>(provider => provider.GetRequiredService<SmtpEmailSender>());

        services.AddValidatedOptions<TelegramOptions>(TelegramOptions.Section);
        var telegramResilience = services.AddHttpClient<TelegramApi>((provider, client) =>
                client.BaseAddress = provider.GetRequiredService<IOptions<TelegramOptions>>().Value.ApiBaseUrl)
            .AddStandardResilienceHandler();

        // Long polling keeps a request open for PollTimeout; the default 10-second attempt timeout would cut it off.
        services.AddOptions<HttpStandardResilienceOptions>(telegramResilience.PipelineName)
            .Configure<IOptions<TelegramOptions>>((resilience, telegram) =>
            {
                resilience.AttemptTimeout.Timeout = telegram.Value.PollTimeout + TimeSpan.FromSeconds(15);
                resilience.TotalRequestTimeout.Timeout = 3 * resilience.AttemptTimeout.Timeout;
                resilience.CircuitBreaker.SamplingDuration = 2 * resilience.AttemptTimeout.Timeout;
            });

        return services;
    }

    public static OptionsBuilder<TOptions> AddValidatedOptions<TOptions>(this IServiceCollection services, string section)
        where TOptions : class =>
        services.AddOptions<TOptions>().BindConfiguration(section).ValidateDataAnnotations();
}
