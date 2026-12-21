---
paths:
  - "tests/**"
---
# Test rules

- Unit test projects are named `AiSandBox.<Context>.UnitTests`, plus `AiSandBox.Host.UnitTests` for Host; preflight and the `verify-build` hook run every `*.UnitTests` project as the fast baseline. Context test projects test `internal` types through `InternalsVisibleTo` from the context project.
- What belongs in `*.UnitTests`: anything that runs in-process with no Docker, database, browser or external network (loopback is allowed), including HTTP tests through the in-memory ASP.NET Core test host. Tests that need any of those live in other projects.
- A test in `AiSandBox.Host.UnitTests` starts Host only through `HostFactory` (own temporary log folder, deleted on dispose), one host at a time: Serilog's logger is process-wide, so these tests do not run in parallel and a factory is disposed before the next one starts. Override a setting with `WithWebHostBuilder(b => b.ConfigureAppConfiguration(...))`, not `UseSetting`, for keys under `Serilog:WriteTo`.
- Commands (Microsoft.Testing.Platform mode, set in `global.json`): all tests `dotnet test --solution AiSandBox.slnx`, one project `dotnet test --project <path>`; positional paths do not work in this mode.
- Test framework: MSTest (decided). Data-driven tests with `[DataRow]`; per-test setup in `[TestInitialize]`, shared setup in `[ClassInitialize]` only when it is expensive and read-only; expected exceptions with `Assert.ThrowsExactly<T>` or `Assert.Throws<T>` (MSTest 4 has no `ThrowsException`; do not use `[ExpectedException]`).
- Integration test database: PostgreSQL (ADR 0003); how it is provisioned (Testcontainers proposed): TBD.
- UI acceptance criteria (pages, user flows) until the e2e test project exists (feature 0006): `one-off` when the result is a clear pass or fail (the Architect checks it in a browser), `manual` only when it needs the user's judgment (look, usability). From then on end-to-end tests with Playwright for .NET (`Microsoft.Playwright.MSTest`, test classes derive from `PageTest`), run by `dotnet test`.
- Playwright: one user flow per test. E2E tests live in their own project, never in a `*.UnitTests` project (the baseline must not run them); its name is set in feature 0006.
- App under test and base URL for e2e: TBD.
