# Plan: OpenTelemetry on the Api, viewed in the Aspire Dashboard

**Date:** 05/10/2026
**Status:** Implemented (06/10/2026)

## Objective

Make `LinkedInUtils.Api` export traces, metrics and logs over OTLP to a local Aspire Dashboard,
using the same setup as the reference project `C:\Temp\GitHub\FlowingDefault`
(`Telemetry.cs`, `scripts/otel-dashboard.ps1`, `docs/opentelemetry.md`).

Concrete gains:

- See each `/comments` request with its outgoing call to `api.openai.com` and how long the call took.
- See each `/content` request with the ChromeDriver calls Selenium makes (navigate, find element,
  quit), which is where the 10 s waits and failures happen.
- Structured logs (`ILogger`/Serilog) searchable in the dashboard next to the traces.
- Telemetry is **off when `OTEL_EXPORTER_OTLP_ENDPOINT` is empty**, so nothing changes for anyone
  who does not run the dashboard.

## Current State

- No OpenTelemetry anywhere in `src/server` (the plan 001 left it out of scope).
- [Program.cs](../../src/server/LinkedInUtils.Api/Program.cs) calls
  `builder.Host.UseSerilog(..., preserveStaticLogger: true)` **without** `writeToProviders`, so
  `ILogger` output goes only to Serilog (console + file sinks). An OTLP log exporter would receive
  nothing.
- Env vars come from the repo-root `.env` (DotNetEnv `TraversePath`) for `dotnet run`, and from
  `docker-compose.yml` `environment:` in Docker.
- FlowingDefault's [Telemetry.cs](../../../FlowingDefault/src/server/FlowingDefault.Api/Telemetry.cs)
  is an `AddApiTelemetry(this WebApplicationBuilder)` extension: resource (`service.name`,
  `service.version`, `deployment.environment`), ASP.NET Core + HttpClient + EF Core tracing,
  ASP.NET Core + HttpClient metrics, `/swagger*` and `/favicon.ico` filtered, and
  `UseOtlpExporter()` only when `OTEL_EXPORTER_OTLP_ENDPOINT` is set.

## Proposal

| FlowingDefault | LinkedInUtils |
|---|---|
| `FlowingDefault.Api/Telemetry.cs` | `LinkedInUtils.Api/Telemetry.cs`, same shape; `SERVICE_NAME = "linkedinutils-api"`; no EF Core instrumentation and no `database.provider` attribute |
| OpenTelemetry packages in `FlowingDefault.Api.csproj` | Same packages minus `OpenTelemetry.Instrumentation.EntityFrameworkCore` |
| `builder.AddApiTelemetry()` in `Program.cs` | Same |
| `UseSerilog(..., writeToProviders: true)` | Same, plus `builder.Logging.ClearProviders()` so the default console provider does not duplicate the Serilog console sink |
| `scripts/otel-dashboard.ps1` | Copied as is (reuses any running Aspire Dashboard; UI `:18888`, OTLP `:18889`) |
| `docs/opentelemetry.md` (Portuguese) | `docs/opentelemetry.md` in English, adapted |

Environment:

| Variable | `dotnet run` (root `.env`) | Docker (`docker-compose.yml`) |
|---|---|---|
| `OTEL_EXPORTER_OTLP_ENDPOINT` | `http://localhost:18889` | from `DOCKER_OTEL_EXPORTER_OTLP_ENDPOINT`, e.g. `http://host.docker.internal:18889` |
| `OTEL_EXPORTER_OTLP_PROTOCOL` | `grpc` | `grpc` |

Empty or missing endpoint = telemetry off, in both cases.

## Design Decisions

### 1. Copy FlowingDefault's `Telemetry.cs` instead of designing a new setup

Same file, same extension method, same env-var switch, so both projects behave the same and the
dashboard script can be shared.

*Alternative considered and rejected:* a .NET Aspire AppHost + ServiceDefaults project — a much
larger change (new projects, orchestration replacing docker compose) for the same dashboard view.

### 2. Docker uses its own endpoint variable

Inside the container `localhost:18889` is the container itself, so the root `.env` value used by
`dotnet run` cannot be reused. Compose maps `OTEL_EXPORTER_OTLP_ENDPOINT` from a separate
`DOCKER_OTEL_EXPORTER_OTLP_ENDPOINT` (default empty = off) and adds
`extra_hosts: host.docker.internal:host-gateway` so the address also resolves outside Docker
Desktop.

*Alternative considered and rejected:* adding the Aspire Dashboard as a compose service — it would
bypass `otel-dashboard.ps1`, which reuses one dashboard across projects (FlowingDefault and this
one would otherwise fight over ports 18888/18889).

### 3. Keep the ChromeDriver HTTP spans

Selenium's .NET client sends its commands to ChromeDriver through `HttpClient`, so
`AddHttpClientInstrumentation()` records each one as a child span of `POST /content`. They are a
handful per request and show exactly where the time goes, so they are kept unfiltered.

*Alternative considered and rejected:* filtering loopback requests — hides the most useful part of
the `/content` trace.

### 4. Logs reach the dashboard through `writeToProviders: true`

Same as FlowingDefault. `ClearProviders()` removes the default ASP.NET console logger first, so the
console still shows each line once (from the Serilog console sink).

