---
id: 0001-solution-skeleton    # <feature>: folder name; dependencies live only in specs/queue.md
status: draft          # draft | approved
approved:              # date, set by the architect only after the user's explicit approval
---
# Solution skeleton

## Problem
The repository has architecture docs (ADR 0002, 0003, 0004) but no code. Every later feature (0002 PostgreSQL + Docker, 0003 debug tracing, 0004 grid simulation, 0005 UI) needs a solution that builds, runs and already has the project structure and boundaries of `docs/architecture/overview.md`, so that agents add behavior into the right place instead of inventing structure. This feature also pilots the development workflow on a small, low-risk change.

## Scope
- In scope:
  - Solution, shared build settings, analyzers, central package management, `.gitignore`.
  - Projects `AiSandBox.SharedKernel`, `AiSandBox.Simulation`, `AiSandBox.Decision`, `AiSandBox.Statistics`, `AiSandBox.Api.Contracts`, `AiSandBox.Host`, `AiSandBox.Web` with the folder structure and project references of the architecture.
  - A minimal working Host pipeline: MVC controllers, a health endpoint, Serilog, OpenTelemetry, the single `IExceptionHandler`, registration of the context modules, serving the Web client.
  - A Web page that shows whether the Host API is reachable.
  - A project reference checker script, run by the `verify-build` hook, the Architect's recheck, preflight and the reviewer.
  - Tests for the behavior this feature adds (Host), and the test runner mode used by the workflow scripts.
  - Doc and process updates listed in requirement 11.
- Out of scope:
  - Any business logic: grid, actors, episodes, series, brains, statistics (feature 0004).
  - `AiSandBox.Integrations.AI` (added with the first AI brain, after its plug-in ADR).
  - `AiSandBox.Migrations`, PostgreSQL, Docker, `DbContext`s (feature 0002).
  - Debug tracing to a file (feature 0003).
  - Event bus interfaces and implementation, background worker, SignalR (feature 0004).
  - FluentValidation registration (with the first endpoint that accepts input, feature 0004).
  - Unit test projects for the contexts (with the first behavior in each context).
  - Architecture test projects or architecture test libraries (decided: boundaries are checked by the compiler, the reference checker script and the reviewer).
  - UI architecture and component library (ADR before feature 0005).

## Requirements
1. **Solution and build settings.**
   - `AiSandBox.slnx` in the repository root containing exactly the eight projects of requirement 2.
   - `global.json`: SDK `11.0.100` or any newer feature band or patch within 11.0 (`"version": "11.0.100"`, `"rollForward": "latestFeature"`); test runner Microsoft.Testing.Platform (`"test": { "runner": "Microsoft.Testing.Platform" }`, requirement 9).
   - `Directory.Build.props` for all projects: target `net11.0`, nullable reference types enabled, implicit usings enabled, warnings treated as errors, except NuGet audit warnings `NU1901`-`NU1904`, which stay warnings (`WarningsNotAsErrors`) so that a newly published advisory does not break a build that has not changed.
   - `Directory.Packages.props`: central package management; no `Version` attribute on any `PackageReference` in a project file.
   - .NET analyzers on for all projects (`AnalysisMode` Recommended; with warnings as errors their findings fail the build). `.editorconfig` sets `dotnet_diagnostic.CA2016.severity = error` explicitly (its default severity is suggestion). A rule may be switched off only in `.editorconfig`, one rule at a time, with a comment giving the reason. Resolves the analyzer TODO of ADR 0001.
   - `.gitignore`: the standard .NET template (`dotnet new gitignore`) plus the existing `.review/` entry.
