# Plan: Move the OpenAI prompts to Postgres, editable from the frontend

**Date:** 06/10/2026
**Status:** Implemented (06/10/2026)

## Objective

The two prompts `CommentService` sends to OpenAI (system and user) are hard-coded C# strings today.
Move them to a Postgres table so they can be viewed and edited from a new screen in the frontend,
without a code change or a redeploy.

Concrete gains:

- Tune the comment style (wording, rules, language instructions) from the browser and see the effect
  on the next `/comments` call.
- The app gets a database, set up the same way as FlowingDefault (EF Core, migrations applied at
  startup), ready for future tables.

The user first asked for a request log (input, output, translation, tokens, cost); that was for
another project and is **not** part of this plan (decided with the user).

## Current State

- [CommentService.cs](../../src/server/LinkedInUtils.Core/Services/CommentService.cs): a static
  `SystemPrompt` string and `public static string BuildUserPrompt(text, tone, observations)` with
  the template inlined as an interpolated raw string. The constructor reads `OPENAI_API_KEY` /
  `OPENAI_MODEL` and builds a `ChatClient`.
- [CommentServiceTest.cs](../../src/server/LinkedInUtils.Tests/Core/Services/CommentServiceTest.cs):
  3 tests on `BuildUserPrompt`, one of them compares it to the legacy Python prompt exactly.
- No database, no EF Core in `src/server`.
- Frontend: a single page in [App.tsx](../../src/web/src/App.tsx) (inline styles, no router); API
  calls in `src/services/CommentsService.ts` via the axios instance in `src/services/Api.ts`.
- Reference implementation (FlowingDefault, `src/server`): `FlowingDefaultDbContext` with
  `ApplyConfigurationsFromAssembly`, `EntityBase` (record with `Id`), one `IEntityTypeConfiguration`
  per entity calling `ToTable("<Singular>")`, `DtoBase` + `CopyTo` extension, services that take the
  DbContext, `LabelController` CRUD, `Database.Migrate()` + seed at startup
  (`EnsureDatabaseAndAdminUser`), `CONNECTION_STRING` env var, EF InMemory in tests via
  `TestDbContext`. Its frontend uses `react-router-dom` with a `Pages/<Name>/` folder per screen;
  the project rule `.claude/references/REACT-REFERENCE.md` makes **HashRouter mandatory**.

## Proposal

### Data model

```mermaid
erDiagram
    PROMPT {
        int Id PK "identity"
        string Code UK "comment-system | comment-user (max 50)"
        string Name "display name (max 100)"
        text Content "prompt text; the user prompt holds {text} {tone} {observations}"
    }
```

Table `Prompt` (singular, surrogate `Id`, natural `Code` as a unique key — `Flowing-Database-Design`).
Rows are found by `Code`, never by a fixed `Id`.

### Placeholders

The user prompt is a template. `CommentService.BuildUserPrompt(template, text, tone, observations)`
replaces `{text}`, `{tone}` and `{observations}` (plain `string.Replace`, null → empty, as today).
The seeded content is the current text with the three placeholders, so the rendered prompt stays
byte-identical to today's.

### Backend shape

| Piece | Where |
|---|---|
| `LinkedInUtilsDbContext` (`DbSet<Prompt> Prompts`, `ApplyConfigurationsFromAssembly`, `EnsureDatabaseAndSeed()`) | `LinkedInUtils.Core/LinkedInUtilsDbContext.cs` |
| `EntityBase`, `Prompt` | `LinkedInUtils.Core/Models/` |
| `PromptConfiguration` (`ToTable("Prompt")`, unique `Code`, lengths, required) | `LinkedInUtils.Core/Configurations/` |
| `PromptCodes` (`COMMENT_SYSTEM = "comment-system"`, `COMMENT_USER = "comment-user"`) + seed text | `LinkedInUtils.Core/Prompts/` |
| `DtoBase`, `PromptDto` (`Id`, `Code`, `Name`, `Content`) and the `CopyTo` extension | `LinkedInUtils.Core/Dtos/`, `Extensions/` (copied from FlowingDefault) |
| `PromptService`: `GetAll()`, `GetById(id)`, `GetContentByCode(code)`, `Update(PromptDto)` | `LinkedInUtils.Core/Services/` |
| Design-time factory for `dotnet ef` (reads `CONNECTION_STRING`) | `LinkedInUtils.Core/LinkedInUtilsDbContextFactory.cs` |
| Initial migration | `LinkedInUtils.Core/Migrations/` |
| `PromptsController`: `GET /prompts`, `GET /prompts/{id}`, `PUT /prompts/{id}` | `LinkedInUtils.Api/Controllers/` |

