# Plan: Convert the Python backend to C# / ASP.NET Core

**Date:** 05/10/2026
**Status:** Implemented (05/10/2026)

## Objective

Replace the FastAPI backend in `Backend/` with an ASP.NET Core (.NET 10) backend that follows the
structure and conventions of the reference project `C:\Temp\GitHub\FlowingDefault`, while keeping
the HTTP contract the React frontend already uses. The frontend code must not need any change.

The repository layout is normalized to FlowingDefault's at the same time (decided with the user):
the C# backend lives in `src/server/`, the current Python backend is kept untouched in
`src/server/legacy/`, and the frontend moves from `Frontend/` to `src/web/`.

Concrete gains:

- One stack across the user's projects (same layout, logging, env loading, test style as
  FlowingDefault).
- Typed request/response DTOs and model validation instead of `request.json().get(...)`.
- Structured logging with Serilog (rolling files, stack traces via `{Exception}`) instead of the
  hand-written `logger.py`.
- A unit-testable comment/prompt layer — the Python backend has no tests.f

## Current State

`Backend/` is a Python 3.11 / FastAPI app run with uvicorn:

| File | Responsibility |
|---|---|
| `api.py` | FastAPI app, CORS allow-all, 3 endpoints |
| `openairequest.py` | OpenAI chat completion (`gpt-3.5-turbo`), system + user prompt |
| `crowler.py` | Selenium Chrome driver; opens a LinkedIn post URL, waits up to 10 s for the element with class `break-words`, returns its text |
| `logger.py` | Hand-made file logger → `logs/logs.log` + console |
| `main.py` | Entry point; reads `API_PORT`; also `install/start/stop/uninstall` CLI actions |
| `service_manager.py` | Writes/controls a systemd unit for running the Python script as a Linux service |
| `Dockerfile` | `python:3.11-slim` + `google-chrome-stable`, healthcheck via `curl /health` |

HTTP contract consumed by [CommentsService.ts](../../Frontend/src/services/CommentsService.ts):

| Method | Route | Request body | Success response | Error |
|---|---|---|---|---|
| GET | `/health` | — | `{ "message": "OK" }` | — |
| POST | `/comments` | `{ text, tone, observations }` | `{ "comment": string }` | 500 `{ "detail": msg }` |
| POST | `/content` | `{ url }` | `{ "content": string }` | 500 `{ "detail": msg }` |

The frontend reads only `response.data.comment` / `response.data.content`; error bodies are not
parsed.

Environment variables: `API_PORT`, `OPENAI_API_KEY`, `CHROME_DRIVER_PATH` (actually used as the
Chrome **binary** location, and it is also the switch that turns on headless/server flags),
`SERVICE_NAME`, `SERVICE_DESCRIPTION` (systemd only). `docker-compose.yml` passes all of them and
mounts the `backend-logs` volume at `/app/logs`.

## Proposal

Target repository layout, identical to FlowingDefault since its commit `c089edb`
("moving Backend to src/server and Frontend to src/web"):

```
docs/plans/
src/
  server/        C# backend (new)
    legacy/      Python backend (moved from Backend/, contents unchanged)
  web/           React frontend (moved from Frontend/, contents unchanged)
.env.example     single env file for local runs and docker compose
docker-compose.yml
```

New solution inside `src/server/`, mirroring FlowingDefault (minus the parts that do not exist
here: no database, no auth, no Console migrations host):

```
src/server/
  LinkedInUtils.sln
  LinkedInUtils.Api/            ASP.NET Core Web API (net10.0)
    Controllers/HealthController.cs
    Controllers/CommentsController.cs
    Controllers/ContentController.cs
    DTOs/ (CommentRequestDto, CommentResponseDto, ContentRequestDto, ContentResponseDto)
    Middleware/RequestLoggingMiddleware.cs   (copied from FlowingDefault)
    Program.cs
  LinkedInUtils.Core/           Class library (net10.0)
    Services/CommentService.cs               (← openairequest.py)
    Services/LinkedInContentService.cs       (← crowler.py)
    Services/ServiceCollectionExtensions.cs  (AddInfrastructuralServices, same reflection scan)
    LinkedInUtilsException.cs                (like FlowingDefaultException)
  LinkedInUtils.Tests/          MSTest project
    Core/Services/CommentServiceTest.cs
  Dockerfile                    (multi-stage .NET + Chrome)
  .dockerignore                 (excludes legacy/, bin/, obj/)
  legacy/                       Python backend, as it is today (api.py, crowler.py, ..., its own
                                Dockerfile and .env)
```