2. **Projects and references.** The solution has exactly these projects, with exactly these direct project references:
   | Project | References |
   |---|---|
   | `src/AiSandBox.SharedKernel` | none |
   | `src/AiSandBox.Simulation` | SharedKernel |
   | `src/AiSandBox.Decision` | Simulation, SharedKernel |
   | `src/AiSandBox.Statistics` | Simulation, SharedKernel |
   | `src/AiSandBox.Api.Contracts` | SharedKernel |
   | `src/AiSandBox.Host` | Simulation, Decision, Statistics, Api.Contracts, SharedKernel, Web |
   | `src/AiSandBox.Web` | Api.Contracts |
   | `tests/AiSandBox.Host.UnitTests` | Host, Api.Contracts, SharedKernel |

   - Host references Web only to serve the Web client's static files (requirement 6); Host code uses no Web type.
   - The compiler keeps a context's `internal` types away from other projects. It does not stop Decision or Statistics from calling the public `SimulationModule.AddSimulation`; only Host calls `Add<Context>` methods. Both rules are reviewer checks (requirement 11).
3. **Bounded context structure** (Simulation, Decision, Statistics), each:
   - Folders `Contracts/`, `Domain/`, `Application/Commands/`, `Application/Queries/`, `Infrastructure/` (ADR 0002, 0004), kept in git while empty.
   - One public class `<Context>Module` in the project root with `public static IServiceCollection Add<Context>(this IServiceCollection services, IConfiguration configuration)`; it registers nothing yet and returns `services`.
   - No other public type.
   - Packages: `Microsoft.Extensions.DependencyInjection.Abstractions` and `Microsoft.Extensions.Configuration.Abstractions` (for the module signature), used only by the module class, never in `Domain/`.
4. **SharedKernel.** No package and no project references.
   - `AppException`: abstract base exception with a `Code` (string). Its constructor throws `ArgumentException` when the code is null, empty or whitespace. Production subtypes take their codes from `ErrorCodes` (reviewer check); test subtypes may use any non-blank code.
   - `ErrorCodes`: static class of string constants; contains `Unexpected` (used for any non-`AppException` failure).
   - Nothing else (event bus interfaces and value objects come with feature 0004).
5. **Host.**
   - MVC controllers (`AddControllers`, `MapControllers`); no minimal API endpoints.
   - `GET /api/health` (a controller action) returns 200 with a `HealthDto` from `AiSandBox.Api.Contracts`, serialized as JSON `{"status":"Healthy"}`.
   - Calls `AddSimulation`, `AddDecision`, `AddStatistics` with the app configuration.
   - Serilog writes logs to the console, including one request log line per HTTP request (method, path, status code, elapsed time). Configuration from `appsettings.json`.
   - OpenTelemetry tracing and metrics with ASP.NET Core and HttpClient instrumentation, registered once in Host. The OTLP exporter is used only when `OTEL_EXPORTER_OTLP_ENDPOINT` is set in Host's configuration (environment variables are part of it); otherwise no exporter is registered. An unreachable OTLP endpoint does not stop Host from starting or serving requests.
   - One `IExceptionHandler`, registered with `AddProblemDetails` and `UseExceptionHandler`:
     - `AppException` -> 400, `application/problem+json`, `code` extension = the exception's `Code`; logged at Warning.
     - any other exception -> 500, `application/problem+json`, `code` extension = `ErrorCodes.Unexpected`, no exception message or stack trace in the body; logged at Error with the exception.
     - Status per `AppException` subtype (for example 404 for not found) is added to the same handler when the first subtypes appear (feature 0004).
   - Local launch profile listens on `http://localhost:5080` (HTTP only for local development).
   - No diagnostic or test-only endpoints in Host.
6. **Host serves the Web client.** The mechanism is chosen in the plan (see A1).
   - The client's framework and static files are served by Host.
   - API paths: the first path segment is exactly `api` (`/api`, `/api/`, `/api/...`). They never fall back to the client: an unknown API path returns 404. `/apiary` is not an API path.
   - Client routes: a GET request whose path is not an API path and whose last segment has no dot returns 200 with the client's `index.html`. A HEAD request for such a path returns 200 with the same `Content-Type` and an empty body. Dots in earlier segments are allowed (`/a.b/c` is a client route).
   - A path whose last segment has a dot and that matches no file (for example `/missing.js`) returns 404. Client routes whose last segment contains a dot are not supported.