### Frontend shape

| Piece | Where |
|---|---|
| `react-router-dom` with `HashRouter`, a small top nav: *Comment* / *Prompts* | `src/App.tsx` |
| Current page moved unchanged | `src/Pages/Home/index.tsx` |
| List of prompts (name, code) → edit form (name read-only, content textarea, Save) with toasts | `src/Pages/Prompts/index.tsx` (+ `styles.css`) |
| `getPrompts()`, `getPrompt(id)`, `updatePrompt(id, dto)` | `src/services/PromptsService.ts` |

### Configuration

A single variable, used as is by `dotnet run` and passed through by compose:

| Variable | Value |
|---|---|
| `CONNECTION_STRING` | `Host=host.docker.internal;Port=5432;Database=linkedinutils;Username=...;Password=...` — `host.docker.internal` resolves both on the Windows host (Docker Desktop adds it to the hosts file) and inside the container (`extra_hosts: host-gateway`) |

## Design Decisions

### 1. Postgres only (decided with the user)

`Npgsql.EntityFrameworkCore.PostgreSQL`, one provider, one set of migrations.

*Alternative considered and rejected:* FlowingDefault's dual SQLite/Postgres setup
(`DATABASE_PROVIDER` + `MigrationProviderTypes` strategy) — only needed when one migration set must
run on two engines; here a Postgres server is already available locally.

### 2. Edit-only API and screen; no create or delete (API + screen decided with the user)

`CommentService` uses exactly two codes. Creating a prompt with another code would have no effect,
and deleting one would break `/comments`. So the API exposes list, get and update; `Code` is not
editable.

*Alternative considered and rejected:* full CRUD like `LabelController` — exposes operations that
can only break the app.

### 3. Update validation

`Name` and `Content` are required. The `comment-user` content must contain `{text}`, otherwise the
post would never reach OpenAI; violating it throws `LinkedInUtilsException` → 400 with the message.
`{tone}` and `{observations}` stay optional (someone may deliberately drop them).

### 4. Seed by code at startup, not with `HasData`

`EnsureDatabaseAndSeed()` runs `Database.Migrate()` and inserts each missing code with today's
text. Existing rows are never overwritten, so edits survive restarts and deploys. Same idea as
FlowingDefault's `EnsureDatabaseAndAdminUser`, and it follows the database convention that reference
data is matched by its unique code, not by a fixed `Id`.

*Alternative considered and rejected:* `HasData` in the configuration — needs fixed `Id` values and
puts the prompt text into the migration, so a later text change would mean a new migration.

### 5. Read the prompts on every `/comments` call, no cache

Two indexed single-row reads next to a multi-second OpenAI call cost nothing, and an edit takes
effect immediately with no invalidation logic.

*Alternative considered and rejected:* `IMemoryCache` with invalidation on update — extra code for
no measurable gain.

### 6. Design-time factory instead of a Console project

`dotnet ef migrations add` runs with `--project LinkedInUtils.Core --startup-project LinkedInUtils.Core`
through an `IDesignTimeDbContextFactory` reading `CONNECTION_STRING` (falls back to a local
default; generating a migration does not need the database to be up).

*Alternative considered and rejected:* FlowingDefault's `FlowingDefault.Console` project — it exists
only to host the EF tools; a factory does the same without another project. (The Api cannot be the
startup project: its `Program.cs` fails fast without `API_PORT` / `OPENAI_API_KEY`.)

