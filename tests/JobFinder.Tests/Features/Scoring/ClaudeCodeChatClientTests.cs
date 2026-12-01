using JobFinder.Features.Scoring.Models;

namespace JobFinder.Tests.Features.Scoring;

public class ClaudeCodeChatClientTests
{
    private static readonly ClaudeCodeOptions Options = new() { Command = "claude", Model = "sonnet", Effort = "medium", Timeout = TimeSpan.FromMinutes(1) };

    // Job ads are untrusted: the model must not be able to run anything or load anything of yours.
    [Fact]
    public void Arguments_TurnOffToolsAndEveryCustomization()
    {
        var args = ClaudeCodeChatClient.Arguments(Options, "prompt.txt", jsonSchema: null);

        Assert.Equal("", args[args.ToList().IndexOf("--tools") + 1]);
        Assert.Contains("--safe-mode", args);
        Assert.Contains("--strict-mcp-config", args);
        Assert.Equal("none", args[args.ToList().IndexOf("--permission-prompts") + 1]);
        Assert.DoesNotContain("--json-schema", args);
    }

    [Fact]
    public void Arguments_PassTheModelEffortAndSchema()
    {
        var args = ClaudeCodeChatClient.Arguments(Options, "prompt.txt", jsonSchema: "{}").ToList();

        Assert.Equal("sonnet", args[args.IndexOf("--model") + 1]);
        Assert.Equal("medium", args[args.IndexOf("--effort") + 1]);
        Assert.Equal("{}", args[args.IndexOf("--json-schema") + 1]);
        Assert.Equal("prompt.txt", args[args.IndexOf("--system-prompt-file") + 1]);
    }

    [Fact]
    public void RemoveAppSettings_DropsTheAppsSecretsAndKeepsTheRest()
    {
        var environment = new Dictionary<string, string?>
        {
            ["Telegram__BotToken"] = "secret",
            ["Email__Password"] = "secret",
            ["PATH"] = "/bin",
            ["USERPROFILE"] = "C:\\Users\\me",
        };

        ClaudeCodeChatClient.RemoveAppSettings(environment);

        Assert.Equal(["PATH", "USERPROFILE"], environment.Keys.Order());
    }

    [Fact]
    public void ReadResult_PrefersTheStructuredOutput() =>
        Assert.Equal(
            """{"scores":[]}""",
            ClaudeCodeChatClient.ReadResult("""{"type":"result","is_error":false,"result":"text","structured_output":{"scores":[]}}"""));

    [Fact]
    public void ReadResult_FallsBackToTheResultText() =>
        Assert.Equal("[]", ClaudeCodeChatClient.ReadResult("""{"type":"result","is_error":false,"result":"[]"}"""));

    // Something in the jobs caused these, so the scorer splits the batch instead of stopping the run.
    [Theory]
    [InlineData("""{"is_error":true,"subtype":"success","stop_reason":"refusal","result":"I can't help with that"}""")]
    [InlineData("""{"is_error":true,"subtype":"error_max_structured_output_retries"}""")]
    [InlineData("""{"is_error":true,"subtype":"success","result":"Prompt is too long"}""")]
    public void ReadResult_TurnsARequestTheModelTurnedDownIntoARejection(string output) =>
        Assert.Throws<ScoringRejectedException>(() => ClaudeCodeChatClient.ReadResult(output));

    [Fact]
    public void ReadResult_TurnsAnErrorIntoAModelFailure()
    {
        var error = Assert.Throws<ScoringModelException>(() =>
            ClaudeCodeChatClient.ReadResult("""{"type":"result","is_error":true,"result":"Usage limit reached"}"""));

        Assert.Equal("Claude Code: Usage limit reached", error.Message);
    }
}