7. **Web.**
   - Blazor WebAssembly app, standalone project, served by Host (requirement 6).
   - `HttpClient` base address = the origin the app was loaded from.
   - The home page calls `GET /api/health` once on load and shows `API: Healthy` on a 200 response with that status, otherwise `API: unavailable`. While waiting it shows `API: checking...`.
   - No component library (decided before feature 0005).
8. **Project reference checker.**
   - `engineering/check-references.ps1` (PowerShell 7; `engineering/` holds checks that do not depend on Claude, so hooks and a future CI call the same script): reads every `*.csproj` under `src/` and `tests/`, compares its `ProjectReference` items with an allowed table kept in the script, and prints one line per violation: project, unexpected reference. Exit code 0 when there are no violations, 1 otherwise.
   - It is an allowlist for every later feature: it reports forbidden references and unknown projects; it does not require any reference to exist (the exact skeleton is checked by AC-18).
   - A project that is not in the table is a violation (new projects must be added to the table deliberately, together with `overview.md`).
   - The allowed table is the one in requirement 2 plus the rules already decided for later projects: `AiSandBox.Migrations` -> the three contexts and SharedKernel; `AiSandBox.<Context>.UnitTests` -> its context and SharedKernel.
   - Run by:
     - the `verify-build` hook after a successful build (a non-zero exit is handled like a failed build);
     - the Architect's recheck in `stages/implement.md` after the implementer returns;
     - `preflight.ps1`, as its own check line `references` (a violation is FAIL, naming the forbidden reference);
     - the reviewer in every review round (already allowed in `.claude/agents/reviewer.md`; a violation is a `blocker` finding, a failed run makes the review incomplete).
9. **Test runner.** Microsoft.Testing.Platform mode, set in `global.json` (requirement 1). The solution test command is `dotnet test --solution AiSandBox.slnx`; a single project runs with `dotnet test --project <path>` (positional paths are not supported in this mode). The hook and preflight already pick this form from `global.json`; this feature proves it with real tests (AC-2, AC-21) and fixes the scripts if they do not detect a failure or do not find the test count. `.claude/rules/tests.md` names the command.
10. **Host tests** (`tests/AiSandBox.Host.UnitTests`, MSTest): through an in-memory test host (`Microsoft.AspNetCore.Mvc.Testing`), with throwing controller actions that exist only in the test assembly. Telemetry is observed with the OpenTelemetry in-memory exporter (`OpenTelemetry.Exporter.InMemory`) attached to Host's own registration, never through a second pipeline or a separate listener. They need no Docker, database or browser, so they stay in the `*.UnitTests` project that the hook and the baseline run.
11. **Docs and process.**
    - `docs/architecture/overview.md`: Host -> Web reference (static files only) in the projects table and dependency diagram; `tests/AiSandBox.Host.UnitTests` in the projects table; `engineering/check-references.ps1` named as the authoritative allowlist of project references (the table in the overview explains it, the script enforces it).
    - `CLAUDE.md` repository map: `tests/AiSandBox.Host.UnitTests` and `engineering/`.
    - `docs/adr/0001-agentic-development-workflow.md`: replace the analyzer TODO with what was enabled.
    - `.claude/agents/reviewer.md`: add that Host code uses no Web type (the other checks are already there).
    - `.claude/hooks/verify-build.ps1`, `.claude/skills/architect/stages/implement.md`, `stages/preflight.md` (a `references` row in the check table) and `scripts/preflight.ps1`: the reference checker (requirement 8).
    - `.claude/skills/architect/stages/batch.md` (permissions for unattended runs): `Bash(pwsh -NoProfile -File engineering/check-references.ps1)`.
    - `.claude/rules/tests.md`: the test command (requirement 9).