### 7. Use the existing shared Postgres container (decided with the user)

The machine already runs a shared `postgres` container (port 5432, used by other projects), so
compose does **not** add a Postgres service. The backend gets only `CONNECTION_STRING` from `.env`
(required, `:?` in compose). `Database.Migrate()` creates the `linkedinutils` database on first run
if the user in the connection string is allowed to.

*Alternative considered and rejected:* a dedicated `postgres:17-alpine` service with its own volume
and `POSTGRES_*` variables (the first version of this decision) — duplicates a server that already
exists and needs five variables instead of one.

### 8. Frontend routing with `HashRouter`

Required by the project's React reference. The existing page moves to `Pages/Home` **without
changes** (inline styles included); restyling it is out of scope.

### 9. Tests with EF InMemory, like FlowingDefault

A `TestDbContext` using `UseInMemoryDatabase` (unique name per instance). `Migrate()` is not
supported there, so tests call the seed part directly (`EnsureCreated()` + seed).

## Phases

C# work follows the `Flowing-CSharp`, `Flowing-EFCore` and `Flowing-CSharp-Testing` skills; frontend
work follows `Flowing-React` and `.claude/references/REACT-REFERENCE.md`. Every phase leaves the app
working.

### Phase 1 — Database and Prompt table

- Core: EF Core + Npgsql packages (versions matching FlowingDefault: `Microsoft.EntityFrameworkCore`
  10.0.10, `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.3, `.Design` 10.0.10), `EntityBase`,
  `Prompt`, `PromptConfiguration`, `PromptCodes` + seed text, `LinkedInUtilsDbContext` with
  `EnsureDatabaseAndSeed()`, design-time factory, migration `InitialPrompt`.
- Api: `AddDbContext<LinkedInUtilsDbContext>(UseNpgsql(CONNECTION_STRING))` (fail fast when missing),
  call `EnsureDatabaseAndSeed()` after `Build()`.
- Tests: `TestDbContext`; seed inserts both codes; running the seed twice keeps 2 rows; an edited
  row is not overwritten by the seed.
- Orchestrator: backend `CONNECTION_STRING` (required) in `docker-compose.yml`; the variable in
  `.env.example` (manual step for the user — the orchestrator cannot edit that file).

**Acceptance:** `dotnet build` 0 errors and `dotnet test` passes; `dotnet ef migrations list
--project src/server/LinkedInUtils.Core --startup-project src/server/LinkedInUtils.Core` lists
`InitialPrompt`; `docker compose up --build -d` → `backend` healthy, and on the shared container
`docker exec postgres psql -U <user> -d linkedinutils -c 'select "Code" from "Prompt"'`
returns `comment-system` and `comment-user`.

### Phase 2 — `CommentService` reads the prompts from the database

- `CommentService` takes `PromptService` (or the DbContext), loads both prompts by code per call.
- `BuildUserPrompt(template, text, tone, observations)` replaces the placeholders.
- Update `CommentServiceTest`: seeded template rendered with sample values is byte-identical to the
  legacy Python prompt; null tone/observations render empty; an edited template is used.

**Acceptance:** `dotnet test` passes, including the "matches the legacy python prompt exactly" test
now driven by the seeded template; `grep -n "Please generate a professional" src/server/LinkedInUtils.Core/Services/CommentService.cs`
finds nothing (the text lives only in the seed); `POST /comments` still returns 200 with a comment
(manual: needs the OpenAI key).

### Phase 3 — Prompts API

- `PromptService.Update` with decision 3's validation; `PromptsController` with `GET /prompts`,
  `GET /prompts/{id}` (404 when missing), `PUT /prompts/{id}` (400 on validation, 404 when missing),
  FlowingDefault controller style.
- Tests: update persists; empty content → error; `comment-user` without `{text}` → error;
  `Code` in the body is ignored.

**Acceptance:** `dotnet test` passes; with the stack up, `GET /prompts` returns 2 items with
`id`, `code`, `name`, `content`; `PUT /prompts/{id}` on `comment-user` with content lacking `{text}`
returns 400.

### Phase 4 — Prompts screen

- Add `react-router-dom`; `HashRouter` in `App.tsx` with a nav (*Comment* → `#/`, *Prompts* →
  `#/prompts`); move the current page to `Pages/Home/index.tsx` unchanged.
