---
name: setup-jobfinder
description: >-
  Set up JobFinder for a new person: their profile, settings, Telegram bot, email, scoring model,
  first run and schedule. Use when the user asks to "set up JobFinder", "set it up for me",
  "install this", "configure job alerts", "get started", or works in a clone that has no
  jobfinder.json yet.
---

# Setting up JobFinder

The person types every secret into `.env` themselves. Never open, read, edit or print `.env`, and never ask for a token or password in the chat.

❌ "Paste your bot token here and I'll add it."

✅ "Open `.env` in your editor, paste the token after `Telegram__BotToken=`, save, and tell me when it's done."

If a secret is pasted into the chat anyway, don't repeat it; ask them to put it in `.env` and to revoke it and make a new one, because the chat is not a safe place for it.

Run every command from the repository root. `README.md` is the same setup for humans. `docs/08-crosscutting/settings.md` (every setting) and `docs/03-context/scoring-models.md` (providers and their endpoints) are the reference for steps 1 and 5.

## Steps

1. **Check the tools.**
   - `dotnet --version` must print 10 or later. Otherwise send the person to https://dotnet.microsoft.com/download/dotnet/10.0 and wait until it is installed.
   - Ask which model should score their jobs. Claude Code is the default: `claude --version` must work and they must be signed in (running `claude` once signs in). Any other model: note the provider from the table in `docs/03-context/scoring-models.md` for step 5.

2. **Build and create the personal files.**

   ```bash
   dotnet publish src/JobFinder -c Release -o release
   ```

   On Linux and macOS, run `dotnet release/JobFinder.dll install-browser` to download Chromium; Windows uses Edge. On Linux, first ask the person to run this in their own terminal, because `sudo` asks for their password:

   ```bash
   sudo "$(command -v dotnet)" release/JobFinder.dll install-browser --system-deps
   ```

   It works on Debian and Ubuntu. On another distribution, or if they'd rather skip the browser, set `Fetching:LinkedPages:UseBrowser` to `false` in step 5; ads then miss the text of hiring pages that only render in a browser.

   Copy `jobfinder.example.json` to `jobfinder.json`, `profile.example.yaml` to `cv/profile.yaml`, and `.env.example` to `.env`, but only the ones that don't exist yet. If one exists, ask before replacing it. After copying `.env`, the rule above applies to it.

3. **Write `cv/profile.yaml` with the person.** The model scores every job against this file, so it is the part that matters most.
   - Ask for their CV: a PDF or Word file, LinkedIn's "Save to PDF" of their profile, or text pasted into the chat. Read it.
   - Fill in the shape of `profile.example.yaml` from the CV. Never add a skill, employer or year that is not in the CV or in their answers.
   - Ask only what the CV doesn't answer:

     | Question | Goes into |
     |---|---|
     | Which roles do you want most, and which would you also take? | `job_preferences.target_roles.primary`, `.acceptable` |
     | Where can you work from? What rules a job out (work permit, relocation, a city)? | `job_preferences.hard_constraints` |
     | Which languages do you speak, at what level? | `person.languages` |
     | Is anything in your CV something you can't really claim? | `do_not_claim` |
     | Do you want your own score bands? | `job_preferences.score_guide` (optional) |

   - Show the whole file and save it only after they approve it.
   - Ask for the CV PDF that applications should attach, and copy it into `cv/`.

4. **Ask what they want to use**, before writing settings:
   - Job sites: hr.ge and jobs.ge carry Georgian jobs only, so ask whether they look for work in Georgia. If they want a field other than IT, find its code together: the specialization filter on hr.ge (`Fetching:HrGe:SpecializationCodes`), the `cid` in a jobs.ge category address (`Fetching:JobsGe:CategoryId`).
   - LinkedIn alerts: these need an email account that receives LinkedIn's job alert emails.
   - Applying by email: needs the same email account.

