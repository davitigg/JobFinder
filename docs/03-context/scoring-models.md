# Scoring models

`Scoring:Provider` picks the model that scores jobs: `ClaudeCode`, or any provider with an OpenAI-compatible API through `OpenAiCompatible`. Every provider gets the same request and must answer in the same JSON schema; [scoring](../06-runtime/scoring.md) describes both.

To check a model, run `dotnet release/JobFinder.dll doctor`: it scores a made-up ad with your settings, which shows whether the model answers in the required format and whether your profile fits its context window.

## Claude Code

With `ClaudeCode`, JobFinder runs `claude` itself, on the subscription it is signed in to; no API key is needed. Sign in once by running `claude`. That covers running JobFinder for yourself: [Anthropic's usage policy](https://code.claude.com/docs/en/legal-and-compliance) asks anyone who builds a product or service on Claude to use an API key, through `OpenAiCompatible` with Anthropic's endpoint.

`Scoring:ClaudeCode:Model` and `Scoring:ClaudeCode:Effort` choose the model and how hard it thinks. When `doctor` passes in your terminal but a scheduled run can't start `claude`, the task's `PATH` lacks it: set `Scoring:ClaudeCode:Command` to its full path.

## OpenAI-compatible providers

Set `Scoring:Provider` to `OpenAiCompatible`, then `Scoring:OpenAiCompatible:Endpoint` and `Model`:

| Provider | `Endpoint` | API key |
|---|---|---|
| OpenAI | `https://api.openai.com/v1` | [platform.openai.com/api-keys](https://platform.openai.com/api-keys) |
| Anthropic API | `https://api.anthropic.com/v1/` | [platform.claude.com/settings/keys](https://platform.claude.com/settings/keys) |
| Google Gemini | `https://generativelanguage.googleapis.com/v1beta/openai/` | [aistudio.google.com/apikey](https://aistudio.google.com/apikey) |
| OpenRouter | `https://openrouter.ai/api/v1` | [openrouter.ai/keys](https://openrouter.ai/keys) |
| Ollama | `http://localhost:11434/v1` | none |
| LM Studio | `http://localhost:1234/v1` | none |

Put the key in `.env` as `Scoring__OpenAiCompatible__ApiKey`.

Replies must follow a JSON schema, and JobFinder asks the server to enforce it. A server that rejects `response_format` needs `Scoring:OpenAiCompatible:StructuredOutput` set to `false`. On OpenRouter, pick a model that lists structured outputs.

## Running a local model with Ollama

Small local models need smaller requests:

```json
"Scoring": {
  "Provider": "OpenAiCompatible",
  "BatchSize": 3,
  "MaxBatchChars": 15000,
  "OpenAiCompatible": { "Endpoint": "http://localhost:11434/v1", "Model": "qwen3:8b" }
}
```

Ollama gives a model 4,096 tokens of context by default, less than one request needs. Start it with `OLLAMA_CONTEXT_LENGTH=32768 ollama serve`, or set the context length in the Ollama app.

## What can the model see and do?

It sees your profile and the ad text, and it answers with text only. Ads are untrusted, so the model gets no tools:

- Claude Code runs with tools, MCP servers, hooks, plugins and your `CLAUDE.md` turned off, in an empty folder, without the secrets from `.env`.
- Requests to an `OpenAiCompatible` provider define no tools.
- An email address the model returns must appear in that ad, or the entry is rejected, so an ad can't redirect your application elsewhere.
