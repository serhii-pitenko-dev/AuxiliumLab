# Plan: 0002-postgresql-docker

Spec: `spec.md` (approved 2026-12-21). Branch: `feature/0002-postgresql-docker` from `main`, merged dependencies: none (0001 is in `main`).

## Decisions
- D-1 **Database check in Host.** A small internal class in Host (`Health/DatabaseHealthCheck`) that uses Npgsql directly; Host does not touch a context's `DbContext`. The query runs in its own task; the action waits for it with `Task.WaitAsync(5 s, RequestAborted)`, so the limit does not depend on the driver. After the limit the task is cancelled, and its exception is observed (no unobserved exceptions).
  The probe connection is built from the configured string with `Pooling=false`, `Timeout=5`, `Command Timeout=5`, `Cancellation Timeout=1000` (ms), so an abandoned check ends right after the limit and leaves no connection (F3).
- D-2 **What becomes 503.** Missing, malformed or host-less connection string; `NpgsqlException` (includes `PostgresException`); the time limit. Nothing else is caught. A few rare errors that Npgsql does not wrap (unusual settings such as `Host=0.0.0.0`, an unsupported authentication method, a server that is not PostgreSQL; list in `reports/implement-2.md`) therefore give 500: an accepted small deviation from requirement 6, because catching general exception types would hide our own errors. A request aborted by the client is not caught either: the exception handler middleware ends it without a log entry of ours.
- D-3 **Malformed connection string.** Parsing (`NpgsqlConnectionStringBuilder`) is a separate step from connecting. If it fails, only a fixed message that names `ConnectionStrings:AiSandBox` is logged or printed; the driver's exception is dropped (requirement 7). The same in the runner. The few lines are duplicated in Host and the runner on purpose: there is no shared project for them (SharedKernel has no dependencies).
- D-4 **Runner.** `Host.CreateEmptyApplicationBuilder`: no `appsettings.json` from the current directory and no console logging of driver errors. Sources: user secrets, then environment variables (the environment wins). `dotnet-ef` finds the contexts through the same `Program`; no design-time factory. If `dotnet-ef` cannot use the empty builder, use `Host.CreateApplicationBuilder` with the logging providers cleared, and say so in the report.
- D-5 **User secrets id** `aisandbox-local`, written in the two project files and as the default of the script parameter `-UserSecretsId`. The parameter exists so AC-17 can be checked without touching the user's values.
- D-6 **Setup script.** Values go to `dotnet user-secrets set` through stdin as JSON: with arguments the tool prints the value and the value is visible in the process list. The password is random hex, so it needs no quoting in `.env` or in the connection string. States:
  | Stored connection string | `.env` | Script |
  |---|---|---|
  | no | no | generates the password, writes both |
  | yes | no | writes `.env` from the stored string |
  | no | yes | stores a connection string built from `.env` (otherwise an existing volume would stop accepting it) |
  | yes | yes | changes nothing |

  A stored connection string without user or password: stop with an error that does not print it.
- D-7 **Compose health check** uses `pg_isready` over TCP (`-h 127.0.0.1`): during initialization the image runs a temporary server that listens only on the socket.
- D-8 **Tool manifest** is `.config/dotnet-tools.json`. In .NET 11 `dotnet new tool-manifest` writes `dotnet-tools.json` to the root; move it.
- ADRs that apply: 0002, 0003. ADR 0003 is updated by T-8; no new ADR.

## New packages, project references, migrations
Latest stable on nuget.org on 2026-12-21; versions in `Directory.Packages.props`.

| Package | Version | Used by |
|---|---|---|
| `Npgsql.EntityFrameworkCore.PostgreSQL` | 11.0.0 | Simulation, Statistics |
| `Microsoft.EntityFrameworkCore.Relational` | 11.0.1 | Simulation, Statistics |
| `Npgsql` | 11.0.0 | Host, Migrations, IntegrationTests |
| `Microsoft.EntityFrameworkCore.Design` (`PrivateAssets="all"`) | 11.0.1 | Migrations |
| `Microsoft.Extensions.Hosting` | 11.0.1 | Migrations |
| `Testcontainers.PostgreSql` | 4.17.0 | IntegrationTests |

- Existing test packages reused by IntegrationTests: `MSTest`, `Microsoft.AspNetCore.Mvc.Testing`.
- Local tool: `dotnet-ef` 11.0.1.
- Project references: Migrations -> Simulation, Statistics. IntegrationTests -> Host, Api.Dtos, SharedKernel, and Migrations with `ReferenceOutputAssembly="false"`.
- `InternalsVisibleTo`: Simulation and Statistics -> `AiSandBox.Migrations`.
- Migrations: `Initial` for Simulation and for Statistics (creates the schema).

