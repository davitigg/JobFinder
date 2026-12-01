using JobFinder.Cli;
using JobFinder.Infrastructure.Telegram;

namespace JobFinder.Features.Alerts;

public sealed class NotifyCommand(JobNotifier notifier, TelegramApi telegram)
{
    public async Task<int> RunAsync(CancellationToken ct)
    {
        telegram.EnsureConfigured();
        return await notifier.NotifyAsync(ct) ? ExitCode.Ok : ExitCode.Failed;
    }
}
