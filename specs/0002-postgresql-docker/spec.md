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
  - PostgreSQL in Docker Compose for local development, and a setup script for its local credentials.
  - `DbContext` and schema for Simulation and Statistics, without tables.
  - `AiSandBox.Migrations`: migrations of both contexts and the console runner.
  - A database health endpoint in Host.
  - An integration test project on Testcontainers.
  - Preflight, reference checker, docs and rules (requirement 9).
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
   - database `aisandbox`; user and password come from the git-ignored `.env` in the repository root. Without them Compose stops with a message that names the setup script;
   - a named volume mounted at `/var/lib/postgresql`, so data survives recreating the container;
   - a health check, so `docker compose up -d --wait` returns when the database accepts connections.
2. **Configuration.**
   - One connection string name everywhere: `ConnectionStrings:AiSandBox`. An environment variable (`ConnectionStrings__AiSandBox`) overrides the files.
   - No credentials in the repository, not even local ones: no user name, password or connection string in committed files, including examples and docs.
   - The connection string is stored in .NET user secrets; Host and the runner share one `UserSecretsId`. Host reads them in the Development environment, the runner always.
   - `engineering/setup-local-db.ps1` (PowerShell 7) prepares both places in one step: it generates a random password on the first run, writes `.env` for Compose and the connection string to user secrets. A later run, also in a new clone, reuses the stored connection string and only recreates a missing `.env`, so an existing database volume keeps working. It never prints the password.
3. **Contexts** (Simulation, Statistics), each:
   - an internal `<Context>DbContext` in `Infrastructure/` with default schema `simulation` / `statistics` and no entities;
   - `Add<Context>` registers it with the connection string, the migrations assembly name and the history table in the context's schema. This is the only place with these settings: Host and the runner both use it;
   - a missing or malformed connection string does not stop Host from starting;
   - `InternalsVisibleTo` for `AiSandBox.Migrations`.
4. **Migrations.** `src/AiSandBox.Migrations`, console project:
   - one `Initial` migration per context that creates its schema. EF generates it empty for a model without tables, so the schema creation is added by hand;
   - migrations history table in the context's own schema, not in `public`;
   - the runner gets the `DbContext`s through `Add<Context>`, so it proves the same registration that Host uses;
   - `dotnet run --project src/AiSandBox.Migrations` applies the pending migrations in a fixed order (Simulation, then Statistics), prints per context how many were applied, and exits 0. With nothing pending it changes nothing and exits 0;
   - it stops at the first failure, names the context and the reason, and exits 1. The failed migration is rolled back by its own transaction (EF Core default); contexts already migrated stay migrated, because each context is migrated separately; the next run continues with the rest. Running two runners at once is not supported;
   - it reads the connection string from user secrets and the environment, so it works from any current directory;
   - no production project references it; Host never changes the schema.
5. **EF tooling.** `dotnet-ef` 11.0.1 as a local tool (`.config/dotnet-tools.json`), so the version matches EF Core. Generated migration files are marked `generated_code = true` in `.editorconfig`, because analyzer CA1707 rejects their class names; this covers only the migration folders, not the runner's own code. `.claude/rules/migrations.md` gets the full command for adding a migration (project, startup project, context, output folder).
6. **Host.**
   - Starts and serves requests without a database; it does not check the database at startup.
   - `GET /api/health` is unchanged and does not touch the database.
   - `GET /api/health/database` opens a connection and runs a trivial query: 200 `{"status":"Healthy"}` on success, otherwise 503 `{"status":"Unhealthy"}`. 503 covers: missing or malformed connection string, connection or authentication failure, a failed query, no result in time. Any other exception goes to the normal error handler (500).
   - The whole check has one limit of 5 seconds, from the start of the action to the response. The limit must not rely on the driver reacting to cancellation (see the experiment below).
   - A failed check logs one Warning with the reason. A request aborted by the client logs none.
