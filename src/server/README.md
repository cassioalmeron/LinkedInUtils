# LinkedInUtils backend

ASP.NET Core (.NET 10) API used by the React frontend in `../web`. It generates LinkedIn comments with OpenAI and extracts the text of a LinkedIn post with Selenium.

The previous Python/FastAPI backend is kept untouched in [`legacy/`](legacy/) as a reference.

## Structure

| Project | Responsibility |
|---|---|
| `LinkedInUtils.Api` | Controllers, DTOs, request logging middleware, `Program.cs` |
| `LinkedInUtils.Core` | `CommentService` (OpenAI), `LinkedInContentService` (Selenium), `PromptService`, `CommentGenerationService` (records each call), `UsageService`, `Usage/ModelPricing` (hard-coded prices), `LinkedInUtilsDbContext` (EF Core, Postgres), migrations, `LinkedInUtilsException` |
| `LinkedInUtils.Tests` | MSTest tests |

## Endpoints

| Method | Route | Request body | Success response | Error |
|---|---|---|---|---|
| GET | `/api/health` | | `{ "message": "OK" }` | |
| POST | `/api/comments` | `{ "text", "tone", "observations" }` (`text` required) | `{ "comment" }` | 400 when `text` is missing; 500 `{ "detail" }` |
| POST | `/api/content` | `{ "url" }` (required) | `{ "content" }` | 400 when `url` is missing; 500 `{ "detail" }` |
| GET | `/api/prompts` | | `[{ "id", "code", "name", "content" }]` | 500 `{ "detail" }` |
| GET | `/api/prompts/{id}` | | `{ "id", "code", "name", "content" }` | 404 `{ "detail" }` |
| PUT | `/api/prompts/{id}` | `{ "name", "content" }` (`code` is never changed) | the saved prompt | 400 `{ "detail" }` (empty name/content, or `comment-user` without `{text}`); 404 |
| GET | `/api/usage?days=` | | `{ "from", "to", "totals": { "calls", "failed", "inputTokens", "outputTokens", "cost" }, "recent": [...] }` (50 latest, newest first, no texts) | 400 `{ "detail" }` when `days` is outside 1–365 (default 30) |
| GET | `/api/usage/{id}` | | a `recent` item plus `text`, `observations`, `comment` (null when the call failed) | 404 `{ "detail" }` |

Every `POST /api/comments` call is recorded (input, output, model, tokens, cost, duration, success
or error), including failed OpenAI calls. A failure to record never fails the comment.

## Configuration

Variables are read from the process environment. The `.env` file at the repository root is loaded automatically when present (it is the same file `docker compose` uses; see `../../.env.example`).

| Variable | Required | Description |
|---|---|---|
| `API_PORT` | yes | Port the API listens on (`http://0.0.0.0:{API_PORT}`) |
| `OPENAI_API_KEY` | yes | OpenAI API key; the app refuses to start without it |
| `OPENAI_MODEL` | no | Chat model, defaults to `gpt-3.5-turbo` |
| `CONNECTION_STRING` | yes | Postgres connection string; the app refuses to start without it. See [Database](../../docs/database.md) |
| `CHROME_DRIVER_PATH` | no | Path of the Chrome **binary**. When set, Chrome also runs headless with the server flags. Leave empty on a developer machine |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | no | OTLP endpoint for traces, metrics and logs (e.g. `http://localhost:18889`); empty = telemetry off. See [OpenTelemetry](../../docs/opentelemetry.md) |
| `OTEL_EXPORTER_OTLP_PROTOCOL` | no | OTLP protocol, `grpc` |

## Run

```bash
dotnet run --project LinkedInUtils.Api
```

Selenium Manager downloads the matching ChromeDriver automatically; Google Chrome must be installed. Swagger is available at `/swagger` in the Development environment.

Logs are written to `logs/log-<date>.log` under the application directory (`LinkedInUtils.Api/logs` when using `dotnet run`, `/app/logs` in Docker) and to the console.

## Test

```bash
dotnet test LinkedInUtils.sln
```

The Selenium path needs a real browser and LinkedIn, so it is verified manually.

## Docker

From the repository root:

```bash
docker compose up --build
```

The `Dockerfile` in this folder builds the API and installs Google Chrome in the runtime image. `legacy/` is excluded from the build context by `.dockerignore`.