Python → C# mapping:

| Python | C# |
|---|---|
| `api.py` endpoints | `HealthController`, `CommentsController`, `ContentController` (`[ApiController]`, `[Route("[controller]")]` → `/health`, `/comments`, `/content`) |
| `openairequest.request_openai` | `CommentService.Generate(text, tone, observations)` using the official `OpenAI` NuGet (`ChatClient`) |
| `openairequest.get_user_prompt` | `CommentService.BuildUserPrompt(...)` (public static, unit-tested) |
| `crowler.get_driver` / `get_content` | `LinkedInContentService.GetContent(url)` using `Selenium.WebDriver`, `WebDriverWait` + `By.ClassName("break-words")`, driver disposed in `finally` |
| `logger.py` | Serilog (`Serilog.AspNetCore`, file + console sinks) |
| `load_dotenv()` | `DotNetEnv.Env.TraversePath().Load()` (walks up from `src/server/LinkedInUtils.Api` and finds the root `.env`, the same file docker compose reads) |
| `uvicorn.run(host="0.0.0.0", port=API_PORT)` | `builder.WebHost.UseUrls($"http://0.0.0.0:{API_PORT}")` |
| CORS allow-all | `AddCors` "AllowAll" policy, as in FlowingDefault |
| `HTTPException(500, detail=...)` | controller `catch` → `StatusCode(500, new { detail = ex.Message })` |
| `main.py install/start/...` + `service_manager.py` | Not ported; stays available in `legacy/` (see decision 6) |

Controllers follow the FlowingDefault style (constructor-injected `ILogger<T>` + service,
try/catch returning `StatusCode(500, ...)`), e.g.:

```csharp
[HttpPost]
public async Task<ActionResult<CommentResponseDto>> Generate([FromBody] CommentRequestDto request)
```

ASP.NET Core's default camelCase JSON keeps the keys `comment`, `content`, `message`, `detail`
identical to today.

## Design Decisions

### 1. Keep the HTTP contract byte-compatible

Same routes, same JSON keys, same 500 + `{ detail }` on failure. The frontend stays untouched and
the backend can be swapped in Docker without coordinating a frontend release.

*Alternative considered and rejected:* adopting a new error shape (`ProblemDetails`) — no consumer
benefits from it today.

### 2. Projects: Api + Core + Tests, no Console

Same split as FlowingDefault so business logic (OpenAI, Selenium) lives in Core and is testable
without the web host. FlowingDefault's Console project exists only to host EF migrations; there is
no database here.

*Alternative considered and rejected:* a single minimal-API project — diverges from the reference
and mixes HTTP with logic.

### 3. OpenAI via the official `OpenAI` NuGet package, model kept as `gpt-3.5-turbo`

Same provider and model as today, so comment quality does not change during the migration. The
model name moves to an optional `OPENAI_MODEL` env var defaulting to `gpt-3.5-turbo`, so it can be
upgraded later without a code change.

*Alternative considered and rejected:* switching model/provider in the same change — mixes a port
with a behaviour change and makes regressions hard to attribute.

### 4. Selenium via `Selenium.WebDriver`, preserving the current Chrome option logic

Selenium Manager (bundled since 4.6, also in .NET) still downloads the matching ChromeDriver, so
the Docker image only needs `google-chrome-stable`, as today. `CHROME_DRIVER_PATH` keeps its current
meaning (Chrome binary location + enables headless/server flags) for parity.

*Alternative considered and rejected:* Playwright for .NET — a larger change (different browser
download, different API) with no current need.

### 5. Logging: Serilog, writing to `logs/` under the app directory

Copy FlowingDefault's Serilog setup (`Filter.ByExcluding("StartsWith(SourceContext, 'Microsoft.')")`,
daily rolling, 7 files, same output template) and `RequestLoggingMiddleware`, but write to
`<ContentRoot>/logs/log-.log` instead of `%LocalAppData%`, so the existing `backend-logs` volume at
`/app/logs` keeps working. Add a console sink so `docker logs` still shows output (the Python
logger printed to stdout too).

*Alternative considered and rejected:* FlowingDefault's `%LocalAppData%/FlowingDefault/Logs` path —
inside the container that resolves to a non-mounted home folder and logs would be lost on restart.