7. **No secrets in output.** The password never appears in the runner's output, Host's logs or HTTP responses. For a malformed connection string a fixed message names the setting; the driver's exception is not printed or logged, because it can contain part of the value.
8. **Integration tests.** `tests/AiSandBox.IntegrationTests`, MSTest on Testcontainers:
   - its own `postgres:18` container on a free port, removed after the run; never the Compose database;
   - runs the real runner as a process against that container, and Host through the in-memory test host. The runner is started from its own build output of the same configuration; the reference to `AiSandBox.Migrations` only sets the build order (`ReferenceOutputAssembly="false"`);
   - every test passes its connection string explicitly, to the child process and to the test host, and fails before starting them if it is empty. No process-wide environment variables are changed;
   - needs Docker, so the `verify-build` hook and the preflight baseline do not run it; the tester does. Without Docker the tests fail, they are not skipped.
9. **Docs and process.**
   - `engineering/check-references.ps1`: `AiSandBox.IntegrationTests` -> Host, Migrations, Api.Dtos, SharedKernel.
   - `scripts/preflight.ps1` and `stages/preflight.md`: `docker` is always checked, FAIL when the daemon is not reachable (the integration tests need it). `database` checks that the container (`aisandbox-postgres`, or `AUXILIUM_DB_CONTAINER`) is healthy, not only running; otherwise WARN with the start command `docker compose up -d --wait`, because only manual and one-off checks use Compose. The later checks run in either case.
   - `.claude/agents/reviewer.md` and `.claude/rules/shared.md`: `Add<Context>` is called by Host and the migration runner.
   - `.claude/rules/tests.md`: Testcontainers; the integration test project; `dotnet test --solution` now needs Docker.
   - ADR 0003: a context gets a `DbContext` and schema when it has data to store (Decision has none yet); Testcontainers and the container name and start command leave "Still open".
   - `docs/architecture/overview.md` and `CLAUDE.md`: `compose.yaml`, the setup script, the integration test project, the runner command.
   - `.gitignore`: `.env`, if the template does not cover it already.

