# LinkedInUtils

A small web app for LinkedIn: paste a post's URL to pull its text, then generate a professional
comment for it with OpenAI, picking a tone and adding your own observations.

## Stack

- **Backend:** ASP.NET Core (.NET 10), OpenAI .NET SDK, Selenium + Google Chrome, Serilog,
  OpenTelemetry, MSTest
- **Frontend:** React 19, TypeScript, Vite, axios, react-toastify, served by nginx in Docker
- **Infra:** Docker Compose; optional Aspire Dashboard for telemetry

## Structure

```
src/
  server/                 C# backend (LinkedInUtils.sln)
    LinkedInUtils.Api/    controllers, DTOs, request logging, Telemetry.cs, Program.cs
    LinkedInUtils.Core/   CommentService (OpenAI), LinkedInContentService (Selenium)
    LinkedInUtils.Tests/  MSTest tests
    legacy/               previous Python/FastAPI backend, kept as a reference
  web/                    React frontend
docs/
  plans/                  implementation plans (NNN-slug.md)
  opentelemetry.md        telemetry setup
scripts/
  otel-dashboard.ps1      starts or reuses a local Aspire Dashboard
docker-compose.yml
```

## API

| Method | Route | Body | Response |
|---|---|---|---|
| GET | `/health` | | `{ "message": "OK" }` |
| POST | `/comments` | `{ "text", "tone", "observations" }` | `{ "comment" }` |
| POST | `/content` | `{ "url" }` | `{ "content" }` |

Details in [src/server/README.md](src/server/README.md).

## Configuration

Copy `.env.example` to `.env` at the repository root. Both `docker compose` and the backend
(`dotnet run`) read it.

| Variable | Used by | Purpose |
|---|---|---|
| `API_PORT` | backend, compose | port the API listens on |
| `OPENAI_API_KEY` | backend | OpenAI key (required) |
| `OPENAI_MODEL` | backend | optional, defaults to `gpt-3.5-turbo` |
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

Backend (needs Google Chrome installed):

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

## Tests

```bash
dotnet test src/server/LinkedInUtils.sln
```

The Selenium path needs a real browser and LinkedIn, so it is checked manually. The frontend has no
test suite.

## Telemetry

```powershell
./scripts/otel-dashboard.ps1     # dashboard UI at http://localhost:18888
```

Telemetry is off until an endpoint is set. For `dotnet run` set `OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:18889`;
for Docker set `DOCKER_OTEL_EXPORTER_OTLP_ENDPOINT=http://host.docker.internal:18889` and recreate the
backend (`docker compose up -d backend`). See [docs/opentelemetry.md](docs/opentelemetry.md).
