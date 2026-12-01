using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace JobFinder.Features.Scoring.Models;

// Claude Code run headless as a plain model, on the subscription it is signed in with. Job ads are untrusted
// text, so it gets no tools, loads none of your CLAUDE.md, hooks, plugins or MCP servers (--safe-mode), runs in
// an empty folder, and doesn't inherit the app's secrets.
public sealed class ClaudeCodeChatClient(IOptions<ClaudeCodeOptions> options) : IChatClient
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private readonly ClaudeCodeOptions _options = options.Value;

    public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? chatOptions = null, CancellationToken cancellationToken = default)
    {
        var list = messages.ToList();
        if (list.Any(m => m.Role != ChatRole.System && m.Role != ChatRole.User))
            throw new NotSupportedException("Claude Code is called with system and user messages only.");

        var folder = Directory.CreateTempSubdirectory("jobfinder-claude-");
        try
        {
            // A file, because a long system prompt can pass Windows' 32,767-character command-line limit.
            var systemPromptPath = Path.Combine(folder.FullName, "system-prompt.txt");
            await File.WriteAllTextAsync(systemPromptPath, Join(list, ChatRole.System), Utf8, cancellationToken);

            var schema = (chatOptions?.ResponseFormat as ChatResponseFormatJson)?.Schema?.GetRawText();
            var output = await RunAsync(Arguments(_options, systemPromptPath, schema), folder.FullName, Join(list, ChatRole.User), cancellationToken);
            return new ChatResponse(new ChatMessage(ChatRole.Assistant, ReadResult(output)))
            {
                ModelId = _options.Model,
                FinishReason = ChatFinishReason.Stop,
            };
        }
        finally
        {
            try
            {
                folder.Delete(recursive: true);
            }
            catch (IOException)
            {
                // Left for the OS to clean up.
            }
        }
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? chatOptions = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var response = await GetResponseAsync(messages, chatOptions, cancellationToken);
        foreach (var update in response.ToChatResponseUpdates())
            yield return update;
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is not null ? null
        : serviceType == typeof(ChatClientMetadata) ? new ChatClientMetadata("claude-code", defaultModelId: _options.Model)
        : serviceType.IsInstanceOfType(this) ? this
        : null;

    public void Dispose()
    {
    }

    internal static IReadOnlyList<string> Arguments(ClaudeCodeOptions options, string systemPromptPath, string? jsonSchema)
    {
        List<string> args =
        [
            "--print",
            "--output-format", "json",
            "--model", options.Model,
            "--system-prompt-file", systemPromptPath,
            "--tools", "",
            "--safe-mode",
            "--strict-mcp-config",
            "--permission-prompts", "none",
            "--disable-slash-commands",
            "--no-session-persistence",
        ];
        if (options.Effort.Length > 0)
            args.AddRange(["--effort", options.Effort]);
        if (jsonSchema is not null)
            args.AddRange(["--json-schema", jsonSchema]);
        return args;
    }

    // The app's settings arrive as Section__Key variables, from .env or the real environment, and include
    // the bot token and the email password.
    internal static void RemoveAppSettings(IDictionary<string, string?> environment)
    {
        foreach (var key in environment.Keys.Where(key => key.Contains("__", StringComparison.Ordinal)).ToList())
            environment.Remove(key);
    }

    // Claude Code's --output-format json: one object with the reply in "result", or in "structured_output"
    // when --json-schema was given.
    internal static string ReadResult(string output)
    {
        JsonElement root;
        try
        {
            root = JsonDocument.Parse(output).RootElement;
        }
        catch (JsonException)
        {
            throw new ScoringModelException($"Claude Code printed something other than its JSON result: {Shorten(output)}");
        }

        var result = root.TryGetProperty("result", out var text) && text.ValueKind == JsonValueKind.String ? text.GetString() : null;
        if (root.TryGetProperty("is_error", out var isError) && isError.ValueKind == JsonValueKind.True)
        {
            var message = $"Claude Code: {Shorten(result ?? output)}";
            throw IsCausedByRequest(root, result)
                ? new ScoringRejectedException(message)
                : new ScoringModelException(message);
        }

        if (root.TryGetProperty("structured_output", out var structured) && structured.ValueKind == JsonValueKind.Object)
            return structured.GetRawText();
        return result ?? throw new ScoringModelException($"Claude Code returned no result: {Shorten(output)}");
    }

    // A refusal, no reply that fits the schema, or a prompt too long: the jobs in the request caused it.
    // Anything else (signed out, usage limit, overloaded) would fail for any request.
    private static bool IsCausedByRequest(JsonElement root, string? result) =>
        (root.TryGetProperty("stop_reason", out var stop) && stop.ValueKind == JsonValueKind.String && stop.GetString() == "refusal")
        || (root.TryGetProperty("subtype", out var subtype) && subtype.ValueKind == JsonValueKind.String
            && subtype.GetString()!.StartsWith("error_max_structured_output", StringComparison.Ordinal))
        || (root.TryGetProperty("api_error_status", out var status) && status.ValueKind == JsonValueKind.Number && status.GetInt32() is 400 or 413)
        || (result?.Contains("Prompt is too long", StringComparison.OrdinalIgnoreCase) ?? false);

    private async Task<string> RunAsync(IReadOnlyList<string> arguments, string workingDirectory, string input, CancellationToken ct)
    {
        var start = new ProcessStartInfo(_options.Command)
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = Utf8,
            StandardOutputEncoding = Utf8,
            StandardErrorEncoding = Utf8,
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        RemoveAppSettings(start.Environment);

        Process process;
        try
        {
            process = Process.Start(start) ?? throw new ScoringModelException($"Could not start {_options.Command}.");
        }
        catch (Win32Exception ex)
        {
            throw new ScoringModelException(
                $"Could not start \"{_options.Command}\": {ex.Message.TrimEnd('.')}. Install Claude Code, or set Scoring:ClaudeCode:Command to its full path.", ex);
        }

        using (process)
        {
            var stdout = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
            var stderr = process.StandardError.ReadToEndAsync(CancellationToken.None);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(_options.Timeout);

            try
            {
                await process.StandardInput.WriteAsync(input.AsMemory(), timeout.Token);
                process.StandardInput.Close();
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (Exception ex) when (ex is OperationCanceledException or IOException)
            {
                process.Kill(entireProcessTree: true);
                ct.ThrowIfCancellationRequested();
                if (ex is OperationCanceledException)
                    throw new ScoringModelException($"Claude Code did not answer within {_options.Timeout}.", ex);
                throw new ScoringModelException($"Claude Code stopped early: {Shorten(await stderr)}", ex);
            }

            var output = await stdout;
            if (process.ExitCode != 0 && output.Trim().Length == 0)
                throw new ScoringModelException($"Claude Code exited with code {process.ExitCode}: {Shorten(await stderr)}");
            return output;
        }
    }

    private static string Join(IEnumerable<ChatMessage> messages, ChatRole role) =>
        string.Join("\n\n", messages.Where(m => m.Role == role).Select(m => m.Text));

    private static string Shorten(string text) => text.Trim() is { Length: > 500 } trimmed ? trimmed[..500] + "…" : text.Trim();
}
