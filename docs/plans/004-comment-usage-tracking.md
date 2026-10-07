# Plan: Record each generated comment (input, output, tokens, cost), with a Usage screen

**Date:** 06/10/2026
**Status:** Implemented (07/10/2026)

## Objective

Record every `POST /api/comments` call to OpenAI — the **input** (post text, tone, observations), the
**output** (generated comment), model, tokens in and out, cost, duration and outcome — and show the
totals and recent calls on a new **Usage** page in the frontend.

Concrete gains:

- Review past comments: what was asked and what came back, without regenerating (and paying) again.
- Know what the app costs per day / month, and per call.
- See failed calls (timeouts, invalid key, quota) and how long calls take.
- History keeps the cost **as computed at the time of the call**, so a later price change does not
  rewrite it.

Depends on plan [003](003-prompts-in-postgres.md) (Postgres, `LinkedInUtilsDbContext`, migrations at
startup, `HashRouter` in the frontend). Execute it after 003 is implemented.

## Current State

- [CommentService.cs](../../src/server/LinkedInUtils.Core/Services/CommentService.cs) `GenerateAsync`
  loads the prompts (plan 003), calls `ChatClient.CompleteChatAsync` and returns
  `completion.Value.Content[0].Text`. The `ChatCompletion` it receives also carries
  `Usage.InputTokenCount` / `Usage.OutputTokenCount` and the actual `Model` — currently ignored.
- The model comes from `OPENAI_MODEL`, default `gpt-3.5-turbo`.
- Nothing is persisted about a call; only Serilog lines ("Comment generated successfully").
- Frontend (after plan 003): `HashRouter` with *Comment* and *Prompts* pages, `src/services/*.ts`
  wrapping the axios instance.

## Proposal

### Data model

```mermaid
erDiagram
    COMMENT_GENERATION {
        int Id PK "identity"
        string Model "requested model (max 100)"
        string Tone "nullable (max 100)"
        text Text "input: the post text sent"
        text Observations "input, nullable"
        text Comment "output: the generated comment; null when the call failed"
        int InputTokens "nullable: null when the call failed"
        int OutputTokens "nullable"
        decimal Cost "nullable, USD, numeric(18,8): null when failed or model has no price"
        int DurationMs
        bool Succeeded
        string ErrorMessage "nullable (max 1000)"
        datetime CreatedAt "UTC, timestamptz (from EntityBase) - always second to last"
        datetime UpdatedAt "UTC, timestamptz (from EntityBase) - always last"
    }
```

Table `CommentGeneration` (singular, surrogate `Id` — `Flowing-Database-Design`). No foreign keys:
it does not reference the prompts (they are edited in place, not versioned). Index on `CreatedAt`
for the period queries. `CreatedAt`/`UpdatedAt` come from `EntityBase` and are filled by the
DbContext's `SaveChanges` override — `CommentGenerationService.RecordAsync` does not set them.

**Input and output are stored** (decided with the user): `Text`, `Tone` and `Observations` exactly as
received by `/api/comments`, and `Comment` exactly as returned. **Not stored:** the rendered system
and user prompts — they can be rebuilt from the input and the prompt template, as long as the
template has not been edited since.

### Prices (hard-coded, decided with the user)

```csharp
// LinkedInUtils.Core/Usage/ModelPricing.cs
public static class ModelPricing
{
    // USD per 1M tokens: (input, output). Source: OpenAI pricing, 06/10/2026.
    private static readonly Dictionary<string, (decimal Input, decimal Output)> Prices = new()
    {
        ["gpt-3.5-turbo"] = (0.50m, 1.50m),
    };

    public static decimal? CalculateCost(string model, int inputTokens, int outputTokens);
}
```

Unknown model → `null` cost (the call is still logged; the screen shows "—"). Lookup is by the
**configured** model name (`OPENAI_MODEL`), case-insensitive.

### Recording

`CommentService.GenerateAsync` measures the call with a `Stopwatch` and, in both the success and the
failure path, asks `CommentGenerationService.RecordAsync(...)` to insert one row with the input, the
output (success only) and the usage. On failure the original exception is rethrown after recording,
so `/comments` still answers 500 `{ detail }` as today.

