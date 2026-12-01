using JobFinder.Features.Scoring.Models;
using Microsoft.Extensions.AI;

namespace JobFinder.Tests.Features.Scoring;

public sealed class ScoringLogChatClientTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "jobfinder-log-" + Guid.NewGuid());

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task GetResponse_SavesTheRequestAndTheReply()
    {
        var client = new ScoringLogChatClient(new Answering("""{"scores": []}"""), _folder, TimeProvider.System);

        await client.GetResponseAsync([new(ChatRole.System, "instructions"), new(ChatRole.User, "jobs")]);

        var log = await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(_folder)));
        Assert.Contains("=== system\ninstructions", log);
        Assert.Contains("=== user\njobs", log);
        Assert.Contains("{\"scores\": []}", log);
    }

    [Fact]
    public async Task GetResponse_SavesTheErrorOfAFailedRequest()
    {
        var client = new ScoringLogChatClient(new Answering(null), _folder, TimeProvider.System);

        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetResponseAsync([new(ChatRole.User, "jobs")]));

        Assert.Contains("=== failed", await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(_folder))));
    }

    private sealed class Answering(string? reply) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            reply is null
                ? throw new HttpRequestException("connection refused")
                : Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, reply)));

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