- `Pages/Prompts`: list → select → edit `Content` (textarea), Save → `PUT`, toast on success, show the
  API's 400 message on validation errors; a short hint listing the placeholders.
- `services/PromptsService.ts` with typed `Prompt` interface.

**Acceptance:** `yarn build` and `yarn lint` pass in `src/web`; manual: `#/` behaves as before;
`#/prompts` lists both prompts, saving an edit shows a success toast and the next generated comment
reflects it; removing `{text}` from the user prompt shows the API error.

### Phase 5 — Docs

- `docs/database.md` (shared Postgres container, connection string, how to add a migration, seed rule).
- Update root `README.md`, `CLAUDE.md`, `src/server/README.md` (new variables, `/prompts`
  endpoints, Prompts screen, placeholders).

**Acceptance:** every variable in `docker-compose.yml` is listed in the root `README.md`; the
`dotnet ef migrations add` command in `docs/database.md` is the one used in Phase 1.

## Affected Files

**Core:** `LinkedInUtils.Core.csproj`, `LinkedInUtilsDbContext.cs`, `LinkedInUtilsDbContextFactory.cs`,
`Models/EntityBase.cs`, `Models/Prompt.cs`, `Configurations/PromptConfiguration.cs`,
`Prompts/PromptCodes.cs`, `Prompts/PromptSeed.cs`, `Dtos/DtoBase.cs`, `Dtos/PromptDto.cs`,
`Extensions/DtoBaseExtension.cs`, `Services/PromptService.cs`, `Services/CommentService.cs`,
`Migrations/*`
**Api:** `Program.cs`, `Controllers/PromptsController.cs`
**Tests:** `LinkedInUtils.Tests.csproj`, `Mocks/TestDbContext.cs`,
`Core/Services/PromptServiceTest.cs`, `Core/Services/CommentServiceTest.cs`,
`Core/LinkedInUtilsDbContextTest.cs`
**Web:** `package.json`, `yarn.lock`, `src/App.tsx`, `src/Pages/Home/index.tsx`,
`src/Pages/Prompts/index.tsx`, `src/Pages/Prompts/styles.css`, `src/services/PromptsService.ts`
**Root:** `docker-compose.yml`, `.env.example` (by the user), `README.md`, `CLAUDE.md`,
`docs/database.md`, `src/server/README.md`

## Risks

- **Anyone who can reach the frontend can change the prompts** — the app has no authentication.
  Same exposure as today's `/comments` (which spends the OpenAI key); acceptable for a personal tool,
  but worth knowing before exposing it publicly.
- **A broken prompt edit degrades every comment** — mitigated by the `{text}` validation; the
  original text stays in `PromptSeed` and in git, and deleting the row restores it on the next
  restart (seed inserts missing codes).
- **The app depends on the shared `postgres` container** — if it is stopped, the backend fails at
  startup (`Migrate()`); its data and backups are managed outside this repository. Documented in
  `docs/database.md`.

## Out of Scope

- Request/usage log, token counts, cost or a price table (were for another project — decided with
  the user).
- Creating or deleting prompts, prompt history/versioning.
- Authentication.
- SQLite support or FlowingDefault's dual-provider migration strategy.
- Restyling the existing comment page.
- Anything under `src/server/legacy/`.

## Execution Log

### Phase 1 — Database and Prompt table — Done (06/10/2026)
- Done by: Flowing-csharpBackendDeveloper (Core, Api, tests); orchestrator (`docker-compose.yml`)
- Acceptance: `dotnet build` 0 errors / 0 warnings → passed; `dotnet test` 11 passed → passed;
  `dotnet ef migrations list` lists `20261006203123_InitialPrompt` → passed; `docker compose up --build -d`
  → backend healthy → passed; `psql` on the shared container, database `LinkedInUtils` (the user's
  name, not `linkedinutils`) → `Prompt` has `comment-system` and `comment-user`, `IX_Prompt_Code`
  unique, migration recorded → passed.