### Usage API

`GET /api/usage?days=30` (allowed: 1–365, default 30):

```json
{
  "from": "2026-09-06T00:00:00Z",
  "to": "2026-10-06T18:00:00Z",
  "totals": { "calls": 42, "failed": 1, "inputTokens": 21000, "outputTokens": 3100, "cost": 0.01515 },
  "recent": [
    { "id": 42, "createdAt": "...", "model": "gpt-3.5-turbo", "tone": "👔 Professional",
      "inputTokens": 512, "outputTokens": 74, "cost": 0.000367, "durationMs": 1830,
      "succeeded": true, "errorMessage": null }
  ]
}
```

`recent` = the 50 most recent calls in the period, newest first. `totals.cost` sums only non-null
costs. The list carries **no texts** (they can be long); one call's input and output come from:

`GET /api/usage/{id}` → the same fields as a `recent` item plus `text`, `observations` and
`comment` (404 `{ detail }` when missing).

### Usage screen

`src/pages/Usage/` (+ `styles.css`), nav item *Usage* → `#/usage`:
period selector (Today / 7 / 30 / 90 days), four total tiles (calls, failed, tokens in/out, cost in
USD), and a table of recent calls (local date/time, tone, tokens, cost, duration, status with the
error message on hover). Selecting a row loads `GET /api/usage/{id}` and shows its input (post text,
tone, observations) and output (comment, with a copy button). `src/services/UsageService.ts` with
typed responses.

## Design Decisions

### 1. Store the input and the output (decided with the user)

The post text, tone, observations and the generated comment are stored with each call, so past
results can be reviewed and reused without paying for a new generation. Texts are `text` columns
(no length limit — a LinkedIn post can be long).

*Alternative considered and rejected:* metadata only (the first version of this decision) — keeps
content out of the database, but loses the history the user wants. Also rejected: storing the
rendered prompts — they duplicate the input plus the template; revisit only if prompt edits make
past calls hard to understand.

### 2. Prices hard-coded in `ModelPricing` (decided with the user)

One model is in use; a price change is a one-line code change. Cost is computed **when the row is
written** and stored, so history keeps the price of its day.

*Alternative considered and rejected:* a `ModelPrice` table (seeded, editable in DB or a screen) —
more moving parts for a value that changes rarely.

### 3. Price by the configured model name

`OPENAI_MODEL` (`gpt-3.5-turbo`) is what the user controls and what the price table is keyed by.
The response's `Model` is a dated snapshot (`gpt-3.5-turbo-0125`), which would need prefix
matching.

*Alternative considered and rejected:* storing and pricing by the response model — accurate to the
snapshot, but requires fuzzy matching for no price difference today.

### 4. Failed calls are recorded too

A failed call has no usage (`InputTokens`, `OutputTokens`, `Cost` null), but shows quota or key
problems on the Usage screen. Recording happens before the exception is rethrown.

### 5. A failure to write the usage row does not fail the comment

If `RecordAsync` throws (database down), it is logged as a warning and the generated comment is still
returned — usage tracking is secondary to the feature.

*Alternative considered and rejected:* letting the DB error fail the request — the user would pay
for the OpenAI call and get nothing.

### 6. Server-side totals, last 50 calls

Totals are aggregated in SQL over the period; the list is capped at 50 so the response stays small.
No pagination for now.

### 7. Texts only in the detail endpoint

`GET /api/usage` projects metadata only; `GET /api/usage/{id}` returns one call with its texts.
Fifty full posts and comments in every list response would make it heavy for no benefit — the
screen shows one call's texts at a time.

*Alternative considered and rejected:* texts in the list — simpler screen, much larger payload.

## Phases

C# work follows the `Flowing-CSharp`, `Flowing-EFCore` and `Flowing-CSharp-Testing` skills and
`~/.claude/rules/csharp-specialist.md` (constants PascalCase, async methods end in `Async`, routes
under `api/`); frontend work follows `Flowing-React`, `~/.claude/rules/react-developer.md` and
`~/.claude/references/REACT-REFERENCE.md` (`src/pages/<Name>/index.tsx` + `styles.css`, no inline
styles).