## Acceptance criteria
Verification method: `test` = permanent automated test; `one-off` = checked once by the tester, command and result in the test report, nothing permanent added; `manual` = checked by the user. Fixtures that change the skeleton ("a copy of the skeleton") are made in a disposable clone, never in the working copy.
- AC-1 [one-off]: Given a clean clone and the .NET 11 SDK, when `dotnet build AiSandBox.slnx` runs, then it succeeds with 0 warnings and 0 errors.
- AC-2 [one-off]: Given the built solution, when `dotnet test --solution AiSandBox.slnx` runs, then it reports more than 0 tests, all passed, none skipped; and preflight's `unit-tests` line reports the same number of tests.
- AC-3 [test]: Given Host is running, when a client sends `GET /api/health`, then the response is 200 with JSON body `{"status":"Healthy"}`.
- AC-4 [test]: Given Host is running, when a client sends `GET /`, `GET /some/client/route`, `GET /apiary` or `GET /a.b/c`, then each response is 200 with the Web client's `index.html`; and when it sends `HEAD /some/client/route`, then the response is 200 with the same `Content-Type` as the GET and an empty body.
- AC-5 [test]: Given Host is running with a test-only action that throws an `AppException` with code `X`, when a client calls it, then the response is 400, content type `application/problem+json`, and the body has `code` = `X`.
- AC-6 [test]: Given Host is running with a test-only action that throws `InvalidOperationException("secret")`, when a client calls it, then the response is 500, content type `application/problem+json`, the body has `code` = `Unexpected`, and the body contains neither `secret` nor a stack trace.
- AC-7 [test]: Given Host is running, when a client sends `GET /api`, `GET /api/`, `GET /api/unknown` or `GET /missing.js`, then each response is 404 and none is `index.html`.
- AC-8 [manual]: Given Host is running, when the Web client is opened in a browser at `/`, then the page shows `API: Healthy` (automated e2e comes with feature 0006).
- AC-9 [manual]: Given the browser's developer tools block only `/api/health` (or make it return a non-200 status) before the page is loaded, when the Web client loads, then the page shows `API: unavailable`.
- AC-10 [one-off]: Given Host is running, when it handles `GET /api/health`, then the console shows one Serilog request line with method, path, status 200 and elapsed time.
- AC-11 [one-off]: Given the skeleton, when `engineering/check-references.ps1` runs, then it prints nothing and exits 0.
- AC-12 [one-off]: Given a copy of the skeleton where `AiSandBox.Simulation` references `AiSandBox.Decision`, when `engineering/check-references.ps1` runs (without building), then it prints a line naming `AiSandBox.Simulation` and `AiSandBox.Decision` and exits 1.
- AC-13 [one-off]: Given a copy of the skeleton with a project `src/AiSandBox.Extra` not in the allowed table, when `engineering/check-references.ps1` runs, then it reports `AiSandBox.Extra` and exits 1.
- AC-14 [one-off]: Given each context project, when its public types are listed (reflection over the built assembly), then the only public type is `<Context>Module`.
- AC-15 [test]: Given `AppException`, when a subtype is constructed with a null, empty or whitespace code, then `ArgumentException` is thrown.
- AC-16 [one-off]: Given the project files, when they are searched for `PackageReference` items with a `Version` attribute, then none is found.
- AC-17 [one-off]: Given a copy of the skeleton with an async method in Host that has a `CancellationToken` parameter and calls an overload accepting a token without passing it (CA2016), when the solution is built, then the build fails with CA2016.
- AC-18 [one-off]: Given the skeleton, when the solution's projects and each project's direct `ProjectReference` items are listed, then they match requirement 2 exactly (no project or reference missing or extra), and each context has the folders of requirement 3 in git.
- AC-19 [test]: Given Host is running in the test host with the in-memory exporter attached to Host's own tracing and metrics registration, when a client sends `GET /api/health`, then an ASP.NET Core activity for that request and an ASP.NET Core request-duration metric are exported. Removing Host's tracing or metrics registration makes this test fail.
- AC-20 [test]: Given `OTEL_EXPORTER_OTLP_ENDPOINT` is unset, and separately set to an unreachable address, when Host starts and a client sends `GET /api/health`, then the response is 200 in both cases.
- AC-21 [one-off]: Given a copy of the skeleton with a failing test in `AiSandBox.Host.UnitTests`, when `verify-build.ps1` runs for the implementer and `preflight.ps1` runs (fixture committed in the disposable clone, so the git check passes), then the hook blocks with the test failure and preflight reports `unit-tests: FAIL` with the failed test.
- AC-22 [one-off]: Given a copy of the skeleton where `AiSandBox.Decision` references `AiSandBox.Statistics` (buildable) and the change is committed in the disposable clone, when `verify-build.ps1` runs for the implementer, then it blocks with the checker's violation line; when `preflight.ps1` runs, then it reports `references: FAIL` naming that reference (not a git failure); and when the hook has already let the implementer stop, then the Architect's recheck of `stages/implement.md` reports the same violation.
- AC-23 [one-off]: Given a clean clone, when the solution is built and tested, then `git status` shows no new or changed files.
- AC-24 [test]: Given `OTEL_EXPORTER_OTLP_ENDPOINT` points to a local test receiver that accepts OTLP over HTTP (`OTEL_EXPORTER_OTLP_PROTOCOL=http/protobuf`), when Host handles `GET /api/health` and shuts down, then the receiver has received at least one trace export.
- AC-25 [one-off]: Given `OTEL_EXPORTER_OTLP_ENDPOINT` is unset, `OTEL_EXPORTER_OTLP_PROTOCOL=http/protobuf` and a receiver listens on the default endpoint `http://localhost:4318`, when Host handles requests and shuts down, then the receiver receives nothing.

