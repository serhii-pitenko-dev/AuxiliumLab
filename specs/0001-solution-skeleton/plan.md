# Plan: 0001-solution-skeleton

Spec: `spec.md` (approved 2026-12-20). Branch: `feature/0001-solution-skeleton` from `main`, merged dependencies: none.

## Decisions
- D-1 **Serving Web.** Host calls `MapStaticAssets()`. The client fallback to `index.html` is the one the Web project emits into its static assets manifest (`StaticWebAssetSpaFallbackEnabled=true` in `AiSandBox.Web.csproj`, the .NET 11 template default). Host does **not** call `MapFallbackToFile`: both together make every client route fail with 500 `AmbiguousMatchException` (seen in the experiment). Alternative that also works: switch the Web property off and call `MapFallbackToFile("index.html")` in Host; rejected as extra code for the same result.
- D-2 **API exclusion.** Host maps `MapFallback("/api/{**path}", ...)` that returns 404 with a one-line comment saying why. It is more specific than the client fallback, so `/api`, `/api/` and `/api/...` never reach the client. It is a routing rule, not a minimal API endpoint in the sense of requirement 5.
- D-3 **OTLP.** Host reads `OTEL_EXPORTER_OTLP_ENDPOINT` from `IConfiguration` and calls `AddOtlpExporter()` for tracing and metrics only when it is not blank. The exporter reads its endpoint and protocol from the same configuration.
- D-4 **MSTest on MTP.** The test project sets `OutputType=Exe` and `EnableMSTestRunner=true`. The `mstest` template does not set them, and `dotnet test` then refuses the project in MTP mode.
- D-5 **First tests come from the implementer.** A test project with no tests exits with code 8, which the `verify-build` hook treats as a failure. The implementer writes the tests for AC-3 and AC-15 (T-6); the tester writes the rest and checks those two.
- D-6 **Web packages.** `Microsoft.AspNetCore.Components.Gateway` from the .NET 11 template is not used: it is not needed when Host serves the client (checked in the experiment).
- ADRs that apply: 0002 (contexts), 0003 (stack, error handling), 0004 (command and query folders). No new ADR.

## New packages, project references, migrations
Latest stable on nuget.org on 2026-12-21; all versions in `Directory.Packages.props`.

| Package | Version | Used by |
|---|---|---|
| `Microsoft.Extensions.DependencyInjection.Abstractions` | 11.0.1 | Simulation, Decision, Statistics |
| `Microsoft.Extensions.Configuration.Abstractions` | 11.0.1 | Simulation, Decision, Statistics |
| `Serilog.AspNetCore` (brings the console sink) | 11.0.1 | Host |
| `OpenTelemetry.Extensions.Hosting` | 1.22.0 | Host |
| `OpenTelemetry.Instrumentation.AspNetCore` | 1.22.0 | Host |
| `OpenTelemetry.Instrumentation.Http` | 1.22.0 | Host |
| `OpenTelemetry.Exporter.OpenTelemetryProtocol` | 1.22.0 | Host |
| `Microsoft.AspNetCore.Components.WebAssembly` | 11.0.1 | Web |
| `MSTest` | 4.5.3 | Host.UnitTests |
| `Microsoft.AspNetCore.Mvc.Testing` | 11.0.1 | Host.UnitTests |
| `OpenTelemetry.Exporter.InMemory` | 1.22.0 | Host.UnitTests |

- Project references: exactly the table in requirement 2.
- Migrations: none.

## Feasibility checks
Experiment on 2026-12-21 in a scratch folder outside the repository: SDK 11.0.101, the package versions above, warnings as errors, `AnalysisMode` Recommended.

