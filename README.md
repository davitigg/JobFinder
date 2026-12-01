# JobFinder

Collects job ads, has an AI model score each one against your profile, and sends the good matches to you on Telegram. From a job card you can apply by email with your CV attached, or open the ad and tick it as applied.

Built-in sources are [hr.ge](https://www.hr.ge) and [jobs.ge](https://jobs.ge) (Georgia) and LinkedIn job alert emails. The model is your choice: Claude Code on a Claude subscription, or any OpenAI-compatible API, including local models through Ollama or LM Studio.

## How it works

`run` fetches new ads, scores them, and sends every ad at or above your threshold as a Telegram card. Schedule it a few times a day. `listen` runs in the background and answers the card buttons:

| Button | Does |
|---|---|
| **Apply by email** | Turns the card into the email draft: the address from the ad, your template, your CV attached. **Send** sends it, **Cancel** goes back. |
| **Apply on hr.ge** (or the ad's site) | Opens the ad, for ads without an email address. |
| **☐ Applied** | Ticks the card as applied, with the date. Sending an email ticks it for you. |

Send `/threshold` to the bot to see the match threshold (50 until you change it), or `/threshold 60` to change it.

## What you need

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- A Telegram account
- A scoring model: [Claude Code](https://claude.com/claude-code) signed in to a Claude subscription, or an API key for an OpenAI-compatible provider, or a local model server
- Optional: an email account with IMAP and SMTP, for LinkedIn alerts and applying by email. Gmail works with the defaults.
- Optional, to read hiring pages that only render in a browser: Microsoft Edge on Windows, or on Linux and macOS the Chromium that step 1 downloads

## Setting it up

An AI agent can do this with you: it reads your CV, asks what it can't tell, writes your profile and settings, and walks you through the bot and email. In Claude Code, run `claude` in the repository and type `/setup-jobfinder`. With another agent, ask it to follow `.claude/skills/setup-jobfinder/SKILL.md`. Either way you type the passwords and tokens into `.env` yourself; the agent never sees them.

To do it by hand, run every command from the repository root; all relative paths start there.

1. Build the copy that the scheduled tasks run:

   ```bash
   dotnet publish src/JobFinder -c Release -o release
   ```

   On Linux and macOS, also download Chromium; Windows uses Edge. On Linux, the `sudo` line first installs the system libraries Chromium needs, on Debian and Ubuntu only; skip it on macOS. Run the second line as the user who will run JobFinder, because the browser goes into that user's cache.

   ```bash
   sudo "$(command -v dotnet)" release/JobFinder.dll install-browser --system-deps
   dotnet release/JobFinder.dll install-browser
   ```

2. Create your personal files from the examples. Git ignores all three destinations.

   ```bash
   cp .env.example .env
   cp jobfinder.example.json jobfinder.json
   mkdir cv && cp profile.example.yaml cv/profile.yaml
   ```

3. Fill in `cv/profile.yaml` and put your CV PDF in `cv/`. The model reads the whole profile; [scoring](docs/06-runtime/scoring.md) lists the fields that steer the score.

4. Edit `jobfinder.json`: set `Applying:CvPath` to your CV and write your [email templates](docs/08-crosscutting/settings.md#how-do-i-write-the-email-templates).

5. Create the Telegram bot. In Telegram, message [@BotFather](https://t.me/BotFather), send `/newbot`, and put the token it gives you in `.env` as `Telegram__BotToken`. Send your new bot any message, then find your chat id:

   ```bash
   dotnet release/JobFinder.dll chat-id
   ```

   Put the number in `.env` as `Telegram__ChatId`.

6. Optional, email. For Gmail, turn on 2-Step Verification, create an app password at [myaccount.google.com/apppasswords](https://myaccount.google.com/apppasswords), and set `Email__Address` and `Email__Password` in `.env`. For another provider, also set the `Email` [settings](docs/08-crosscutting/settings.md) in `jobfinder.json`. To get LinkedIn jobs, create a LinkedIn job alert with email notifications to this address and set `Fetching:LinkedIn:Enabled` to `true`.

7. Choose the [scoring model](docs/03-context/scoring-models.md). With Claude Code, sign in once by running `claude`.

8. Check everything:

   ```bash
   dotnet release/JobFinder.dll doctor
   ```

   Each line reads `ok`, `off` or `FAIL` with the reason. Fix every `FAIL` before scheduling.

9. Do a first run by hand, then [schedule it](docs/07-deployment/scheduling.md):

   ```bash
   dotnet release/JobFinder.dll run
   ```

## Commands

All of them run as `dotnet release/JobFinder.dll <command>`.

| Command | Does |
|---|---|
| `run` | Fetch, score and send. The command to schedule. |
| `listen` | Answer card buttons and `/threshold`; runs until stopped. |
| `doctor` | Check settings, profile, CV, Telegram, email, LinkedIn alerts, the model and the browser. |
| `stats` | Jobs per source: total, pending, set aside, matches, sent. |
| `threshold [value]` | Show or set the match threshold. |
| `fetch`, `score`, `notify` | One step of `run`. |
| `install-browser` | Download Playwright's Chromium into your user's cache. With `--system-deps`, install the Linux libraries it needs instead; run that with `sudo`. |
| `chat-id` | List the chats that messaged the bot. |
| `ping` | Send a test message to Telegram. |

## What leaves your computer

- **Job sites**: requests to hr.ge, jobs.ge and the hiring pages that short ads link to, named `JobFinder/0.1` and kept within each site's robots.txt and delays. LinkedIn pages are never opened; LinkedIn jobs come from your alert emails. [Job sources](docs/03-context/job-sources.md) has the details.
- **The scoring model**: your profile and the ad text. The model has no tools to act on them; see [scoring models](docs/03-context/scoring-models.md#what-can-the-model-see-and-do).
- **Email**: an application goes out only when you press **Send** on its draft. Gmail keeps a copy in Sent; some providers do not.

## Documentation

| Topic | Doc |
|---|---|
| Every setting, what goes in `.env`, email templates | [Settings](docs/08-crosscutting/settings.md) |
| Claude Code, OpenAI-compatible providers, local models | [Scoring models](docs/03-context/scoring-models.md) |
| How a job is scored, and what happens when a reply is wrong | [Scoring](docs/06-runtime/scoring.md) |
| How each job site and hiring page is read | [Job sources](docs/03-context/job-sources.md) |
| Running it on a schedule, and installing a new version | [Scheduling and updating](docs/07-deployment/scheduling.md) |