### Phase 1 — Table, pricing and recording

- Core: `Models/CommentGeneration.cs`, `Configurations/CommentGenerationConfiguration.cs`
  (`ToTable("CommentGeneration")`, lengths, `numeric(18,8)`, index on `CreatedAt`),
  `Usage/ModelPricing.cs`, `Services/CommentGenerationService.cs` + `ICommentGenerationService`
  (`RecordAsync(...)`), migration `AddCommentGeneration` — `CreatedAt`/`UpdatedAt` are in this
  migration and are the last two columns of the table (`Flowing-Database-Design` → *Audit Columns*).
- `CommentService.GenerateAsync`: stopwatch, read `Usage`, record input, output and usage on success
  and failure (decisions 1, 4, 5).
- Tests: `ModelPricing` (known model, unknown model → null, case-insensitive, zero tokens);
  `CommentGenerationService.RecordAsync` persists a success row (with text, observations, tone and
  comment) and a failure row (input stored, comment and usage null).

**Acceptance:** `dotnet build` 0 errors / 0 warnings and `dotnet test` passes; `dotnet ef migrations list
--project src/server/LinkedInUtils.Core --startup-project src/server/LinkedInUtils.Core` lists
`AddCommentGeneration`; in that migration's `CreateTable`, `CreatedAt` and `UpdatedAt` are the last
two columns; after `docker compose up --build -d --force-recreate` (the application must start for
the migration to run), `\d "CommentGeneration"` on the shared `postgres` container shows the table
with `CreatedAt`, `UpdatedAt` last; manual: one generated comment adds one row with the post text,
the comment, tokens and a cost.

### Phase 2 — Usage API

- `UsageService.GetUsageAsync(days)` and `GetByIdAsync(id)` (+ `IUsageService`), `Dtos/UsageDto`,
  item DTO and detail DTO; `UsageController` → `GET /api/usage?days=` (400 `{ detail }` outside
  1–365) and `GET /api/usage/{id}` (404 when missing).
- Tests: totals over seeded rows (including a failed row and a null-cost row), period filter, limit 50,
  newest first, invalid `days`, list items carry no texts, detail returns text/observations/comment,
  detail of a missing id → null.

**Acceptance:** `dotnet test` passes; manual: `GET /api/usage` returns `totals` and `recent` (no texts)
in the shape above, and `GET /api/usage/{id}` returns the input and output of that call.

### Phase 3 — Usage screen

- `src/services/UsageService.ts`, `src/pages/Usage/index.tsx` + `styles.css`, nav item and route in
  `App.tsx`.

**Acceptance:** `yarn build` and `yarn lint` pass in `src/web`; manual: `#/usage` shows the totals and
the recent calls, the period selector changes them, a newly generated comment appears at the top,
and selecting it shows its post text, tone, observations and comment.

### Phase 4 — Docs

- Update `docs/database.md`, root `README.md`, `.claude/CLAUDE.md`, `src/server/README.md`
  (`/api/usage` endpoint, Usage screen, where prices live and how to add a model).

**Acceptance:** `/api/usage` and the *Usage* screen are documented in the root `README.md`;
`.claude/CLAUDE.md` names `ModelPricing` as the place to update prices.

## Affected Files

**Core:** `Models/CommentGeneration.cs`, `Configurations/CommentGenerationConfiguration.cs`,
`Usage/ModelPricing.cs`, `Services/CommentGenerationService.cs`, `Services/UsageService.cs`,
`Services/CommentService.cs`, `Dtos/UsageDto.cs`, `Dtos/CommentGenerationDto.cs`,
`Dtos/CommentGenerationDetailDto.cs`, `Migrations/*`
**Api:** `Controllers/UsageController.cs`
**Tests:** `Core/Usage/ModelPricingTest.cs`, `Core/Services/CommentGenerationServiceTest.cs`,
`Core/Services/UsageServiceTest.cs`
**Web:** `src/App.tsx`, `src/services/UsageService.ts`, `src/pages/Usage/index.tsx`,
`src/pages/Usage/styles.css`
**Docs:** `docs/database.md`, `README.md`, `.claude/CLAUDE.md`, `src/server/README.md`

