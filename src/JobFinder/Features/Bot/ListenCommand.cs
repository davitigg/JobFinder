using System.Globalization;
using JobFinder.Cli;
using JobFinder.Features.Applying;
using JobFinder.Infrastructure.Persistence;
using JobFinder.Infrastructure.Persistence.Queries;
using JobFinder.Infrastructure.Telegram;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;

namespace JobFinder.Features.Bot;

// Runs until stopped. Each update gets its own scope, so one failing press can't affect the next.
public sealed class ListenCommand(
    IServiceScopeFactory scopes,
    TelegramApi telegram,
    JobFinderDbContext db,
    IOptions<ApplyingOptions> applying,
    TimeProvider time,
    ILogger<ListenCommand> logger)
{
    private const string OffsetKey = "telegram_update_offset";
    private static readonly TimeSpan FirstRetry = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan LastRetry = TimeSpan.FromMinutes(1);

    public async Task<int> RunAsync(CancellationToken ct)
    {
        // Checked up front: the polling loop retries Telegram errors, which would hide this one forever.
        telegram.EnsureConfigured();

        var offset = await db.GetSettingAsync(OffsetKey, ct) is { } stored ? long.Parse(stored, CultureInfo.InvariantCulture) : (long?)null;
        var retry = FirstRetry;
        await CheckApplyingFilesAsync(ct);
        logger.LogInformation("Listening for button presses");

        try
        {
            while (true)
            {
                IReadOnlyList<TelegramUpdate> updates;
                try
                {
                    updates = await telegram.GetUpdatesAsync(offset, ct);
                    retry = FirstRetry;
                }
                // The laptop sleeping or the network dropping shows up here; wait and try again rather than exit.
                catch (Exception ex) when (ex is HttpRequestException or ExecutionRejectedException or TelegramException or TaskCanceledException
                                           && !ct.IsCancellationRequested)
                {
                    logger.LogWarning("Telegram unreachable, retrying in {Delay}: {Error}", retry, ex.Message);
                    await Task.Delay(retry, time, ct);
                    retry = TimeSpan.FromTicks(Math.Min(retry.Ticks * 2, LastRetry.Ticks));
                    continue;
                }

                foreach (var update in updates)
                {
                    await HandleAsync(update, ct);
                    // Saved after handling: a crash in between replays the press, which every action tolerates.
                    offset = update.UpdateId + 1;
                    await db.SetSettingAsync(OffsetKey, offset.Value.ToString(CultureInfo.InvariantCulture), ct);
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            logger.LogInformation("Stopped listening");
            return ExitCode.Ok;
        }
    }

    // Reported at startup, but not fatal: the files can be fixed while the listener runs, and Apply rereads them.
    private async Task CheckApplyingFilesAsync(CancellationToken ct)
    {
        if (!File.Exists(applying.Value.CvPath))
            logger.LogWarning("CV not found at {Path}; Apply will fail until it exists", Path.GetFullPath(applying.Value.CvPath));

        try
        {
            await CandidateProfile.LoadAsync(applying.Value.ProfilePath, ct);
        }
        catch (Exception ex) when (ex is FormatException or IOException)
        {
            logger.LogWarning("Profile problem; Apply will fail until it is fixed: {Error}", ex.Message);
        }
    }

    private async Task HandleAsync(TelegramUpdate update, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        try
        {
            await scope.ServiceProvider.GetRequiredService<BotUpdateHandler>().HandleAsync(update, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Update {UpdateId} failed", update.UpdateId);
        }
    }
}
