# Database

The backend uses **Postgres** through EF Core (`Npgsql.EntityFrameworkCore.PostgreSQL`). There is no
Postgres service in `docker-compose.yml`: the app connects to an **existing, shared `postgres`
container** on the machine (port 5432), which other projects also use.

## Connection

One variable, in the root `.env`:

```
CONNECTION_STRING=Host=host.docker.internal;Port=5432;Database=LinkedInUtils;Username=<user>;Password=<password>
```

The same value works for `dotnet run` and for Docker: Docker Desktop adds `host.docker.internal` to the
Windows hosts file, and `docker-compose.yml` maps it to the host gateway inside the backend
container. The backend refuses to start without `CONNECTION_STRING`.

## Migrations and seed

- On startup `Program.cs` runs `Database.MigrateAsync()` (creates the database if the user is
  allowed to, then applies pending migrations) and then `IPromptSeedService.SeedAsync()`, before
  serving.
- The migration check runs **every time the application starts**, and only then. A running
  application does not notice that its database was dropped. After dropping or recreating the
  database, make sure the application starts again: `docker compose restart backend` or
  `docker compose up --build -d --force-recreate`. A plain `docker compose up --build -d` leaves an
  already running container (and its application process) untouched unless its image or
  configuration changed, so the application does not start and no migration runs.
- `PromptSeedService.SeedAsync()` inserts each prompt from `PromptSeed` whose `Code` is missing.
  **Existing rows are never overwritten**, so prompt edits survive restarts. Deleting a prompt row
  restores its original text on the next start.
- Every entity inherits `CreatedAt` and `UpdatedAt` (UTC, `timestamptz`) from `EntityBase`. They are
  set automatically when changes are saved (`LinkedInUtilsDbContext` overrides `SaveChanges`):
  both on insert, only `UpdatedAt` on update. They are part of the `InitialPrompt` migration.

Add a migration (from the repository root):

```bash
dotnet ef migrations add <Name> --project src/server/LinkedInUtils.Core --startup-project src/server/LinkedInUtils.Core
```

The design-time factory (`LinkedInUtilsDbContextFactory`) no longer reads `CONNECTION_STRING`: it only
configures the Npgsql provider, with no connection string, because generating a migration never
connects to the database.
The real connection string is read only in `Program.cs`, and migrations are applied by the app at
startup. As a consequence, `dotnet ef migrations list` cannot reach the real database: it prints a
connection error and lists the migration names without their applied/pending status.

`dotnet ef migrations remove` also needs a connection, so it fails. To undo a migration that has not
been applied yet, delete its two files (`<timestamp>_<Name>.cs` and `.Designer.cs`) and restore
`LinkedInUtilsDbContextModelSnapshot.cs` from git.

## Tables

| Table | Purpose |
|---|---|
| `Prompt` | The OpenAI prompts used by `/comments`. `Code` is unique: `comment-system`, `comment-user`. Edited from the *Prompts* screen (`GET/PUT /api/prompts`). |
| `CommentGeneration` | One row per `/api/comments` call: input (`Text`, `Tone`, `Observations`), output (`Comment`, null when the call failed), `Model`, `InputTokens`, `OutputTokens`, `Cost` (USD, `numeric(18,8)`, computed when written — null when the call failed or the model has no price in `ModelPricing`), `DurationMs`, `Succeeded`, `ErrorMessage`. Indexed on `CreatedAt`. Read by the *Usage* screen (`GET /api/usage`). No retention: rows are kept. |

The `comment-user` content is a template: `{text}`, `{tone}` and `{observations}` are replaced in a
single pass. `{text}` is required (the API rejects an update without it).

## Inspecting the data

```bash
docker exec postgres psql -U postgres -d LinkedInUtils -c 'select "Id","Code","Name" from "Prompt"'
```

The data lives in the shared container's storage, managed outside this repository (backups
included). If that container is stopped, the backend fails at startup.
