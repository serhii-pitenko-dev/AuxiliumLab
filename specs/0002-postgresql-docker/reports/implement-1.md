# Implement 1: 0002-postgresql-docker

T-1 to T-7 are done. Build: 0 warnings, 0 errors; `check-references.ps1`: no violations; `AiSandBox.Host.UnitTests`: 27 passed (21 before, 6 new).

## Files
- T-1: `Directory.Packages.props`, `.config/dotnet-tools.json`, `.editorconfig`, `AiSandBox.slnx`, `engineering/check-references.ps1`
- T-2: `compose.yaml`, `engineering/setup-local-db.ps1`
- T-3: `src/AiSandBox.{Simulation,Statistics}/`: project file, `<Context>Module.cs`, `Infrastructure/<Context>DbContext.cs`; `.gitkeep` removed from `Infrastructure/`
- T-4: `src/AiSandBox.Migrations/`: project file, `Program.cs`, `{Simulation,Statistics}/Migrations/`
- T-5: `src/AiSandBox.Host/`: project file, `Program.cs`, `Controllers/HealthController.cs`, `Health/DatabaseHealthCheck.cs`; `src/AiSandBox.Api.Dtos/HealthDto.cs`
- T-6: `tests/AiSandBox.Host.UnitTests/DatabaseHealthEndpointTests.cs`
- T-7: `tests/AiSandBox.IntegrationTests/`: project file, `MSTestSettings.cs`

## Tried for real
Own containers, a scratch copy and another secrets id; all removed afterwards.
- Runner: first run 1 + 1 applied; second run 0 + 0; no tables in `public`. Exit 1 with a reason and no password for: unreachable, wrong password, malformed, no host, missing. Statistics blocked by an event trigger: exit 1, names Statistics, Simulation stays; after dropping the trigger only Statistics is applied.
- Health endpoint: 200; wrong password 503; paused container 503 after 5.0 s; silent TCP server 503 after 5.4 s (first request after the start of Host); request aborted by the client: no Warning; after unpausing 200 and 0 connections left. No password in the logs.
- Setup script: all four states of D-6 and two broken stored strings; no password in the output.
- Compose: without `.env` it fails and names the script; with it healthy; a recreated container keeps the data. The scratch copy used another container name and port (15997), so `aisandbox-postgres` on 15450 itself was not started.
- `dotnet ef` 11.0.1 with the empty host builder (D-4, no fallback needed): no pending model changes, snapshots have the default schemas.

## Deviations from the plan
- D-1: `DatabaseHealthCheck` is `public`, not internal: the constructor of the public `HealthController` takes it, and C# does not allow an internal type there.
- The setup script also generates the user name (`u` + 8 hex digits): requirement 2 allows no user name in committed files.
- The setup script stops with an error if the user name or password it has to copy has characters other than letters, digits, `_`, `.`, `-`, instead of writing a wrongly quoted `.env`.
- `.editorconfig`: `yaml` added to the 2-space group, for `compose.yaml`.
- `Down` of both `Initial` migrations is empty (with a comment): the schema also holds the history table.

## For the tester
- Serilog writes through the process-wide `Log.Logger` (`AddSerilog` default), so with parallel tests the log entries of one test host go to another. Tests that check the log need `[DoNotParallelize]`, as in `DatabaseHealthEndpointTests`; its `CollectingSink` shows how to read the log.
- The runner's path is the assembly metadata `MigrationRunnerPath` (a `.dll`, start it with `dotnet`). It prints `<Context>: <n> migration(s) applied.` to stdout and errors to stderr.
- `AiSandBox.IntegrationTests` has no tests yet, so `dotnet test` on it (and on the solution) ends with exit code 8, "Zero tests ran".
- A failed check also gives Serilog's request line with level Error (503), besides the one Warning of the check.

## Open questions
- None.
