# JobFinder docs

Start with the [README](../README.md): what JobFinder is and how to set it up.

## 03 Context

- [Job sources](03-context/job-sources.md): how hr.ge, jobs.ge, LinkedIn alerts and the hiring pages behind short ads are read, and the rules every request follows.
- [Scoring models](03-context/scoring-models.md): Claude Code or an OpenAI-compatible provider, local models, and what the model can see and do.

## 06 Runtime

- [Scoring](06-runtime/scoring.md): what a request holds, which profile fields steer the score, and what happens when a reply is wrong.

## 07 Deployment

- [Scheduling and updating](07-deployment/scheduling.md): the Windows tasks or cron lines that run JobFinder, and how to install a new version.

## 08 Crosscutting

- [Settings](08-crosscutting/settings.md): where settings come from, what goes in `.env`, every setting, and the email templates.
