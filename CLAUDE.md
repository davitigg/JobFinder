# JobFinder

.NET 10 console app that fetches job ads, scores them through an `IChatClient`, sends matches to Telegram as cards, and answers the card buttons. User setup is in `README.md`; settings, models, sources, scoring and scheduling are in `docs/` (map: `docs/index.md`).

## Commands

```bash
dotnet build
dotnet test
dotnet run --project src/JobFinder -- doctor
dotnet publish src/JobFinder -c Release -o release
dotnet tool restore
cd src/JobFinder && dotnet ef migrations add NameOfChange -o Infrastructure/Persistence/Migrations
```

Run the app from the repository root: `jobfinder.json`, `cv/` and `data/` resolve against the working directory. To try a change without touching the real database or sending cards, use another database file and run `fetch` and `score`, not `run` or `notify`:

```bash
ConnectionStrings__JobFinder="Data Source=data/next.db" dotnet run --project src/JobFinder -- score
```

## Where to look first

| When touching | Read first |
|---|---|
| `Features/Scoring/**` | `docs/06-runtime/scoring.md`, then `score-jobs.txt` and `ScoringReply.cs` together: the prompt describes the reply, `ScoringReply` enforces it |
| `Features/Scoring/Models/**` | `docs/03-context/scoring-models.md`; in `ClaudeCodeChatClient.cs`, its header comment: every CLI flag and the environment scrub are safety measures |
| `Features/Fetching/**` | `docs/03-context/job-sources.md`, then the source's `*Options.cs` and the comments in its parser; they record each site's quirks |
| `Features/Bot/**`, `Features/Alerts/JobCard.cs` | `BotUpdateHandler.cs`: a card is one message edited in place, and buttons act only on a job's latest card (`FindCardJobAsync`) |
| `Features/Applying/ApplicationService.cs` | `SendAsync`: an application is saved as `Sending` before SMTP, so it goes out at most once |
| `Domain/**`, `Infrastructure/Persistence/**` | `JobConfiguration.cs`, then add a migration |
| `appsettings.json`, any `*Options.cs`, `*.example.*` | `docs/08-crosscutting/settings.md` and `.claude/skills/setup-jobfinder/SKILL.md`; keep both in step |
| `release/`, `Features/Bot/ListenCommand.cs`, `Features/Run/**` | `docs/07-deployment/scheduling.md`: the scheduled tasks and cron lines that run them, and how to update |

## Rules

- Never read or edit `.env`: it holds the bot token and email password.
- Never commit `cv/`, `data/`, `jobfinder.json` or `release/`; they are personal or installed.
- Never fetch LinkedIn pages; LinkedIn jobs come only from alert emails. Keep `Http:UserAgent` honest and the robots.txt delays (jobs.ge asks for 5 s). Never disguise the browser, retry a page a site refused (403) some other way, or call a site's private API.
- The scoring model gets no tools. New scoring input goes into the prompt; never give the model a way to act.
- `release/` is the installed copy, held open by the `JobFinder Listener` scheduled task. Before `dotnet publish`, stop it with both lines of "How do I install a new version?" in `docs/07-deployment/scheduling.md`: `Stop-ScheduledTask` alone leaves `dotnet … listen` running. Run `Start-ScheduledTask` after. Never start a second `listen` for the same bot; Telegram answers 409.
- Tunables live in `appsettings.json` behind an options class registered with `AddValidatedOptions`, never in constants.
- A CLI command is one class in its feature folder, registered in that feature's `*Services.cs` and in `Cli/CommandLine.cs`.
- `Assessment` is an EF owned type, so its columns are nullable (an unscored job has none). Required fields are enforced by `Assessment` itself and by `ScoringReply`, not the schema.
- Tests that touch EF derive from `DatabaseTest`, which runs the real migrations on in-memory SQLite.