## Acceptance criteria
- AC-1 [one-off]: Given Docker is running, when `docker compose up -d --wait` runs, then it exits 0 and `aisandbox-postgres` is healthy and published only on `127.0.0.1:15450`.
- AC-2 [one-off]: Given a marker table with a unique name in the Compose database, when the container is removed and created again with the volume kept, then the marker is still there (it is dropped afterwards).
- AC-3 [test]: Given an empty database, when the runner runs, then it exits 0 and reports one applied migration per context, schemas `simulation` and `statistics` exist, each has its own history table with one migration, and `public` has no tables.
- AC-4 [test]: Given a migrated database, when the runner runs again, then it exits 0, reports zero applied migrations per context, and the history tables are unchanged.
- AC-5 [test]: Given an unreachable database, wrong credentials, or a malformed connection string whose invalid part contains a unique secret, when the runner runs, then it exits 1, its output names the reason and contains neither the password nor the secret.
- AC-6 [test]: Given a reachable database, when a client sends `GET /api/health/database`, then the response is 200 with `{"status":"Healthy"}`.
- AC-7 [test]: Given an unreachable database, wrong credentials, a malformed connection string with a unique secret, or no connection string at all, when Host starts and a client sends `GET /api/health` and `GET /api/health/database`, then the first response is 200 `{"status":"Healthy"}`; the second is 503 `{"status":"Unhealthy"}` with nothing else in the body; exactly one Warning of the database check is logged, and no log entry contains the password or the secret.
- AC-8 [test]: Given a server that accepts the connection but never answers, and separately a database that stops answering after a successful check (paused container), when a client sends `GET /api/health/database`, then the response is 503 `{"status":"Unhealthy"}` within 6 seconds (5 plus 1 for scheduling).
- AC-9 [test]: Given an empty database, when Host starts and both health endpoints are called, then the database still has no `simulation` or `statistics` schema.
- AC-10 [test]: Given a database where the Statistics migration fails and Simulation has not been migrated, when the runner runs, then it exits 1, names Statistics, and Simulation stays migrated. When the cause is removed and the runner runs again, then it exits 0, applies only the Statistics migration and leaves Simulation's history unchanged.
- AC-11 [one-off]: Given a clean clone and no connection string in the environment, when `engineering/setup-local-db.ps1`, `docker compose up -d --wait`, `dotnet run --project src/AiSandBox.Migrations` and then `dotnet run --project src/AiSandBox.Host` run from the repository root, then `GET /api/health/database` returns 200.
- AC-12 [one-off]: Given the solution, when `dotnet tool restore` and `dotnet ef migrations has-pending-model-changes` run for each context, then `dotnet ef` is version 11.0.1, there are no pending model changes, and each model snapshot has its context's default schema.
- AC-13 [one-off]: Given the solution, when it is built and `engineering/check-references.ps1` runs, then there are 0 warnings, 0 errors and no violations; `AiSandBox.slnx` contains `AiSandBox.Migrations` and `AiSandBox.IntegrationTests`; `dotnet test --solution AiSandBox.slnx` runs the integration tests, and the preflight baseline does not.
- AC-14 [one-off]: Given `aisandbox-postgres` is healthy, stopped, missing, or running but unhealthy, when preflight runs, then `database` is OK in the first case and WARN with the start command in the others; an `AUXILIUM_DB_CONTAINER` override is respected.
- AC-15 [one-off]: Given an unreachable Docker daemon (simulated with `DOCKER_HOST` for one process, without stopping Docker), when preflight and the `verify-build` hook run, then preflight reports `docker: FAIL` and still reports the unit tests, and the hook passes.
- AC-16 [one-off]: Given an integration test run that passes and one with a deliberately failing test, when each ends, then no test container is left.
- AC-17 [one-off]: Given no `.env` and no stored connection string, when the setup script runs, then both are created with the same generated password and the output does not contain it. When only `.env` is deleted and the script runs again, then `.env` gets the same credentials and the existing database volume still accepts them. (Checked with a separate user secrets id and Compose project, so the user's own values are not touched.)
- AC-18 [one-off]: Given the feature's committed files, when they are searched for the generated password, a `Password=` value or a `POSTGRES_PASSWORD` value, then none is found outside tests that use synthetic values; `git check-ignore .env` succeeds.
- AC-19 [one-off]: Given no `.env`, when `docker compose up` runs, then it fails with a message naming `engineering/setup-local-db.ps1`.

## Constraints and assumptions
- Constraints:
  - New packages (the existing test packages are reused): `Npgsql.EntityFrameworkCore.PostgreSQL`, `Npgsql`, `Microsoft.EntityFrameworkCore.Relational`, `Microsoft.EntityFrameworkCore.Design`, `Microsoft.Extensions.Hosting` (runner), `Testcontainers.PostgreSql`.
  - `Microsoft.EntityFrameworkCore.Relational` is referenced directly by the contexts: the Npgsql provider brings EF Core 11.0.0, `Design` brings 11.0.1, and the mix gives warning MSB3277.
  - Port 15450, because 5432 is taken on the development machine.
- Trial build: passed 2026-12-21 on SDK 11.0.101 with EF Core 11.0.1, the Npgsql provider 11.0.0, Testcontainers.PostgreSql 4.17.0 and `postgres:18` (18.6). Built with 0 warnings; the runner created both schemas with separate history tables; a second run applied nothing; a stopped database gave exit code 1; a Testcontainers test connected.
- Experiment 2026-12-21 (verified, same versions):
  - with a 5-second cancellation token Npgsql returned after 15 seconds from a server that never answers, and after 60 seconds from a paused container. Setting `Cancellation Timeout=-1` did not help;
  - for a malformed connection string the inner exception contains the invalid value;
  - `dotnet run --project ...` from the repository root does not find the project's `appsettings.json` through the default host builder, because it looks in the current directory;
  - a `DbContext` registered by the context's module, with the migrations assembly and history table set there, was migrated by a separate runner project.
- Limits of the trial: `dotnet-ef` 10.0.7 (the installed global tool) was used, not 11.0.1; Testcontainers ran with its cleanup container (Ryuk) disabled, because its image is not on the machine.
- Feasibility checks for the plan stage:
  - F1: `dotnet-ef` 11.0.1 as a local tool creates migrations for the internal `DbContext`s without a version warning.
    In a disposable copy: add a second migration for each context and check that it lands in the right folder.
  - F2: Testcontainers works with Ryuk enabled (Docker pulls its image on the first run).
  - F3: the 5-second limit holds in both cases of AC-8, and an abandoned check does not leave connections or unobserved exceptions behind.

## Open questions
- None. External review: `reports/spec-review.md`.