| Check (from the spec) | How | Result |
|---|---|---|
| F1: Web is served in the in-memory test host | `WebApplicationFactory`, 11 route cases: `/`, `/some/client/route`, `/apiary`, `/a.b/c`, HEAD, `/api`, `/api/`, `/api/unknown`, `/api/a.js`, `/missing.js`, `/api/health`; five of them repeated under `dotnet run` | confirmed |
| F2: the API exclusion holds with Web's own fallback endpoint | same cases with `StaticWebAssetSpaFallbackEnabled=true` | confirmed, only without `MapFallbackToFile` in Host (D-1) |
| F3: in-memory exporter attaches to Host's registration; endpoint set per test | `ConfigureOpenTelemetryTracerProvider` / `ConfigureOpenTelemetryMeterProvider` in `ConfigureTestServices`; `UseSetting("OTEL_EXPORTER_OTLP_ENDPOINT", ...)` | confirmed; needs the test design in TT-4 and TT-5 (20 of 20 runs green with it, unstable without it) |
| A2: MSTest 4 on MTP v2 | MSTest 4.5.3 resolved Microsoft.Testing.Platform 2.5.3; `dotnet test --project` ran | confirmed with D-4 |
| A3: Serilog and OpenTelemetry on `net11.0` | built with 0 warnings and ran | confirmed |

## Integrations
| Integration | Protocol | Contract (.proto file / endpoint) |
|---|---|---|
| None | - | - |

## Implementation tasks (implementer)
| Id | Context / layer | Task | Files | Serves | Depends on |
|---|---|---|---|---|---|
| T-1 | Solution | Build settings of requirement 1. Keep the `.review/` entry when adding the standard `.gitignore`. | `AiSandBox.slnx`, `global.json`, `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`, `.gitignore` | AC-1, AC-16, AC-17, AC-23 | - |
| T-2 | SharedKernel | `AppException`, `ErrorCodes` (requirement 4). | `src/AiSandBox.SharedKernel/` | AC-15 | T-1 |
| T-3 | Simulation, Decision, Statistics | Projects, folders (`.gitkeep` in empty ones), `<Context>Module` (requirement 3). | `src/AiSandBox.{Simulation,Decision,Statistics}/` | AC-14, AC-18 | T-2 |
| T-4 | Api.Contracts, Web | `HealthDto`; Web project with the home page (requirement 7, D-1, D-6). Remove template samples that are not used. | `src/AiSandBox.Api.Contracts/`, `src/AiSandBox.Web/` | AC-4, AC-8, AC-9 | T-2 |
| T-5 | Host | Pipeline of requirements 5 and 6 (D-1, D-2, D-3): health controller, Serilog, OpenTelemetry, exception handler, context modules, launch profile on port 5080. | `src/AiSandBox.Host/` | AC-3 to AC-7, AC-10, AC-19, AC-20, AC-24, AC-25 | T-3, T-4 |
| T-6 | Host.UnitTests | Test project (D-4) with the tests for AC-3 and AC-15 (D-5). | `tests/AiSandBox.Host.UnitTests/` | AC-2, AC-3, AC-15 | T-5 |
| T-7 | Engineering | Reference checker (requirement 8). Reads the `.csproj` files as XML, does not build. | `engineering/check-references.ps1` | AC-11, AC-12, AC-13 | T-1 |

## Process and doc tasks (Architect)
Done by the Architect in the implement stage, because they change the workflow the subagents run under.

| Id | Task | Files | Serves | Depends on |
|---|---|---|---|---|
| T-8 | Call the checker from the hook, preflight (`references` line) and the Architect's recheck. | `.claude/hooks/verify-build.ps1`, `.claude/skills/architect/scripts/preflight.ps1`, `stages/preflight.md`, `stages/implement.md`, `stages/batch.md` | AC-21, AC-22 | T-7 |
| T-9 | Remaining doc updates of requirement 11. | `docs/architecture/overview.md`, `docs/adr/0001-agentic-development-workflow.md`, `CLAUDE.md`, `.claude/agents/reviewer.md`, `.claude/rules/tests.md` | requirement 11 | T-7 |

## Test tasks (tester)
All in `tests/AiSandBox.Host.UnitTests`, through `WebApplicationFactory<Program>`.

| Id | Kind | Covers | Notes |
|---|---|---|---|
| TT-1 | in-process | AC-3, AC-15 | Check the implementer's tests against the spec; extend them if a case is missing. |
| TT-2 | in-process | AC-4, AC-7 | One data row per path. For client routes also check that the framework script named in the returned page loads with 200. For HEAD compare `Content-Type` with the GET. |
| TT-3 | in-process | AC-5, AC-6 | Throwing controller lives in the test assembly and is added with `AddApplicationPart`. |
| TT-4 | in-process | AC-19 | In-memory exporter on Host's own registration (F3). The test server returns the response before the server activity ends: repeat `ForceFlush` and check until both items are there, with a time limit. No fixed delays. |
| TT-5 | in-process, loopback | AC-24 | Start the factory with `UseKestrel(0)`: Kestrel waits for the active request on shutdown, the in-memory server does not, and the trace is lost. After disposing the factory, poll the receiver with a time limit: the factory can return before the last export ends. No `ForceFlush` here, the criterion is about shutdown. |
| TT-6 | in-process | AC-20 | Two cases: endpoint unset, endpoint on a closed local port. Set it with `UseSetting`, never through process environment variables. |