*Alternative considered and rejected:* a Serilog OTLP sink (`Serilog.Sinks.OpenTelemetry`) — a
second logging path that FlowingDefault does not use.

## Phases

C# work follows the `Flowing-CSharp` skill conventions. No phase leaves the build broken.

### Phase 1 — Telemetry in the Api

- `src/server/LinkedInUtils.Api/LinkedInUtils.Api.csproj`: add `OpenTelemetry.Extensions.Hosting`,
  `OpenTelemetry.Exporter.OpenTelemetryProtocol`, `OpenTelemetry.Instrumentation.AspNetCore`,
  `OpenTelemetry.Instrumentation.Http` (same versions as FlowingDefault, 1.17.0).
- New `src/server/LinkedInUtils.Api/Telemetry.cs` (decision 1).
- `Program.cs`: `builder.Logging.ClearProviders()`, `writeToProviders: true`,
  `builder.AddApiTelemetry()`.

**Acceptance:** `dotnet build src/server/LinkedInUtils.sln` has 0 errors and `dotnet test` passes;
with `OTEL_EXPORTER_OTLP_ENDPOINT` empty the app starts and the console shows each log line once;
with the dashboard running and the endpoint set, `http://localhost:18888` lists the
`linkedinutils-api` resource with traces for `GET /health`.

### Phase 2 — Dashboard script, configuration and docs

- Copy `scripts/otel-dashboard.ps1` from FlowingDefault unchanged.
- Root `.env.example`: add `OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:18889`,
  `OTEL_EXPORTER_OTLP_PROTOCOL=grpc`, `DOCKER_OTEL_EXPORTER_OTLP_ENDPOINT=` with a comment showing
  `http://host.docker.internal:18889`.
- `docker-compose.yml` backend: `OTEL_EXPORTER_OTLP_ENDPOINT=${DOCKER_OTEL_EXPORTER_OTLP_ENDPOINT:-}`,
  `OTEL_EXPORTER_OTLP_PROTOCOL=${OTEL_EXPORTER_OTLP_PROTOCOL:-grpc}`,
  `extra_hosts: ["host.docker.internal:host-gateway"]`.
- New `docs/opentelemetry.md` (English): how to start the dashboard, the variables, what is
  instrumented. Link it from `src/server/README.md`.

**Acceptance:** `./scripts/otel-dashboard.ps1` starts or reuses the dashboard; `docker compose up
--build -d` with `DOCKER_OTEL_EXPORTER_OTLP_ENDPOINT=http://host.docker.internal:18889` shows a
`POST /comments` trace with a child `POST` span to `api.openai.com`, and a `POST /content` trace with
ChromeDriver child spans, in the dashboard; with the variable empty the backend is still `healthy`.

## Affected Files

**Api:** `LinkedInUtils.Api.csproj`, `Telemetry.cs` (new), `Program.cs`
**Root:** `docker-compose.yml`, `.env.example`, `scripts/otel-dashboard.ps1` (new),
`docs/opentelemetry.md` (new)
**Server docs:** `src/server/README.md`

## Risks

- **Prompts and post text in traces** — HttpClient instrumentation records URLs and status codes,
  not request bodies, so prompt text and the OpenAI key header are not exported. Logs are exported,
  and today they log text length and tone, not the text itself.
- **`host.docker.internal` on Linux servers** — handled by `extra_hosts: host-gateway`; if the
  dashboard is not running the exporter just retries in the background, and only when the
  endpoint is set.

## Out of Scope

- .NET Aspire AppHost / ServiceDefaults.
- Manual spans or custom metrics (e.g. a span around the Selenium wait).
- Telemetry for the frontend or for `src/server/legacy/`.
- Any persistent backend (Prometheus, Grafana, Jaeger).

## Execution Log

### Phase 1 — Telemetry in the Api — Done (05/10/2026)
- Done by: Flowing-csharpBackendDeveloper
- Acceptance: build 0 errors / `dotnet test` 7 passed → passed; app starts with an empty endpoint → passed;
  console shows each line once → passed (verified in Docker with real `GET /health` requests);
  dashboard lists `linkedinutils-api` with `GET /health` traces → passed (manual, confirmed by the
  user on 06/10/2026).
- Deviations: `using LinkedInUtils.Api;` added to `Program.cs` (top-level statements need it for `AddApiTelemetry`).
- Pending: none.

### Phase 2 — Dashboard script, configuration and docs — Done (06/10/2026)
- Done by: orchestrator
- Acceptance: `./scripts/otel-dashboard.ps1` → passed (reused the running `otel-dashboard` container);
  `docker compose up --build -d` with `DOCKER_OTEL_EXPORTER_OTLP_ENDPOINT=http://host.docker.internal:18889`
  → container healthy, endpoint present inside the container, no exporter errors in the logs;
  `POST /comments` / `POST /content` traces in the dashboard → passed (manual, confirmed by the user);
  backend healthy with the variable empty → covered by the Phase 1 run with an empty endpoint.
- Deviations: root `.env.example` updated by the user (the orchestrator has no permission to edit it).
  The first Docker run sent nothing because `DOCKER_OTEL_EXPORTER_OTLP_ENDPOINT` was empty in `.env`
  (empty = off by design); setting it to `http://host.docker.internal:18889` fixed it. Routes later moved
  under `/api` (compliance fix), so traces now show `/api/...` paths.
- Pending: none.