### 6. Do not port the systemd service manager

`main.py install|start|stop|uninstall` and `service_manager.py` existed to run the Python script as
a Linux service. Since commit `7367c4d` the app is deployed with Docker Compose
(`restart: unless-stopped`), which covers that need. The Python version remains usable from
`src/server/legacy/` as a reference for a while (decided with the user).

*Alternative considered and rejected:* porting it to C# or adding `UseSystemd()` + a sample unit
file — only worth it if a non-Docker Linux deployment is still in use.

### 7. Tests with MSTest, like the reference project (decided with the user)

FlowingDefault uses MSTest (`MSTest.TestFramework`), so the new test project does too. Test method
names follow the `Flowing-CSharp-Testing` naming convention (class name as prefix).
Scope: `CommentService.BuildUserPrompt` and request DTO validation. The Selenium path depends on a
real browser and LinkedIn, so it is verified manually (Phase 3), not in unit tests.

*Alternative considered and rejected:* xUnit (the global default preference) — the reference
project takes precedence for consistency between the two codebases.

### 8. Add input validation (decided with the user)

`text` (comments) and `url` (content) become `[Required]`; `[ApiController]` returns 400
automatically. Today a missing `text` crashes inside the prompt builder and returns 500. `tone`
and `observations` stay optional (the frontend sends `observations || ''`).

*Alternative considered and rejected:* no validation for strict parity — a 500 for a client error
is a bug, not behaviour worth preserving.

### 9. `src/server` + `src/web` layout, Python kept in `src/server/legacy` (decided with the user)

Same layout as FlowingDefault, so both repositories read the same way. The Python backend is
moved, not deleted: it stays as a working reference while the C# port is validated and as a
fallback (it keeps its own `Dockerfile` and `.env.example`). The moves use `git mv` so history follows the
files, as FlowingDefault's reorganization commit (`c089edb`) did.

The env file is consolidated at the root: the C# backend reads the root `.env` (decision on
`TraversePath` above), which docker compose already uses. The Python code in `legacy/` also finds
the root `.env`, because `load_dotenv()` searches parent folders.

*Alternative considered and rejected:* deleting the Python code at the end of the migration (the
original version of this plan) — the user wants to keep it in the repository.

## Phases

All C# work follows the `Flowing-CSharp` skill conventions (and `Flowing-Docker-Setup` for the
Dockerfile). The Python backend keeps serving docker compose until Phase 4, so no phase leaves the
app broken.

### Phase 0 — Folder restructure (moves only, no content changes)

- `git mv Frontend src/web` (moves untracked `.env` and `node_modules` with the folder).
- `git mv Backend src/server/legacy`.
- `docker-compose.yml`: backend `context: ./src/server/legacy`, frontend `context: ./src/web`.
- Commit separately from any code change, so the rename shows as pure renames.

**Acceptance:** `git show --stat HEAD` lists only renames plus `docker-compose.yml`; `Backend/` and
`Frontend/` no longer exist; `docker compose up --build` still brings both containers to `healthy`
with the Python backend; `yarn build` in `src/web` succeeds.

### Phase 1 — Solution skeleton and host

- Create `src/server/LinkedInUtils.sln` with `LinkedInUtils.Api`, `LinkedInUtils.Core`,
  `LinkedInUtils.Tests` (all `net10.0`, `Nullable` and `ImplicitUsings` enabled).
- `Program.cs`: DotNetEnv, Serilog (decision 5), CORS "AllowAll", controllers, Swagger in
  Development, `RequestLoggingMiddleware`, `UseUrls` from `API_PORT`. No `UseHttpsRedirection`
  (the container serves plain HTTP).
- `HealthController` → `{ message: "OK" }`.
- Add `src/server/.gitignore` for `bin/`, `obj/`, `.vs/`, `TestResults/`, `logs/`.
- Add the C# variables to the root `.env.example` (`API_PORT`, `OPENAI_API_KEY`, `OPENAI_MODEL`,
  `CHROME_DRIVER_PATH`).

**Acceptance:** `dotnet build src/server/LinkedInUtils.sln` succeeds with 0 errors; with `API_PORT=8000`
in the root `.env`, `dotnet run --project src/server/LinkedInUtils.Api` serves
`curl http://localhost:8000/health` → `{"message":"OK"}`; `src/server/LinkedInUtils.Api/logs/log-<date>.log`
contains the request log line.