## Risks

- **Prices go stale** — OpenAI changes prices and marks `gpt-3.5-turbo` as deprecated (it recommends
  `gpt-4o-mini`). Changing `OPENAI_MODEL` without adding its price logs calls with an empty cost; the
  Usage screen shows "—" so the gap is visible.
- **Cost precision** — a single call costs fractions of a cent; `numeric(18,8)` and C# `decimal`
  avoid float rounding; the screen formats to 4–6 decimals.
- **The table grows forever** — one row per comment, now including the post and comment texts (a few
  KB per row); still small for a personal tool. No retention job.
- **No authentication** — anyone reaching the frontend can read the stored posts and comments, not
  only usage numbers. Acceptable for a personal tool on a local machine; it must be solved before
  the app is exposed publicly.
- **Content in the database** — post texts are other people's LinkedIn content; they live in the
  shared `postgres` container and its backups.

## Out of Scope

- Storing the rendered prompts sent to OpenAI.
- Searching or filtering the history by text; reusing a past input from the screen.
- A price table, price editing, or currency conversion.
- Tracking `/content` (Selenium) calls.
- Pagination, export, charts, alerts or budgets.
- Retention/cleanup of old rows.

## Execution Log

### Phase 1 — Table, pricing and recording — Done (07/10/2026)
- Done by: Flowing-csharpBackendDeveloper
- Acceptance: build 0 errors / 0 warnings → passed; tests 33 passed (25 → 33, via Flowing-testRunner)
  → passed; `migrations list` shows `20261007222917_AddCommentGeneration` → passed; `CreatedAt`,
  `UpdatedAt` last in `CreateTable` → passed; `docker compose up --build -d --force-recreate` →
  backend healthy, `\d "CommentGeneration"` shows all columns with `CreatedAt`, `UpdatedAt` last and
  `IX_CommentGeneration_CreatedAt` → passed; one generated comment adds one row → manual.
- Deviations: `RecordAsync` computes the cost itself via `ModelPricing`; only the OpenAI call is
  inside the try/catch, so failures while loading prompts are not recorded.
- Pending: manual check (covered by the Phase 3 screen).

### Phase 2 — Usage API — Done (07/10/2026)
- Done by: Flowing-csharpBackendDeveloper
- Acceptance: tests 46 passed (33 → 46, via Flowing-testRunner) → passed; `GET /api/usage` and
  `GET /api/usage/{id}` against the running backend → manual (no `curl` here; covered by the Phase 3
  screen, which also exercises the Postgres translation of the totals query — tests use EF InMemory).
- Deviations: `days` is validated in `UsageService` (`LinkedInUtilsException` → 400); DTOs are
  positional records, with a separate `UsageTotalsDto`; the period test uses a private
  `SeedableDbContext` with an interceptor to seed old `CreatedAt` values (the DbContext stamps
  `CreatedAt` on insert).
- Pending: manual HTTP checks.

### Phase 3 — Usage screen — Done (07/10/2026)
- Done by: Flowing-reactFrontendDeveloper
- Acceptance: `yarn build` → passed; `yarn lint` → passed; no inline styles in `pages/Usage` →
  passed; stack rebuilt with `docker compose up --build -d --force-recreate` → backend healthy;
  `#/usage` totals and recent calls, period selector, new comment at the top, detail with post text /
  tone / observations / comment → passed (manual, confirmed by the user; this also covers the manual
  checks of Phases 1 and 2, including the totals query on Postgres).
- Deviations: none from the plan. Choices where it was silent: the row is selected through a button
  in the date cell (keyboard accessible), null tokens show "—", duration in seconds with one decimal,
  the copy button only for succeeded calls, the open detail stays when the period changes.
- Pending: none.

### Phase 4 — Docs — Done (07/10/2026)
- Done by: orchestrator
- Acceptance: `/api/usage` and the *Usage* screen documented in the root `README.md` → passed;
  `.claude/CLAUDE.md` names `ModelPricing` as the place to update prices → passed.
- Deviations: also updated `src/server/README.md` (both endpoints, recording behaviour) and
  `docs/database.md` (`CommentGeneration` table).
- Pending: commit checkpoint (user).
