# LinkedInUtils

A small web app for LinkedIn: paste a post's URL to pull its text, then generate a professional
comment for it with OpenAI, picking a tone and adding your own observations. The prompts sent to
OpenAI are stored in Postgres and edited from the *Prompts* screen. Every generated comment is
recorded with its input, output, tokens and cost, and shown on the *Usage* screen.

A Chrome extension adds a *Generate comment* icon to every post on LinkedIn: it reads the post,
calls the same API and fills the post's comment box; you review it and click *Post* yourself.

## Stack

- **Backend:** ASP.NET Core (.NET 10), EF Core + Postgres (Npgsql), OpenAI .NET SDK, Selenium +
  Google Chrome, Serilog, OpenTelemetry, MSTest
- **Frontend:** React 19, TypeScript, Vite, react-router (`HashRouter`), axios, react-toastify, served
  by nginx in Docker
- **Chrome extension:** Manifest V3, TypeScript, Vite, Vitest + jsdom (no React)
- **Infra:** Docker Compose; an existing shared Postgres container; optional Aspire Dashboard for
  telemetry

## Structure

```
src/
  server/                 C# backend (LinkedInUtils.sln)
    LinkedInUtils.Api/    controllers, DTOs, request logging, Telemetry.cs, Program.cs
    LinkedInUtils.Core/   CommentService (OpenAI), LinkedInContentService (Selenium),
                          PromptService, CommentGenerationService, UsageService,
                          Usage/ModelPricing, LinkedInUtilsDbContext + migrations
    LinkedInUtils.Tests/  MSTest tests
    legacy/               previous Python/FastAPI backend, kept as a reference
  web/                    React frontend: pages/Home (comment), pages/Prompts, pages/Usage
  extension/              Chrome extension (see src/extension/README.md)
docs/
  plans/                  implementation plans (NNN-slug.md)
  database.md             Postgres, migrations, seed
  opentelemetry.md        telemetry setup
scripts/
  otel-dashboard.ps1      starts or reuses a local Aspire Dashboard
docker-compose.yml
```

## API

| Method | Route | Body | Response |
|---|---|---|---|
| GET | `/api/health` | | `{ "message": "OK" }` |
| POST | `/api/comments` | `{ "text", "tone", "observations" }` | `{ "comment" }` |
| POST | `/api/content` | `{ "url" }` | `{ "content" }` |
| GET | `/api/prompts` | | `[{ "id", "code", "name", "content" }]` |
| GET | `/api/prompts/{id}` | | `{ "id", "code", "name", "content" }` |
| PUT | `/api/prompts/{id}` | `{ "name", "content" }` | the saved prompt |
| GET | `/api/usage?days=30` | | `{ "from", "to", "totals", "recent" }` — totals and the 50 latest calls, no texts |
| GET | `/api/usage/{id}` | | one call with its input (`text`, `tone`, `observations`) and output (`comment`) |

The frontend has three pages: *Comment* (`#/`), *Prompts* (`#/prompts`) and *Usage* (`#/usage`).

**Costs** are calculated from the prices hard-coded in
`src/server/LinkedInUtils.Core/Usage/ModelPricing.cs` (USD per 1M tokens). To use another
`OPENAI_MODEL`, add its price there; otherwise its calls are recorded with an empty cost.

Details in [src/server/README.md](src/server/README.md).

## Configuration

Copy `.env.example` to `.env` at the repository root. Both `docker compose` and the backend
(`dotnet run`) read it.

| Variable | Used by | Purpose |
|---|---|---|
| `API_PORT` | backend, compose | port the API listens on |
| `OPENAI_API_KEY` | backend | OpenAI key (required) |
| `OPENAI_MODEL` | backend | optional, defaults to `gpt-3.5-turbo` |
| `CONNECTION_STRING` | backend, compose | Postgres connection (required); see [docs/database.md](docs/database.md) |
| `CHROME_DRIVER_PATH` | backend | Chrome binary path; when set, Chrome runs headless. Leave empty on a dev machine |
| `OTEL_EXPORTER_OTLP_ENDPOINT` / `OTEL_EXPORTER_OTLP_PROTOCOL` | backend (`dotnet run`) | telemetry; empty = off |
| `DOCKER_OTEL_EXPORTER_OTLP_ENDPOINT` | compose | telemetry endpoint inside the container; empty = off |
| `VITE_API_URL` | frontend (build time) | backend URL the browser calls |
| `FRONTEND_PORT` | compose | host port for the frontend |

## Run with Docker

```bash
docker compose up --build -d
docker compose ps
docker compose logs -f backend
docker compose down
```

## Run locally

Backend (needs Google Chrome installed and the shared Postgres container running; migrations and
the prompt seed run at startup):

```bash
dotnet run --project src/server/LinkedInUtils.Api
```

Frontend:

```bash
cd src/web
yarn install
yarn dev        # dev server
yarn build      # type-check + production build
yarn lint
```

Chrome extension (the API must be running):

```bash
cd src/extension
yarn install
yarn build      # output in src/extension/dist
```

Then on `chrome://extensions` turn on *Developer mode*, click *Load unpacked* and pick
`src/extension/dist`. In the extension's options set the API address
(`http://localhost:<API_PORT>`) and click *Test connection*. After a rebuild, click *reload* on the
extension and reload the LinkedIn tab. Details in [src/extension/README.md](src/extension/README.md).

## Tests

```bash
dotnet test src/server/LinkedInUtils.sln
```

Database tests use EF Core InMemory (no Postgres needed). The Selenium path needs a real browser
and LinkedIn, so it is checked manually. The frontend has no
test suite. The extension's LinkedIn DOM helpers are tested with synthetic HTML:
`cd src/extension && yarn test`.

## Telemetry

```powershell
./scripts/otel-dashboard.ps1     # dashboard UI at http://localhost:18888
```

Telemetry is off until an endpoint is set. For `dotnet run` set `OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:18889`;
for Docker set `DOCKER_OTEL_EXPORTER_OTLP_ENDPOINT=http://host.docker.internal:18889` and recreate the
backend (`docker compose up -d backend`). See [docs/opentelemetry.md](docs/opentelemetry.md).
