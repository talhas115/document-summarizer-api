# Document Summarizer API

A production-ready **.NET 8 / ASP.NET Core** document summarization service built with **Clean Architecture**.

## Architecture

```
src/
├── DocumentSummarizer.Domain/          ← Entities, Value Objects, Domain Exceptions
├── DocumentSummarizer.Application/     ← Use Cases, Interfaces, DTOs, Configuration
├── DocumentSummarizer.Infrastructure/  ← LLM Providers (Mock + OpenAI stub), Cache
└── DocumentSummarizer.Api/             ← Controllers, Models, Program.cs

tests/
└── DocumentSummarizer.Tests/           ← xUnit + Moq + FluentAssertions (44 tests)
```

## Features

- **Pluggable LLM provider** — switch via `Summarizer:ProviderName` in config (`Mock` | `OpenAI`)
- **Input validation & sanitization** — null-byte removal, line-ending normalization, word-boundary truncation
- **Large input handling** — truncates inputs > 50 000 chars before sending to provider
- **Idempotent caching** — SHA-256-keyed in-memory cache; swap to Redis via `ISummaryCache`
- **Graceful fallback** — LLM failure / timeout → returns a safe degraded response, never throws 500
- **Output validation** — min-length, non-printable ratio, corruption detection
- **Structured logging** — `ILogger` throughout; per-request trace scope in controller
- **Config-driven** — all tunables in `appsettings.json` under `"Summarizer"`

## Quick Start

```bash
# Run the API (Mock provider, no API key needed)
dotnet run --project src/DocumentSummarizer.Api

# Open Swagger UI
# http://localhost:5021/swagger
```

## Running Tests

```bash
dotnet test --configuration Release --logger "console;verbosity=normal"
```

**44 tests | 0 failures**

## Configuration

```json
{
  "Summarizer": {
    "ProviderName":             "Mock",
    "MaxSummaryLength":         500,
    "MaxInputLength":           50000,
    "MinAbsoluteSummaryLength": 20,
    "TimeoutSeconds":           30,
    "CacheTtlMinutes":          60,
    "OpenAI": {
      "ApiKey":  "<your-key>",
      "BaseUrl": "https://api.openai.com",
      "Model":   "gpt-4o-mini"
    }
  }
}
```

## Endpoints

| Method | Route | Description |
|--------|-------|-------------|
| `POST` | `/api/Summarizer/summarize` | Summarize raw text (JSON body) |
| `POST` | `/api/Summarizer/summarize/file` | Summarize plain-text file upload |

## Tech Stack

- .NET 8 · ASP.NET Core Web API
- xUnit · Moq · FluentAssertions
- Swagger / OpenAPI (Swashbuckle)
