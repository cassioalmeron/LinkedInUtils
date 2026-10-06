# OpenTelemetry on the Api

`LinkedInUtils.Api` exports **traces, metrics and logs** over OTLP. The local backend is the
**Aspire Dashboard**, running in a container. The setup is the same as in FlowingDefault.

## How to use

```powershell
./scripts/otel-dashboard.ps1     # starts (or reuses) the dashboard: UI :18888, OTLP :18889
dotnet run --project src/server/LinkedInUtils.Api
```

Open <http://localhost:18888> and browse *Traces*, *Metrics* and *Structured logs*.

The script **looks before it creates**: if the machine already has a container from the Aspire
Dashboard image, no matter who started it (FlowingDefault's copy of the script included), it only
prints the endpoints.

| Command | Effect |
|---------|--------|
| `./scripts/otel-dashboard.ps1` | reuses an existing dashboard, or creates `otel-dashboard` |
| `./scripts/otel-dashboard.ps1 -Force` | creates a dedicated one even when another is running |
| `./scripts/otel-dashboard.ps1 -Remove` | removes **only** the container created by the script |

## Configuration

| Variable | Where | Value | Role |
|----------|-------|-------|------|
| `OTEL_EXPORTER_OTLP_ENDPOINT` | root `.env` (`dotnet run`) | `http://localhost:18889` | **empty/missing = telemetry off** |
| `DOCKER_OTEL_EXPORTER_OTLP_ENDPOINT` | root `.env` (`docker compose`) | `http://host.docker.internal:18889` | becomes `OTEL_EXPORTER_OTLP_ENDPOINT` inside the container; empty = off |
| `OTEL_EXPORTER_OTLP_PROTOCOL` | both | `grpc` | exporter protocol |

Docker needs its own variable because `localhost` inside the container is the container itself.
`docker-compose.yml` maps `host.docker.internal` to the host gateway, so it also works outside
Docker Desktop.

Without an endpoint, `UseOtlpExporter()` is not called: the Api runs exactly as before, with no
endless OTLP retry against a dashboard that does not exist.

The service name and version come from `ConfigureResource` in
[Telemetry.cs](../src/server/LinkedInUtils.Api/Telemetry.cs), not from `OTEL_SERVICE_NAME`:
`service.name=linkedinutils-api`, `service.version` and `deployment.environment`.

## What is instrumented

- **Traces:** incoming requests (ASP.NET Core) and outgoing `HttpClient` calls. That covers the
  OpenAI call under `POST /comments` and the ChromeDriver commands Selenium sends under
  `POST /content` (navigate, find element, quit).
- **Metrics:** `http.server.request.duration`, `aspnetcore.*` and `kestrel.*` counters, HttpClient
  metrics.
- **Logs:** `ILogger` output reaches the dashboard because `UseSerilog` runs with
  `writeToProviders: true`. The default console provider is cleared, so the console shows each line
  once (from Serilog). The log files under `logs/` are unchanged.

Requests to `/swagger*` and `/favicon.ico` are filtered out. Request bodies are not recorded, so
post text and prompts do not leave the app through traces.

## Out of scope

Manual spans, domain metrics, frontend telemetry, `src/server/legacy/`, and any persistent backend
(Prometheus/Grafana/Jaeger).
