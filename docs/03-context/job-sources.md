# Job sources

`fetch`, and the first step of `run`, reads new ads from hr.ge, jobs.ge and LinkedIn alert emails, then reads the hiring pages that short ads link to. Code turns every page into plain text; the scoring model only ever sees that text. Each request to a site carries `Http:UserAgent` (`JobFinder/0.1 (personal job alerts)`).

## How is each source read?

| Source | How |
|---|---|
| hr.ge | The JSON API the hr.ge site itself uses (`Fetching:HrGe:ApiBaseUrl`), filtered by `SpecializationCodes`, with a second between requests. The ad's description arrives as HTML and becomes plain text; the ad's apply email and apply link are added to it. |
| jobs.ge | HTML. The category page (`CategoryId`) lists the ads and each ad's page holds its text, with 5 seconds between requests, as jobs.ge's robots.txt asks. An ad's full text exists in one language only; the other language's page is a stub that links to it, and JobFinder follows that link. |
| LinkedIn | Alert emails only; JobFinder never opens a LinkedIn page. Over IMAP it reads the last 7 days (`Lookback`) of mail from `AlertSender` in All Mail, so archived or labelled alerts count too. An email counts only when the top `Authentication-Results` header, written by `Email:AuthServer`, shows DMARC pass for linkedin.com. Each job card sits inside its job link, which gives the title, company and location. |

When jobs.ge changes its layout, the parser finds no ads or no ad text. A listing with no ads fails the source; an ad page without text is retried next run, and when every new ad page fails, the run warns you on Telegram.

## How are the hiring pages behind short ads read?

Many ads are a short intro and a link to the employer's hiring page, where the real requirements are. For each ad shorter than `Fetching:LinkedPages:ShortAdChars` (1,500 characters), JobFinder:

1. **Picks up to `MaxLinksPerAd` (2) links,** skipping `SkippedHosts` (social sites, the job boards themselves), bare home pages, and links to files.
2. **Checks the site's robots.txt** (the `User-agent: *` group) and skips a disallowed page without requesting it.
3. **Fetches the page,** a second apart (`RequestDelay`). A page that answers with an error, 403 included, counts as failed and isn't retried.
4. **Extracts the text:**
   - the page's schema.org `JobPosting` data, when it has some;
   - otherwise the text of its main content, without scripts, menus, buttons and form fields.
5. **Renders it in the headless browser** when fewer than 200 characters are left, which means the page is an empty JavaScript app. This happens only once, only when `UseBrowser` is on, and the browser also identifies as `Http:UserAgent`.
6. **Keeps the page's title and description** when even that yields nothing.

The text, capped at `MaxPageChars` (8,000 characters), is appended to the ad, and a job whose card hasn't been sent yet is scored again with it. At most `MaxJobsPerRun` (200) jobs get their links checked per run.