5. **Write `jobfinder.json`.** Keep only the keys that differ from `src/JobFinder/appsettings.json`.
   - `Applying:CvPath`: the PDF copied in step 3.
   - `Applying:Templates`: ask which languages they apply in. Write one template per language code, in that language, with `{position}` where the position goes, signed with their name as written in that language. Show the templates and wait for approval. `Applying:DefaultLanguage` is the template for ads in any other language.

     ❌ `"en": "...Kind regards,\nYour Name"`

     ✅ `"en": "Hello,\n\nPlease find attached my CV for the {position} position. Thank you for considering my application.\n\nKind regards,\nNino Beridze"`

   - `Fetching:HrGe:Enabled`, `Fetching:JobsGe:Enabled`, `Fetching:LinkedIn:Enabled`: from step 4.
   - `Scoring`: the provider from step 1. For `OpenAiCompatible`, set `Endpoint` and `Model`; the API key goes into `.env` as `Scoring__OpenAiCompatible__ApiKey`, typed by the person. For Ollama, also set `BatchSize` 3 and `MaxBatchChars` 15000, and tell them to raise Ollama's context length, as `docs/03-context/scoring-models.md` describes.
   - `Scoring:ReplyLanguage`: only if they want card text in a language other than English.

6. **Connect Telegram.**
   - Tell them: in Telegram, open @BotFather, send `/newbot`, pick a name and a username, and paste the token into `.env` after `Telegram__BotToken=`.
   - When they say it is saved, ask them to send their new bot any message, then run `dotnet release/JobFinder.dll chat-id`.
   - The chat id is not a secret: put it in `jobfinder.json` as `Telegram:ChatId`.

7. **Connect email**, only if step 4 needs it.
   - Gmail: they turn on 2-Step Verification and create an app password at https://myaccount.google.com/apppasswords, then paste it into `.env` after `Email__Password=`. Put their address in `jobfinder.json` as `Email:Address`.
   - Another provider: ask for its IMAP and SMTP servers and ports (its help pages list them) and set `Email:ImapHost`, `ImapPort`, `SmtpHost`, `SmtpPort`.
   - LinkedIn alerts: they search LinkedIn Jobs for their role and location, turn on a job alert, and choose email notifications to this address.

8. **Run `dotnet release/JobFinder.dll doctor`** and repeat until no line says `FAIL`. Explain each `FAIL` in plain words before fixing it:

   | `FAIL` line | Fix |
   |---|---|
   | `Settings` | The message names the key; correct it in `jobfinder.json`. |
   | `Profile` | Invalid YAML at the line it names; usually a line that starts with a quote and needs the whole value quoted. |
   | `CV` | `Applying:CvPath` doesn't point at the PDF. |
   | `Telegram` | Wrong token (they fix `.env`), wrong chat id, or they haven't messaged the bot yet. |
   | `Email` | Wrong password or address; for Gmail, an app password, not the account password. |
   | `LinkedIn alerts` | Set `Email:AuthServer` to what the line suggests. |
   | `Scoring model` | Claude Code not signed in (run `claude`) or not found (set `Scoring:ClaudeCode:Command` to its full path); for other providers, the key, model name or endpoint. |
   | `Browser` | Do what the line says: `install-browser`, or its `--system-deps` line, which the person runs with `sudo`. If they don't want a browser, set `Fetching:LinkedPages:UseBrowser` to `false`. |

9. **Ask before the first run.** Say what it does: it fetches up to 25 new ads per site, scores them with their model (which uses their subscription or API credit), and sends every match at or above the threshold to their Telegram. Run it only if they agree:

   ```bash
   dotnet release/JobFinder.dll run
   dotnet release/JobFinder.dll stats
   ```

   Tell them the threshold is 50 and that `/threshold 60` in the bot chat changes it.

10. **Ask before scheduling.** Ask what times `run` should happen (the defaults are 12:00 and 17:00), show the commands for their OS from `docs/07-deployment/scheduling.md` with those times, and run them only if they agree. On Linux and macOS, add the lines to the existing crontab (`crontab -l`, then append) rather than replacing it.

11. **Check the buttons.** `listen` has to be running: the Windows commands start it; on Linux and macOS `@reboot` starts it only at the next boot, so start it now with `nohup dotnet release/JobFinder.dll listen >> data/listener.log 2>&1 &`. Then ask them to press **☐ Applied** on a card from the first run; it should change to **☑ Applied** with today's date.

## Rules

- Never commit, push, or `git add -f` anything; `cv/`, `data/`, `jobfinder.json` and `.env` are personal and ignored by git.
- Ask before anything that sends something or changes the machine: installing software, the first run, scheduled tasks or cron entries.