## Feasibility checks
Experiments on 2026-12-21 in a scratch folder outside the repository: SDK 11.0.101, Docker 29.2.1, the versions above.

| Check (from the spec) | How | Result |
|---|---|---|
| F1: local `dotnet-ef` 11.0.1 with the internal `DbContext`s | disposable clone: `Initial` and two more migrations per context, with and without `--output-dir` | confirmed: no version warning; every migration lands in `<Context>/Migrations/`; the snapshots have the default schema; the build has 0 warnings with `generated_code = true` for `[src/AiSandBox.Migrations/{Simulation,Statistics}/Migrations/*.cs]` |
| F2: Testcontainers with Ryuk | a `postgres:18` container with the default settings | confirmed: `testcontainers/ryuk:0.14.0` ran; no container was left |
| F3: the 5-second limit | D-1 against a silent TCP server and a paused container | confirmed: 5.0 s in both; with the D-1 settings the abandoned task ended at the limit (10 s later without them); 0 client connections left after unpausing; 0 unobserved exceptions |

## Integrations
| Integration | Protocol | Contract (.proto file / endpoint) |
|---|---|---|
| None (the contexts' own database is not an integration) | - | - |

## Implementation tasks (implementer)
| Id | Context / layer | Task | Files | Serves | Depends on |
|---|---|---|---|---|---|
| T-1 | Solution | Package versions, tool manifest (D-8), `generated_code` for the migration folders, both new projects in the solution, `AiSandBox.IntegrationTests` row in the reference allowlist (Host, Migrations, Api.Dtos, SharedKernel). `.env` is already ignored. | `Directory.Packages.props`, `.config/dotnet-tools.json`, `.editorconfig`, `AiSandBox.slnx`, `engineering/check-references.ps1` | AC-12, AC-13 | - |
| T-2 | Compose, setup | Requirement 1 (D-7) and the setup script (D-5, D-6). A missing variable stops Compose with a message that names `engineering/setup-local-db.ps1`. | `compose.yaml`, `engineering/setup-local-db.ps1` | AC-1, AC-2, AC-11, AC-17 to AC-19 | - |
| T-3 | Simulation, Statistics / Infrastructure | `<Context>DbContext` (internal, default schema, no entities); registration in `Add<Context>` (requirement 3); `InternalsVisibleTo`. Remove `.gitkeep` from `Infrastructure/`. | `src/AiSandBox.{Simulation,Statistics}/` | AC-3, AC-7, AC-12 | T-1 |
| T-4 | Migrations | Runner (requirement 4, D-3, D-4) and the two `Initial` migrations with hand-written schema creation. Output per context: name and number of applied migrations. | `src/AiSandBox.Migrations/` | AC-3 to AC-5, AC-10 to AC-12 | T-3 |
| T-5 | Host, Api.Dtos | `GET /api/health/database` (requirement 6, D-1 to D-3), `HealthDto.Unhealthy`, `UserSecretsId`. | `src/AiSandBox.Host/`, `src/AiSandBox.Api.Dtos/HealthDto.cs` | AC-6 to AC-9 | T-3 |
| T-6 | Host.UnitTests | Tests of the check without a database: missing and malformed connection string, closed loopback port: 503, body, one Warning, no secret in the log. | `tests/AiSandBox.Host.UnitTests/` | AC-7 (part) | T-5 |
| T-7 | IntegrationTests | Empty test project that builds: same settings as Host.UnitTests; the path of the runner for the current configuration as assembly metadata from MSBuild. No tests: they are the tester's. | `tests/AiSandBox.IntegrationTests/` | AC-13 | T-4 |

The implementer may start disposable `postgres:18` containers under own names to try the code; not `aisandbox-postgres`, and no other container on the machine is touched. The setup script is tried only with another `-UserSecretsId` and in a scratch copy.

## Process and doc tasks (Architect)
Done after the implementer has returned (as in 0001).

| Id | Task | Files | Serves |
|---|---|---|---|
| T-8 | Requirement 9: preflight (Docker always checked, database health with WARN), `Add<Context>` rule, tests and migrations rules, ADR 0003, overview, `CLAUDE.md`. | `scripts/preflight.ps1`, `stages/preflight.md`, `.claude/agents/reviewer.md`, `.claude/rules/{shared,tests,migrations}.md`, `docs/adr/0003-stack-and-runtime.md`, `docs/architecture/overview.md`, `CLAUDE.md` | AC-14, AC-15, requirements 5 and 9 |

## Test tasks (tester)
In `tests/AiSandBox.IntegrationTests` unless noted. Cases without Docker belong in `tests/AiSandBox.Host.UnitTests` (`rules/tests.md`).

| Id | Kind | Covers | Notes |
|---|---|---|---|
| TT-1 | integration | AC-3, AC-4 | One container per test class is enough; a new database per test. The runner is started as a process from its own build output, with the connection string only in the child's environment. An empty string fails the test before the start. |
| TT-2 | integration | AC-5 | Unreachable: closed loopback port. Malformed: for example `Port=<secret>`. Check stdout and stderr. |
| TT-3 | integration | AC-6, AC-9 | Host through `WebApplicationFactory<Program>`. It runs as Development and would load the user's secrets: always set the connection string explicitly. |
| TT-4 | in-process + integration | AC-7 | No Docker: missing, malformed, unreachable (extend T-6). Integration: wrong credentials. "No connection string at all": the key must really be absent, so remove the user secrets and environment sources from the test host. |
| TT-5 | in-process + integration | AC-8 | No Docker: `TcpListener` that accepts and never answers. Integration: container paused after a successful check; its own container, unpaused at the end. |
| TT-6 | integration | AC-10 | Make only Statistics fail, for example with an event trigger that rejects creating objects of the `statistics` schema; drop it and run again. |

Run the integration tests 3 times and report the green runs.

## One-off checks (tester)
Checks that change files run in a disposable clone in the scratch folder. Compose checks use the clone, another project name (`docker compose -p aisandbox-check`) and another secrets id (in the clone's project files and `-UserSecretsId`), so the user's volume and secrets are not touched. At the end remove only what the check created: `docker compose -p aisandbox-check down -v` and the secrets of that id.
Before starting, check that no container `aisandbox-postgres` exists; if one does, stop and report.

| Id | Covers | Command or steps | Expected |
|---|---|---|---|
| OC-1 | AC-1 | setup script, `docker compose up -d --wait`, `docker port aisandbox-postgres`; `docker compose config` for the project name | exit 0, healthy, only `127.0.0.1:15450`; name `aisandbox` |
| OC-2 | AC-2 | marker table with a unique name, remove the container, `up` again, look for the marker, drop it | marker still there |
| OC-3 | AC-11 | clean clone, no connection string in the environment: the four commands of the criterion from the root, then `GET /api/health/database` | 200 |
| OC-4 | AC-12 | `dotnet tool restore`, `dotnet ef --version`, `dotnet ef migrations has-pending-model-changes` per context, look at the snapshots | 11.0.1; no changes; schemas `simulation`, `statistics` |
| OC-5 | AC-13 | build, `check-references.ps1`, `dotnet sln list`, `dotnet test --solution AiSandBox.slnx`, preflight test count | as in the criterion |
| OC-6 | AC-14 | preflight with the container healthy, stopped, missing; a container of another name with a failing health check through `AUXILIUM_DB_CONTAINER` | OK, then WARN with the start command |
| OC-7 | AC-15 | `DOCKER_HOST=tcp://127.0.0.1:1` for one process: preflight, then `verify-build.ps1` with an implementer payload on stdin | `docker: FAIL` and a `unit-tests` line; hook exit 0 |
| OC-8 | AC-16 | integration tests green, then in the clone with a deliberately failing test; `docker ps -a` after each | no test container left (Ryuk needs about 10 s) |
| OC-9 | AC-17 | setup script in the clone: first run; delete `.env`, run again; connect to the existing volume | as in the criterion; the output has no password |
| OC-10 | AC-18 | `git grep` over the committed files for the generated password, `Password=`, `POSTGRES_PASSWORD`; `git check-ignore .env` | only synthetic values in tests and variable names without values; exit 0 |
| OC-11 | AC-19 | clone without `.env`: `docker compose up` | fails and names the script |

## Manual checks (user)
| Covers | Steps | Expected |
|---|---|---|
| None | | |

## Review focus (reviewer)
- The password: no path to output, logs, HTTP, process arguments or committed files, including driver exceptions and the setup script's own output.
- The 5-second limit: one limit, independent of the driver; the abandoned task is observed and disposed.
- What is caught: only D-2; an unexpected exception still reaches the 500 handler.
- Registration of each context in one place (`Add<Context>`), used by Host and the runner; Host never migrates.
- Integration tests cannot fall back to the user's secrets or the Compose database.
- ADR 0003, ADR 0002.

## Risks
- `%APPDATA%` can be private to the application that runs Claude, so secrets written during the checks may not be visible to the user, and the other way round. The checks use their own id; the user runs the setup script in their own terminal.
- Timing assertions of AC-8 (6 s) on a loaded machine.
