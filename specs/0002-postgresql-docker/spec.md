---
id: 0002-postgresql-docker    # <feature>: folder name; dependencies live only in specs/queue.md
status: draft          # draft | approved
approved:              # date, set by the architect only after the user's explicit approval
---
# PostgreSQL + Docker

## Problem
Feature 0004 stores series, episodes and statistics, but the solution has no database. This feature adds a local PostgreSQL, the persistence wiring of two contexts, migrations and integration tests, so that 0004 adds only tables and behavior.

## Scope
- In scope:
  - PostgreSQL in Docker Compose for local development.
  - `DbContext` and schema for Simulation and Statistics, without tables.
  - `AiSandBox.Migrations`: migrations of both contexts and the console runner.
  - A database health endpoint in Host.
  - An integration test project on Testcontainers.
  - Preflight, reference checker, docs and rules (requirement 8).
- Out of scope:
  - Tables, entities, repositories, read ports, views, seeds (feature 0004 and later).
  - A `DbContext` for Decision (added when Decision has data to store).
  - Host in Docker, a migrations container, .NET Aspire.
  - Showing the database state in the UI (feature 0005).
  - Backup, remote access, production configuration.

## Requirements
1. **Compose.** `compose.yaml` in the repository root:
   - project name `aisandbox`, one service `postgres`, container name `aisandbox-postgres`, image `postgres:18`;
   - published only on `127.0.0.1:15450`;
   - database and user `aisandbox`, password `local_dev_only`;
   - a named volume mounted at `/var/lib/postgresql`, so data survives recreating the container;
   - a health check, so `docker compose up -d --wait` returns when the database accepts connections.
2. **Configuration.**
   - One connection string name everywhere: `ConnectionStrings:AiSandBox`. An environment variable (`ConnectionStrings__AiSandBox`) overrides the files.
   - The local value is committed: Host in `appsettings.Development.json`, the runner in its own `appsettings.json`.
   - Only this local password may be committed. Real secrets (for example AI provider keys) never go into the repository.
3. **Contexts** (Simulation, Statistics), each:
   - an internal `<Context>DbContext` in `Infrastructure/` with default schema `simulation` / `statistics` and no entities, registered by `Add<Context>`;
   - `InternalsVisibleTo` for `AiSandBox.Migrations`.
4. **Migrations.** `src/AiSandBox.Migrations`, console project:
   - one `Initial` migration per context that creates its schema. EF generates it empty for a model without tables, so the schema creation is added by hand;
   - migrations history table in the context's own schema, not in `public`;
   - `dotnet run --project src/AiSandBox.Migrations` applies the pending migrations of all contexts, prints per context how many were applied, and exits 0. With nothing pending it changes nothing and exits 0. On any failure it prints the reason without the password and exits 1;
   - no other project references it; Host never changes the schema.
5. **EF tooling.** `dotnet-ef` 11.0.1 as a local tool (`.config/dotnet-tools.json`), so the version matches EF Core. Generated migration files are marked `generated_code = true` in `.editorconfig`, because analyzer CA1707 rejects their class names.
6. **Host.**
   - Starts and serves requests without a database; it does not check the database at startup.
   - `GET /api/health` is unchanged and does not touch the database.
   - `GET /api/health/database` opens a connection and runs a trivial query: 200 `{"status":"Healthy"}` on success; 503 `{"status":"Unhealthy"}` when the database cannot be reached, the connection string is missing, or there is no answer within 5 seconds. A failure is logged at Warning with the reason; the response contains no connection details.
7. **Integration tests.** `tests/AiSandBox.IntegrationTests`, MSTest on Testcontainers:
   - its own `postgres:18` container on a free port, removed after the run; never the Compose database;
   - runs the real runner as a process against that container, and Host through the in-memory test host;
   - needs Docker, so the `verify-build` hook and the preflight baseline do not run it; the tester does. Without Docker the tests fail, they are not skipped.
