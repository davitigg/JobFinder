using System.Text;
using Microsoft.Extensions.AI;

namespace JobFinder.Features.Scoring.Models;

// Saves every request and its reply, or the error, as one text file per request in Scoring:LogFolder, so
// you can read what the model was asked and what it answered. Works the same for every provider.
public sealed class ScoringLogChatClient(IChatClient inner, string folder, TimeProvider time) : DelegatingChatClient(inner)
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var list = messages.ToList();
        var started = time.GetTimestamp();
        var log = new StringBuilder();
        foreach (var message in list)
            log.Append($"=== {message.Role}\n{message.Text}\n\n");

        try
        {
            var response = await base.GetResponseAsync(list, options, cancellationToken);
            log.Append($"=== reply ({time.GetElapsedTime(started).TotalSeconds:0.0} s, {response.FinishReason})\n{response.Text}\n");
            return response;
        }
        catch (Exception ex)
        {
            log.Append($"=== failed ({time.GetElapsedTime(started).TotalSeconds:0.0} s)\n{ex.Message}\n");
            throw;
        }
        finally
        {
            Directory.CreateDirectory(folder);
            var name = $"{time.GetLocalNow():yyyy-MM-dd_HH-mm-ss-fff}.txt";
            await File.WriteAllTextAsync(Path.Combine(folder, name), log.ToString(), Utf8, CancellationToken.None);
        }
    }
}
