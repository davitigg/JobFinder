# Scoring

`score`, and the scoring step of `run`, sends unscored jobs to the [scoring model](../03-context/scoring-models.md) in batches of up to `Scoring:BatchSize` jobs and `Scoring:MaxBatchChars` characters of ad text.

## What does the model get and return?

Each request holds the scoring instructions (`src/JobFinder/Features/Scoring/score-jobs.txt`), your whole `cv/profile.yaml`, and a batch of ads. For every ad the model returns a score from 0 to 100, whether you are eligible, and the card text: title, employer domain, workplace, salary, stack, requirements, strengths and gaps. It also returns what applying needs: the apply email if the ad gives one, the position as the ad names it, the ad's language (one of your template codes), and a subject line when the ad asks for one.

## Which profile fields steer the score?

| Field | Effect |
|---|---|
| `job_preferences.target_roles` | `primary` roles score highest, `acceptable` ones next. |
| `job_preferences.score_guide` | Your own score bands; without them a generic guide built on the target roles applies. |
| `job_preferences.hard_constraints` | Breaking one makes the job ineligible, and it is never sent. |
| `person.languages` | A job needing a language you don't speak is ineligible. |
| `do_not_claim` | Counted as gaps, never as strengths. |

## What happens when a reply is wrong?

An entry that breaks the rules (a missing field, a score out of range, text too long for a card, an email address not in the ad) is sent back once with its problems listed. When a whole reply is unusable, or the model turns a request down, the jobs in it are asked about one at a time, so one odd ad doesn't fail the others.

A job that still fails in `Scoring:MaxFailedRuns` runs is set aside; `stats` counts these. If the model can't be reached, or no reply in a run is usable (a sign of wrong model settings rather than bad ads), the run stops scoring without blaming any job and tells you on Telegram.

A job is scored again when its ad is relisted, or when the text of a linked hiring page arrives before its card is sent.
