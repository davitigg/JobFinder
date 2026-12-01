using System.CommandLine;
using System.CommandLine.Parsing;
using JobFinder.Features.Admin;
using JobFinder.Features.Alerts;
using JobFinder.Features.Bot;
using JobFinder.Features.Fetching;
using JobFinder.Features.Fetching.LinkedPages;
using JobFinder.Features.Run;
using JobFinder.Features.Scoring;
using JobFinder.Infrastructure.Persistence;
using JobFinder.Infrastructure.Telegram;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobFinder.Cli;

public static class CommandLine
{
    public static RootCommand Build(IServiceProvider services) => new("JobFinder: job alerts scored against your profile")
    {
        Run(services),
        Fetch(services),
        Score(services),
        Notify(services),
        Listen(services),
        Doctor(services),
        InstallBrowser(services),
        Threshold(services),
        Stats(services),
        ChatId(services),
        Ping(services),
    };

    private static Command Run(IServiceProvider services)
    {
        var maxNew = MaxNewOption();
        var command = new Command("run", "Fetch, score and send: the command to schedule") { maxNew };
        command.SetAction((parse, ct) => RunAsync<RunCommand>(services, c => c.RunAsync(parse.GetValue(maxNew), ct), exclusive: true));
        return command;
    }

    private static Command Fetch(IServiceProvider services)
    {
        var maxNew = MaxNewOption();
        var command = new Command("fetch", "Fetch new jobs from the enabled sources and read the pages linked from short ads") { maxNew };
        command.SetAction((parse, ct) => RunAsync<FetchCommand>(services, c => c.RunAsync(parse.GetValue(maxNew), ct), exclusive: true));
        return command;
    }

    private static Command Score(IServiceProvider services)
    {
        var command = new Command("score", "Score unscored jobs with the configured model");
        command.SetAction((_, ct) => RunAsync<ScoreCommand>(services, c => c.RunAsync(ct), exclusive: true));
        return command;
    }

    private static Command Notify(IServiceProvider services)
    {
        var command = new Command("notify", "Send unsent matches at or above the threshold to Telegram");
        command.SetAction((_, ct) => RunAsync<NotifyCommand>(services, c => c.RunAsync(ct), exclusive: true));
        return command;
    }

    private static Command Listen(IServiceProvider services)
    {
        var command = new Command("listen", "Answer the buttons on job cards and Telegram commands; runs until stopped");
        command.SetAction((_, ct) => RunAsync<ListenCommand>(services, c => c.RunAsync(ct)));
        return command;
    }

    private static Command Doctor(IServiceProvider services)
    {
        var command = new Command("doctor", "Check the settings, files, Telegram, email, scoring model and browser");
        command.SetAction((_, ct) => RunAsync<DoctorCommand>(services, c => c.RunAsync(ct)));
        return command;
    }

    // No database: run with sudo for --system-deps, a database it created would belong to root.
    private static Command InstallBrowser(IServiceProvider services)
    {
        var systemDeps = new Option<bool>("--system-deps") { Description = "Install the system libraries Chromium needs on Linux instead; run it with sudo" };
        var command = new Command("install-browser", "Download Playwright's Chromium for reading hiring pages, for machines without Edge") { systemDeps };
        command.SetAction((parse, _) => RunAsync<InstallBrowserCommand>(services, c => c.RunAsync(parse.GetValue(systemDeps)), database: false));
        return command;
    }

    private static Command Threshold(IServiceProvider services)
    {
        var value = new Argument<int?>("value") { Description = "New threshold, 0-100", Arity = ArgumentArity.ZeroOrOne };
        value.Validators.Add(result =>
        {
            if (result.GetValueOrDefault<int?>() is < 0 or > 100)
                result.AddError("The threshold must be from 0 to 100.");
        });

        var command = new Command("threshold", "Show or set the match threshold") { value };
        command.SetAction((parse, ct) => RunAsync<ThresholdCommand>(services, c => c.RunAsync(parse.GetValue(value), ct)));
        return command;
    }

    private static Command Stats(IServiceProvider services)
    {
        var command = new Command("stats", "Show job counts per source");
        command.SetAction((_, ct) => RunAsync<StatsCommand>(services, c => c.RunAsync(ct)));
        return command;
    }

    private static Command ChatId(IServiceProvider services)
    {
        var command = new Command("chat-id", "List chats that messaged the bot, to find Telegram__ChatId");
        command.SetAction((_, ct) => RunAsync<TelegramSetupCommands>(services, c => c.ListChatsAsync(ct)));
        return command;
    }

    private static Command Ping(IServiceProvider services)
    {
        var command = new Command("ping", "Send a test message to Telegram");
        command.SetAction((_, ct) => RunAsync<TelegramSetupCommands>(services, c => c.PingAsync(ct)));
        return command;
    }

    // No default here: reading Fetching:MaxNewPerSource while parsing would let a bad Fetching setting stop
    // a whole run, instead of only its fetch step.
    private static Option<int?> MaxNewOption()
    {
        var maxNew = new Option<int?>("--max-new") { Description = "At most this many new jobs per source; Fetching:MaxNewPerSource when left out" };
        maxNew.Validators.Add(result =>
        {
            if (result.GetValueOrDefault<int?>() is <= 0)
                result.AddError("--max-new must be a positive whole number.");
        });
        return maxNew;
    }

    // One DI scope per command: it owns the DbContext and closes the headless browser at the end.
    // Exclusive commands share a lock, so two of them never score or send the same jobs at once.
    private static async Task<int> RunAsync<TCommand>(IServiceProvider services, Func<TCommand, Task<int>> run, bool exclusive = false, bool database = true)
        where TCommand : notnull
    {
        await using var scope = services.CreateAsyncScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<TCommand>>();

        using var runLock = exclusive ? RunLock.TryAcquire(PersistenceServices.DatabasePath(services.GetRequiredService<IConfiguration>()) + ".lock") : null;
        if (exclusive && runLock is null)
        {
            logger.LogWarning("Another fetch, score, notify or run is in progress; try again when it ends.");
            return ExitCode.Failed;
        }

        if (database)
            await scope.ServiceProvider.GetRequiredService<JobFinderDbContext>().Database.MigrateAsync();
        try
        {
            return await run(scope.ServiceProvider.GetRequiredService<TCommand>());
        }
        catch (TelegramException ex)
        {
            logger.LogError("{Error}", ex.Message);
            return ExitCode.Failed;
        }
        catch (OptionsValidationException ex)
        {
            logger.LogError("Invalid settings: {Errors}. Run doctor to check them all.", string.Join("; ", ex.Failures));
            return ExitCode.Failed;
        }
    }
}