### Phase 2 — Comments endpoint (OpenAI)

- `CommentService` in Core with `BuildUserPrompt` (exact same prompt text as `get_user_prompt`) and
  `Generate` (system prompt copied verbatim from `openairequest.py`).
- `OPENAI_API_KEY` required at startup (fail fast with a clear message); `OPENAI_MODEL` optional.
- DTOs + `CommentsController` (`POST /comments`).
- `CommentServiceTest`: prompt contains text/tone/observations in the right tags; validation
  rejects a missing `text`.

**Acceptance:** `dotnet test src/server/LinkedInUtils.sln` passes; `POST /comments` with a sample post
returns 200 and a non-empty `comment`; `POST /comments` with `{}` returns 400.

### Phase 3 — Content endpoint (Selenium)

- `LinkedInContentService.GetContent(url)` with the same Chrome arguments, 10 s wait on
  `break-words`, driver always quit; timeout/not-found throws `LinkedInUtilsException`
  ("Content not found on page: ...").
- `ContentController` (`POST /content`).

**Acceptance:** run locally on Windows (no `CHROME_DRIVER_PATH`): `POST /content` with a public
LinkedIn post URL returns 200 and the post text; with an invalid URL returns 500 with a `detail`
field; no `chrome`/`chromedriver` processes left running afterwards.

### Phase 4 — Switch docker compose to the C# backend

- New `src/server/Dockerfile`: `mcr.microsoft.com/dotnet/sdk:10.0` build stage →
  `mcr.microsoft.com/dotnet/aspnet:10.0` runtime with `curl` + `google-chrome-stable`, same
  `API_PORT` arg and `HEALTHCHECK`, `WORKDIR /app` so logs land in `/app/logs`.
- New `src/server/.dockerignore` (`legacy/`, `bin/`, `obj/`, `.vs/`, `TestResults/`, `logs/`).
- `docker-compose.yml`: backend `context: ./src/server`; remove `SERVICE_NAME` /
  `SERVICE_DESCRIPTION`; add optional `OPENAI_MODEL`.
- Root `.env.example`: remove the systemd variables (they stay documented in
  `src/server/legacy/.env.example`).
- Add `src/server/README.md` (run, test, env vars, and a note that `legacy/` holds the previous
  Python backend).

**Acceptance:** `docker compose up --build` brings both containers to `healthy` and
`docker compose exec backend ls /app` shows `LinkedInUtils.Api.dll` (no `.py` files); the frontend at
`FRONTEND_PORT` loads a post by URL and generates a comment end to end; `src/server/legacy/` is
byte-identical to what Phase 0 moved (`git diff <phase-0-commit> -- src/server/legacy` is empty).

## Affected Files

**Moved (Phase 0, unchanged content):** `Backend/**` → `src/server/legacy/**`,
`Frontend/**` → `src/web/**`
**src/server (new):** `LinkedInUtils.sln`, `LinkedInUtils.Api/**`, `LinkedInUtils.Core/**`,
`LinkedInUtils.Tests/**`, `Dockerfile`, `.dockerignore`, `.gitignore`, `README.md`
**Root:** `docker-compose.yml`, `.env.example`
**src/web:** none beyond the move
**src/server/legacy:** none beyond the move

## Risks

- **.NET 10 runtime image is Ubuntu-based** (Python image was Debian) — the Google Chrome apt repo
  supports both; verify in Phase 4 and pin the base tag if needed.
- **Selenium Manager downloads ChromeDriver at runtime** — same as today; needs outbound network
  from the container. If that becomes a problem, install a matching `chromedriver` in the image.
- **LinkedIn markup changes (`break-words`)** — already a risk today; the port does not change it,
  and the class name stays in a single constant.
- **`CHROME_DRIVER_PATH` naming is misleading** (it is the Chrome binary, and it also toggles
  headless mode) — kept for parity; renaming is out of scope.

## Out of Scope

- Frontend code changes (only the folder move).
- Changing, maintaining or deleting the Python code in `src/server/legacy/`.
- Authentication, database, or EF Core (FlowingDefault has them; this app does not need them).
- OpenTelemetry (`Telemetry.cs` in FlowingDefault) — can be added later by copying it.
- Changing the OpenAI model or prompt wording.
- Renaming `CHROME_DRIVER_PATH` or reworking the crawler strategy.
- Running as a systemd service (decision 6) — the Python version in `legacy/` remains the reference.