8. **Docs and process.**
   - `engineering/check-references.ps1`: `AiSandBox.IntegrationTests` -> Host, Migrations, Api.Dtos, SharedKernel.
   - `scripts/preflight.ps1` and `stages/preflight.md`: the database container is `aisandbox-postgres` by default (`AUXILIUM_DB_CONTAINER` still overrides it); start command `docker compose up -d --wait`.
   - `.claude/rules/tests.md`: Testcontainers; the integration test project; `dotnet test --solution` now needs Docker.
   - ADR 0003: a context gets a `DbContext` and schema when it has data to store (Decision has none yet); Testcontainers and the container name and start command leave "Still open".
   - `docs/architecture/overview.md` and `CLAUDE.md`: `compose.yaml`, the integration test project, the runner command.

## Acceptance criteria
- AC-1 [one-off]: Given Docker is running, when `docker compose up -d --wait` runs, then it exits 0 and `aisandbox-postgres` is healthy and published only on `127.0.0.1:15450`.
- AC-2 [one-off]: Given data written to the Compose database, when the container is removed and created again with the volume kept, then the data is still there.
- AC-3 [test]: Given an empty database, when the runner runs, then it exits 0, schemas `simulation` and `statistics` exist, each has its own history table with one migration, and `public` has no tables.
- AC-4 [test]: Given a migrated database, when the runner runs again, then it exits 0 and the history tables are unchanged.
- AC-5 [test]: Given an unreachable database, when the runner runs, then it exits 1 and its output names the failure and does not contain the password.
- AC-6 [test]: Given a reachable database, when a client sends `GET /api/health/database`, then the response is 200 with `{"status":"Healthy"}`.
- AC-7 [test]: Given an unreachable database, when Host starts and a client sends `GET /api/health` and `GET /api/health/database`, then the first response is 200 `{"status":"Healthy"}`, the second is 503 `{"status":"Unhealthy"}` without host, port, user or password, and one Warning is logged.
- AC-8 [test]: Given a server that accepts the connection but never answers, when a client sends `GET /api/health/database`, then the response is 503 within 10 seconds.
- AC-9 [test]: Given no connection string, when Host starts and a client sends `GET /api/health/database`, then the response is 503.
- AC-10 [one-off]: Given a clean clone with Compose running, when the runner and then Host start without extra configuration, then `GET /api/health/database` returns 200.
- AC-11 [one-off]: Given the solution, when `dotnet tool restore` and `dotnet ef migrations has-pending-model-changes` run for each context, then there are no pending model changes and no tool version warning.
- AC-12 [one-off]: Given the solution, when it is built and `engineering/check-references.ps1` runs, then there are 0 warnings, 0 errors and no violations.
- AC-13 [one-off]: Given `aisandbox-postgres` is stopped, when preflight runs, then it reports `database: FAIL`; when it is running, `database: OK`.
- AC-14 [one-off]: Given Docker is stopped, when the `verify-build` hook runs, then it passes, because it does not run the integration tests.

## Constraints and assumptions
- Constraints:
  - Packages: `Npgsql.EntityFrameworkCore.PostgreSQL`, `Npgsql`, `Microsoft.EntityFrameworkCore.Relational`, `Microsoft.EntityFrameworkCore.Design`, `Microsoft.Extensions.Hosting` (runner), `Testcontainers.PostgreSql`.
  - `Microsoft.EntityFrameworkCore.Relational` is referenced directly by the contexts: the Npgsql provider brings EF Core 11.0.0, `Design` brings 11.0.1, and the mix gives warning MSB3277.
  - Port 15450, because 5432 is taken on the development machine.
- Trial build: passed 2026-12-21 on SDK 11.0.101 with EF Core 11.0.1, the Npgsql provider 11.0.0, Testcontainers.PostgreSql 4.17.0 and `postgres:18` (18.6). Built with 0 warnings; the runner created both schemas with separate history tables; a second run applied nothing; a stopped database gave exit code 1; a Testcontainers test connected.
- Limits of the trial: `dotnet-ef` 10.0.7 (the installed global tool) was used, not 11.0.1; Testcontainers ran with its cleanup container (Ryuk) disabled, because its image is not on the machine.
- Feasibility checks for the plan stage:
  - F1: `dotnet-ef` 11.0.1 as a local tool creates migrations for the internal `DbContext`s without a version warning.
  - F2: Testcontainers works with Ryuk enabled (Docker pulls its image on the first run).

## Open questions
- None.