TT-4 and TT-5 are marked `[DoNotParallelize]`. The tester runs the whole suite 10 times and reports the count of green runs.

## One-off checks (tester)
Checks that change files run in a disposable clone in the scratch folder, never in the working copy.

| Id | Covers | Command or steps | Expected |
|---|---|---|---|
| OC-1 | AC-1, AC-2, AC-23 | Clean clone: `dotnet build AiSandBox.slnx`; `dotnet test --solution AiSandBox.slnx`; `git status --short`; then `preflight.ps1` | 0 warnings, 0 errors; more than 0 tests, all passed, none skipped; empty status; preflight shows the same test count |
| OC-2 | AC-10 | `dotnet run --project src/AiSandBox.Host`, then `GET /api/health` | One request line with method, path, 200, elapsed time |
| OC-3 | AC-11 | `pwsh -NoProfile -File engineering/check-references.ps1` | No output, exit 0 |
| OC-4 | AC-12, AC-13 | Clone: add Simulation -> Decision, run the checker without building; separately add `src/AiSandBox.Extra` | Violation line with the names; exit 1 in both cases |
| OC-5 | AC-14 | List the exported types of the three context assemblies by reflection | Only `<Context>Module` in each |
| OC-6 | AC-16 | Search `*.csproj` for `PackageReference` with `Version` | Nothing found |
| OC-7 | AC-17 | Clone: add an async Host method that does not pass its `CancellationToken` on; build | Build fails with CA2016 |
| OC-8 | AC-18 | `dotnet sln AiSandBox.slnx list`; `dotnet list <project> reference` for each project; `git ls-files src` | Equal to requirement 2; the folders of requirement 3 are in git |
| OC-9 | AC-21 | Clone with a committed failing test: run `verify-build.ps1` with an implementer payload on stdin, then `preflight.ps1` | Hook exits 2 with the test failure; `unit-tests: FAIL` with the test name |
| OC-10 | AC-22 | Clone with a committed Decision -> Statistics reference: the hook, `preflight.ps1`, the recheck command of `stages/implement.md` | Hook exits 2 with the violation line; `references: FAIL` naming the reference; the recheck reports the same line |
| OC-11 | AC-25 | Receiver on `http://localhost:4318`, endpoint unset, protocol `http/protobuf`: run Host, send requests, stop it gracefully | The receiver gets nothing. Control run with the endpoint set to the receiver: it gets a trace |

## Manual checks (user)
| Covers | Steps | Expected |
|---|---|---|
| AC-8 | Run `dotnet run --project src/AiSandBox.Host`, open `http://localhost:5080/` | The page shows `API: Healthy` |
| AC-9 | Same page: F12, Network tab, block the request URL `/api/health`, reload | The page shows `API: unavailable` |

## Review focus (reviewer)
- Host: one exception handler; nothing about the exception leaks into the 500 body; no minimal API endpoint apart from the 404 rule of D-2; no Web type used in Host code.
- Contexts: only the module class is public; the abstraction packages are used only by it.
- Telemetry is registered once in Host; tests attach to it and do not build a second pipeline.
- Tests have no fixed delays and set no process environment variables.
- The checker's table equals requirement 2 plus the two rules for later projects, nothing broader.
- Every rule switched off in `.editorconfig` has a reason.

## Risks
- `AnalysisMode` Recommended with warnings as errors may flag framework patterns (for example underscores in test names). Fix the code first; switching a rule off follows requirement 1.
- Telemetry tests depend on shutdown timing. TT-4 and TT-5 describe the design that was stable; the 10 repeated runs check it.
- T-8 changes the hook that checks the implementer. It is done after the implementer has returned, and OC-9 and OC-10 test it.
