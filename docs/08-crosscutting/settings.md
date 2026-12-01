# Settings

`src/JobFinder/appsettings.json` holds the defaults. `jobfinder.json` in the repository root overrides any of them, and `.env` or real environment variables override both, as `Section__Key` (for example `Scoring__BatchSize=5`). A list in `jobfinder.json` replaces the default list item by item: its first entry replaces the first default, and default entries past its end stay.

## What goes in `.env`

The secrets: the bot token, the email password and an API key. `.env.example` lists them with the chat id and the email address, which aren't secret and work in `jobfinder.json` too, as `Telegram:ChatId` and `Email:Address`.

| Key | Value |
|---|---|
| `Telegram__BotToken` | The token [@BotFather](https://t.me/BotFather) gives you. |
| `Telegram__ChatId` | Your chat id, from `dotnet release/JobFinder.dll chat-id`. |
| `Email__Address`, `Email__Password` | Your address and its app password, for LinkedIn alerts and applying by email. |
| `Scoring__OpenAiCompatible__ApiKey` | Only for a hosted `OpenAiCompatible` provider. |

`listen` reads `.env` when it starts, so restart it after a change.

## Every setting

| Setting | Default | Meaning |
|---|---|---|
| `Applying:CvPath` | `cv/cv.pdf` | The CV attached to every application. |
| `Applying:ProfilePath` | `cv/profile.yaml` | Your profile; [scoring](../06-runtime/scoring.md) explains what the model uses. |
| `Applying:Templates` | none | Email bodies by language code. `{position}` becomes the position as the ad names it. Sign each with your name. |
| `Applying:DefaultLanguage` | `en` | The template for ads in a language that has none. |
| `Scoring:Provider` | `ClaudeCode` | `ClaudeCode` or `OpenAiCompatible`; see [scoring models](../03-context/scoring-models.md). |
| `Scoring:ClaudeCode:Command` | `claude` | The Claude Code executable; give the full path when the scheduled tasks can't find it on `PATH`. |
| `Scoring:ClaudeCode:Model` | `sonnet` | A Claude Code model alias or full model name. |
| `Scoring:ClaudeCode:Effort` | `medium` | `low`, `medium`, `high`, `xhigh` or `max`. |
| `Scoring:OpenAiCompatible:Endpoint` | OpenAI | The provider's base URL. |
| `Scoring:OpenAiCompatible:Model` | none | The provider's model id. |
| `Scoring:OpenAiCompatible:StructuredOutput` | `true` | Set to `false` for a server that rejects `response_format`. |
| `Scoring:BatchSize` | `15` | Jobs per model request. `1` scores each job alone. |
| `Scoring:MaxBatchChars` | `60000` | Ad text per request; lower it for small local models. |
| `Scoring:MaxFailedRuns` | `2` | Runs a job may fail scoring before it is set aside. |
| `Scoring:ReplyLanguage` | `English` | The language of the card text. |
| `Scoring:LogFolder` | off | A folder such as `data/scoring-log` where each request to the model and its reply are saved as a text file. |
| `Fetching:HrGe:Enabled`, `Fetching:JobsGe:Enabled` | `true` | Turn a source off. |
| `Fetching:LinkedIn:Enabled` | `false` | Needs the email settings. |
| `Fetching:HrGe:SpecializationCodes` | `["738"]` | hr.ge specializations to search; 738 is IT. |
| `Fetching:JobsGe:CategoryId` | `6` | The `cid` of a jobs.ge category page; 6 is IT/Programming. |
| `Fetching:MaxNewPerSource` | `25` | New ads per source per run; the rest wait for the next run. |
| `Fetching:LinkedPages:UseBrowser` | `true` | Render hiring pages that need a browser. |
| `Fetching:LinkedPages:BrowserChannel` | Edge on Windows, Chromium elsewhere | `msedge`, `chrome`, or `chromium` for the one `install-browser` downloads. |
| `Email:ImapHost`, `ImapPort`, `SmtpHost`, `SmtpPort` | Gmail | Your provider's servers. Ports 993 and 465 use TLS from the start; any other port requires STARTTLS. |
| `Email:AuthServer` | `mx.google.com` | The server that writes the top `Authentication-Results` header of your incoming mail; a domain also matches its hosts. LinkedIn alerts must pass its DMARC check. When none pass, `doctor` names the server it found. |
| `Alerts:NotifyWindow` | 30 days | Only matches fetched within this window are sent, so lowering the threshold doesn't send stale ads. |
| `Http:UserAgent` | `JobFinder/0.1 (personal job alerts)` | The name every request to a job site or hiring page carries, the browser's included. |

The match threshold is not a setting: send `/threshold 60` to the bot, or run `dotnet release/JobFinder.dll threshold 60`. It starts at 50.

## How do I write the email templates?

Write each template in the language it is for. The scorer tags every ad with one of your template codes, so a `ka` template makes Georgian ads get Georgian emails:

```json
"Templates": {
  "en": "Hello,\n\nPlease find attached my CV for the {position} position. Thank you for considering my application.\n\nKind regards,\nYour Name",
  "ka": "მოგესალმებით,\n\nგიგზავნით ჩემს რეზიუმეს „{position}“ პოზიციისთვის. გმადლობთ ჩემი კანდიდატურის განხილვისთვის.\n\nპატივისცემით,\nთქვენი სახელი"
}
```