## Constraints and assumptions
- Constraints:
  - .NET 11 SDK must be installed before preflight (only 10.0.402 is installed as of 2026-12-20); preflight's `sdk` check fails without it once `global.json` exists.
  - No business logic, no database, no Docker.
  - No package beyond those the requirements name: ASP.NET Core and Blazor WebAssembly packages, `Microsoft.Extensions.DependencyInjection.Abstractions` and `Microsoft.Extensions.Configuration.Abstractions` (contexts), Serilog with the console sink, OpenTelemetry with the named instrumentation and the OTLP exporter, MSTest, `Microsoft.AspNetCore.Mvc.Testing` and `OpenTelemetry.Exporter.InMemory` (Host tests).
- Assumptions that can change the design:
  - A1 (documented): an ASP.NET Core app serves a standalone Blazor WebAssembly app's framework files with `MapStaticAssets`, which replaces `UseBlazorFrameworkFiles` ([Blazor static files, ASP.NET Core 11](https://learn.microsoft.com/aspnet/core/blazor/fundamentals/static-files?view=aspnetcore-11.0)). Hosting itself is not in doubt; the remaining questions are feasibility checks below.
- Other assumptions (do not change the design; checked in the plan):
  - A2 (assumption): MSTest 4 runs on Microsoft.Testing.Platform v2, which `dotnet test` in MTP mode requires with the .NET 10 SDK and later ([dotnet test with MTP](https://learn.microsoft.com/dotnet/core/tools/dotnet-test-mtp)). If not, the runner mode falls back to VSTest; the scripts read the mode from `global.json`.
  - A3 (assumption, low risk): Serilog's ASP.NET Core integration and the OpenTelemetry packages run on `net11.0` (packages that target `net8.0` or later do); `Microsoft.AspNetCore.Mvc.Testing` ships with each ASP.NET Core version.
- Feasibility checks for the plan stage (a failed check is a blocker: the spec goes back to the user):
  - F1: Host serves the Web client in the in-memory test host too (AC-4, AC-7), not only when run with `dotnet run`.
  - F2: the API exclusion of requirement 6 holds even if the Web project emits its own SPA fallback endpoint into the static web assets manifest (`StaticWebAssetSpaFallbackEnabled`, on by default in standalone WebAssembly templates in .NET 11, [ASP.NET Core 11 RC1 notes](https://github.com/dotnet/core/blob/main/release-notes/11.0/preview/rc1/aspnetcore.md)).
  - F3: the in-memory exporter attaches to Host's own tracing and metrics registration from the test (AC-19), and the OTLP endpoint can be set per test through Host configuration, so tests that change it do not share process-wide environment variables.

## Open questions
- None. External review rounds 1 and 2: `reports/spec-review.md`.
