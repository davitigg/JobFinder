using JobFinder.Cli;
using JobFinder.Infrastructure.Telegram;
using Microsoft.Extensions.Logging;

namespace JobFinder.Features.Admin;

// One-off helpers for connecting the bot: find the chat ID, then send a test message.
public sealed class TelegramSetupCommands(TelegramApi telegram, ILogger<TelegramSetupCommands> logger)
{
    public async Task<int> ListChatsAsync(CancellationToken ct)
    {
        var chats = await telegram.GetRecentChatsAsync(ct);
        if (chats.Count == 0)
        {
            logger.LogError("No messages found. Send your bot any message in Telegram, then run this again.");
            return ExitCode.Failed;
        }

        foreach (var (chatId, name) in chats)
            Console.WriteLine($"{chatId}  {name}");
        return ExitCode.Ok;
    }

    public async Task<int> PingAsync(CancellationToken ct)
    {
        await telegram.SendAsync(new TelegramMessage("✅ JobFinder is connected."), ct);
        logger.LogInformation("Test message sent.");
        return ExitCode.Ok;
    }
}