- Deviations: explicit `Microsoft.EntityFrameworkCore.Relational` 10.0.10 reference in Core to fix an
  MSB3277 conflict (Npgsql 10.0.3 pulls Relational 10.0.4); design-time default connection string has
  no credentials; extra test "a deleted prompt is restored by the seed"; decision 7 changed with the
  user — no Postgres service in compose, the existing shared `postgres` container is used and
  `CONNECTION_STRING` is the only variable. The `psql` acceptance check runs against that container.
- Pending: none.

### Phase 2 — `CommentService` reads the prompts from the database — Done (06/10/2026)
- Done by: Flowing-csharpBackendDeveloper
- Acceptance: `dotnet test` 14 passed, legacy-prompt test driven by the seeded template → passed;
  grep for the prompt text in `CommentService.cs` finds nothing → passed; backend container rebuilt
  and starts without errors → passed; `POST /comments` returns 200 → manual (needs the OpenAI key).
- Deviations: `PromptService` with only `GetContentByCode` created in this phase (rest in Phase 3);
  placeholders substituted in a single regex pass (fix after review: sequential `Replace` re-processed
  user text containing `{tone}`/`{observations}`), with a test for it.
- Pending: manual `POST /comments` check (can be done with the Phase 4 screen).

### Phase 3 — Prompts API — Done (06/10/2026)
- Done by: Flowing-csharpBackendDeveloper
- Acceptance: `dotnet test` 23 passed → passed; backend container rebuilt → starts;
  `GET /prompts` returns 2 items and `PUT` on `comment-user` without `{text}` returns 400 → manual
  (HTTP calls with `curl` are not permitted in this environment; covered by the Phase 4 screen).
- Deviations: no `CopyTo` extension / `ArgumentNullExceptionHelper` — explicit mapping, because
  `CopyTo` would copy `Code`; `Update` returns `PromptDto?` (null → 404); errors use `{ detail }` like
  the rest of the API; a malformed body is rejected by `[ApiController]` before the action, so it gets
  ASP.NET's default ProblemDetails 400 (same as `/comments` today).
- Pending: manual HTTP checks.

### Phase 4 — Prompts screen — Done (06/10/2026)
- Done by: Flowing-reactFrontendDeveloper
- Acceptance: `yarn build` → passed; `yarn lint` → passed; Home page body identical to the old
  `App.tsx` (only imports, named export and `ToastContainer` moved to `App`) → passed; stack rebuilt
  with `docker compose up --build -d`; `#/`, `#/prompts`, save toast, `{text}` error and a comment
  reflecting the edit → passed (manual, confirmed by the user — this also covers the manual checks of
  Phases 2 and 3).
- Deviations: `react-router-dom` 7.18.4; `Home`/`Prompts` are named exports; relative imports (no `@`
  alias configured); `getPrompt(id)` exists in the service but the screen uses the list data.
- Pending: none.

### Phase 5 — Docs — Done (06/10/2026)
- Done by: orchestrator
- Acceptance: every variable used in `docker-compose.yml` is listed in the root `README.md` → passed
  (9/9); the `dotnet ef migrations add` command in `docs/database.md` is the Phase 1 one → passed.
- Deviations: `docs/database.md` describes the shared Postgres container (decision 7 as changed with
  the user) instead of a compose service; `.claude/CLAUDE.md` updated (the project keeps it there,
  not at the root).
- Pending: commit checkpoint (user).

### Follow-up — compliance fixes (06/10/2026)
- Routes moved under `api/` (`/api/comments`, `/api/prompts`, …), async methods suffixed `Async`,
  async migrate/seed, `IPromptService`; DTOs became records.
- Frontend: `src/Pages` renamed to `src/pages`, and the Home page's inline styles moved to
  `pages/Home/styles.css` (same look) — this reverses the "Home moved unchanged, inline styles
  included" part of decision 8.
