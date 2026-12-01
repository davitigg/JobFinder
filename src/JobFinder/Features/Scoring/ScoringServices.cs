using System.ClientModel;
using JobFinder.Features.Scoring.Models;
using JobFinder.Infrastructure;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenAI;

namespace JobFinder.Features.Scoring;

public static class ScoringServices
{
    public static IServiceCollection AddScoring(this IServiceCollection services)
    {
        services.AddValidatedOptions<ScoringOptions>(ScoringOptions.Section);
        services.AddValidatedOptions<ClaudeCodeOptions>(ClaudeCodeOptions.Section);
        services.AddValidatedOptions<OpenAiCompatibleOptions>(OpenAiCompatibleOptions.Section)
            .Validate<IOptions<ScoringOptions>>(
                (openAi, scoring) => scoring.Value.Provider != ScoringProvider.OpenAiCompatible || !string.IsNullOrWhiteSpace(openAi.Model),
                "Set Scoring:OpenAiCompatible:Model to the model to score with.");

        services
            .AddChatClient(provider => provider.GetRequiredService<IOptions<ScoringOptions>>().Value.Provider switch
            {
                ScoringProvider.ClaudeCode => ActivatorUtilities.CreateInstance<ClaudeCodeChatClient>(provider),
                ScoringProvider.OpenAiCompatible => OpenAiCompatible(provider.GetRequiredService<IOptions<OpenAiCompatibleOptions>>().Value),
                var other => throw new InvalidOperationException($"Unknown Scoring:Provider \"{other}\"."),
            })
            .Use((inner, provider) => provider.GetRequiredService<IOptions<ScoringOptions>>().Value.LogFolder is { Length: > 0 } folder
                ? new ScoringLogChatClient(inner, folder, provider.GetRequiredService<TimeProvider>())
                : inner);

        return services
            .AddScoped<JobScorer>()
            .AddScoped<ScoreCommand>();
    }

    private static IChatClient OpenAiCompatible(OpenAiCompatibleOptions options)
    {
        // The SDK refuses an empty key; local servers such as Ollama ignore whatever is sent.
        var key = new ApiKeyCredential(string.IsNullOrWhiteSpace(options.ApiKey) ? "none" : options.ApiKey);
        var client = new OpenAIClient(key, new OpenAIClientOptions { Endpoint = options.Endpoint, NetworkTimeout = options.Timeout })
            .GetChatClient(options.Model)
            .AsIChatClient();

        return new RejectionsAsExceptions(client, options.StructuredOutput);
    }

    // 400, 413 and 422 answer this request's content, such as a filtered ad or a batch too large; other
    // statuses (401, 429, 5xx) would fail for any request. Without structured output the schema is left to
    // the instructions, for servers that reject response_format json_schema.
    private sealed class RejectionsAsExceptions(IChatClient inner, bool structuredOutput) : DelegatingChatClient(inner)
    {
        public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            if (!structuredOutput && options is not null)
            {
                options = options.Clone();
                options.ResponseFormat = null;
            }

            try
            {
                return await base.GetResponseAsync(messages, options, cancellationToken);
            }
            catch (ClientResultException ex) when (ex.Status is 400 or 413 or 422)
            {
                throw new ScoringRejectedException($"the provider rejected the request ({ex.Status}): {ex.Message}", ex);
            }
        }
    }
}
