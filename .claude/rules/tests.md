---
paths:
  - "tests/**"
---
# Test rules

- Unit test projects are named `AiSandBox.<Context>.UnitTests`, plus `AiSandBox.Host.UnitTests` for Host; preflight and the `verify-build` hook run every `*.UnitTests` project as the fast baseline. Context test projects test `internal` types through `InternalsVisibleTo` from the context project.
- What belongs in `*.UnitTests`: anything that runs in-process with no Docker, database, browser or external network (loopback is allowed), including HTTP tests through the in-memory ASP.NET Core test host. Tests that need any of those live in other projects.
- A test in `AiSandBox.Host.UnitTests` starts Host only through `HostFactory` (`tests/Shared`, also used by the integration tests; own temporary log folder, deleted on dispose), one host at a time. It always sets the connection string, empty by default: every Host starts the series worker, which would otherwise use the developer's database from the user secrets. Serilog's logger is process-wide, so these tests do not run in parallel and a factory is disposed before the next one starts. Exception: tests of the health endpoints use `HealthTestHost` (`tests/Shared`), which has no log file and follows the same rule of one host at a time. Override a setting with `WithWebHostBuilder(b => b.ConfigureAppConfiguration(...))`, not `UseSetting`, for keys under `Serilog:WriteTo`.
- Commands (Microsoft.Testing.Platform mode, set in `global.json`): all tests `dotnet test --solution AiSandBox.slnx` (needs Docker), one project `dotnet test --project <path>`; positional paths do not work in this mode. One class: add `--filter "ClassName~RecordingFormatTests"`; when nothing matches, the run fails with exit code 8 (do not hide it behind a pipe).
- Test framework: MSTest (decided). Data-driven tests with `[DataRow]`; per-test setup in `[TestInitialize]`, shared setup in `[ClassInitialize]` only when it is expensive and read-only; expected exceptions with `Assert.ThrowsExactly<T>` or `Assert.Throws<T>` (MSTest 4 has no `ThrowsException`; do not use `[ExpectedException]`).
- `tests/AiSandBox.IntegrationTests`: tests that need PostgreSQL. Testcontainers starts their own `postgres:18` container; never the Compose database. Without Docker they fail, they are not skipped. Not run by preflight or the `verify-build` hook; the tester runs them.
- Integration tests pass the connection string explicitly to every test host and child process and fail first when it is empty (Host would otherwise read the developer's user secrets). No process-wide environment variables.
- UI acceptance criteria (pages, user flows) until the e2e test project exists (feature 0006): `one-off` when the result is a clear pass or fail (the Architect checks it in a browser), `manual` only when it needs the user's judgment (look, usability). From then on end-to-end tests with Playwright for .NET (`Microsoft.Playwright.MSTest`, test classes derive from `PageTest`), run by `dotnet test`.
- Playwright: one user flow per test. E2E tests live in their own project, never in a `*.UnitTests` project (the baseline must not run them); its name is set in feature 0006.
- App under test and base URL for e2e: TBD.
