# Test report 1: 0001-solution-skeleton

All `test` and `one-off` criteria pass. No defects. AC-8 and AC-9 are left for the user.

- Suite: 21 test cases (6 from the implementer, 15 new). **10 of 10 consecutive whole-suite runs green**, 21 passed and 0 skipped each time (`dotnet test --solution AiSandBox.slnx --no-build`).
- Environment: SDK 11.0.101, Windows 11. The disposable clones contained the new tests, committed there. Nothing is committed in the working copy.

## Coverage
| AC | Method | Test or check | Result |
|---|---|---|---|
| AC-1 | one-off | OC-1 | pass |
| AC-2 | one-off | OC-1 | pass |
| AC-3 | test | `HealthEndpointTests.GetHealthReturnsHealthyStatus` | pass |
| AC-4 | test | `ClientRoutingTests.ClientRouteReturnsClientPageWithLoadableScript` (4 paths), `HeadOnClientRouteReturnsHeadersOfGetAndEmptyBody` | pass |
| AC-5 | test | `ErrorHandlingTests.AppExceptionReturnsBadRequestWithItsCode` | pass |
| AC-6 | test | `ErrorHandlingTests.OtherExceptionReturnsServerErrorWithoutDetails` | pass |
| AC-7 | test | `ClientRoutingTests.UnknownApiPathOrFileReturnsNotFound` (4 paths) | pass |
| AC-8 | manual | - | for the user |
| AC-9 | manual | - | for the user |
| AC-10 | one-off | OC-2 | pass |
| AC-11 | one-off | OC-3 | pass |
| AC-12 | one-off | OC-4 | pass |
| AC-13 | one-off | OC-4 | pass |
| AC-14 | one-off | OC-5 | pass |
| AC-15 | test | `AppExceptionTests.ConstructorThrowsWhenCodeIsBlank` (4 values), `ConstructorKeepsCode` | pass |
| AC-16 | one-off | OC-6 | pass |
| AC-17 | one-off | OC-7 | pass |
| AC-18 | one-off | OC-8 | pass |
| AC-19 | test | `TelemetryTests.HealthRequestIsTracedAndMeasuredByHostRegistration`; proof of failure below | pass |
| AC-20 | test | `TelemetryTests.HealthIsServedWithoutReachableEndpoint` (unset, closed port) | pass |
| AC-21 | one-off | OC-9 | pass |
| AC-22 | one-off | OC-10 | pass |
| AC-23 | one-off | OC-1 | pass |
| AC-24 | test | `TelemetryTests.ShutdownExportsTraceToConfiguredEndpoint` | pass |
| AC-25 | one-off | OC-11 | pass; see the note on `dotnet run` |

TT-1: the implementer's tests for AC-3 and AC-15 cover the spec; no change was needed.

## Proof that the AC-19 test can fail
One registration removed from Host's `Program.cs` per disposable clone, then `dotnet build AiSandBox.slnx` and `dotnet test --solution AiSandBox.slnx --no-build`.

| Removed | Result |
|---|---|
| `.WithTracing(...)` | exit 2, 2 of 21 failed: the AC-19 test ("Host registers no tracing.") and the AC-24 test (the receiver got only `/v1/metrics`) |
| `.WithMetrics(...)` | exit 2, 1 of 21 failed: the AC-19 test ("Host registers no metrics.") |

## One-off checks
| Id | Command | Result |
|---|---|---|
| OC-1 | Clean clone: `dotnet build AiSandBox.slnx`; `dotnet test --solution AiSandBox.slnx`; `git status --short`; `preflight.ps1` | 0 warnings, 0 errors; total 21, succeeded 21, failed 0, skipped 0; empty status; `unit-tests: OK (baseline green: 21 tests in 1 projects)`, `references: OK` |
| OC-2 | `dotnet run --no-build --project src/AiSandBox.Host`, 4 requests | 4 lines, one per request, e.g. `[10:01:01 INF] HTTP GET /api/health responded 200 in 17.4584 ms` |
| OC-3 | `pwsh -NoProfile -File engineering/check-references.ps1` (clean clone) | No output, exit 0 |
| OC-4 | Same command, no build, after each change | `AiSandBox.Simulation: unexpected reference to AiSandBox.Decision`, exit 1; `AiSandBox.Extra: project is not in the allowed table`, exit 1 |
| OC-5 | Public types, nested ones included, read from the metadata of the three built assemblies (`System.Reflection.Metadata`) | Only `SimulationModule`, `DecisionModule`, `StatisticsModule` |
| OC-6 | Search for `Version` in all 8 `*.csproj` | Nothing found |
| OC-7 | Host method calling `Task.Delay(1)` without its token; `dotnet build AiSandBox.slnx` | Build failed, 1 error: CA2016 |
| OC-8 | `dotnet sln AiSandBox.slnx list`; `dotnet list <project> reference` for each; `git ls-files src` | Exactly the 8 projects and the references of requirement 2; the 5 folders are in git for each of the 3 contexts |
| OC-9 | Committed failing test `AlwaysFails`; `verify-build.ps1` (implementer payload), then `preflight.ps1` | Hook exit 2 with `failed AlwaysFails` and its message; `git: OK`, `unit-tests: FAIL` followed by `failed AlwaysFails` |
| OC-10 | Committed Decision -> Statistics; hook 4 times with one `agent_id`, `preflight.ps1`, then build and checker as in `stages/implement.md` | Hook exit 2 three times with `AiSandBox.Decision: unexpected reference to AiSandBox.Statistics`, 4th time exit 0 (its limit); `git: OK`, `references: FAIL` with the same line; the recheck prints the same line, exit 1 |
| OC-11 | Receiver on `http://localhost:4318`, protocol `http/protobuf`; 4 requests to Host, graceful stop, Host exit code 0 | See below |

The hook run on the unchanged clean clone (control for OC-9 and OC-10) gave exit 0.

### OC-11 detail
| Host started with | Endpoint | Received from Host | Received from the `dotnet` CLI |
|---|---|---|---|
| `AiSandBox.Host.exe` | unset | nothing | - |
| `AiSandBox.Host.exe` | `http://localhost:4318` | 1 trace, 1 metrics request | - |
| `dotnet run` | unset | nothing | 2 trace, 2 metrics requests |
| `dotnet run` | `http://localhost:4318` | 1 trace, 1 metrics request | 2 trace, 2 metrics requests |

With `dotnet run` and the protocol variable set, the .NET CLI sends its own telemetry to port 4318 (`service.name` in the payload is `dotnet-cli`). It is not Host's and not a defect. Whoever repeats this check should run `AiSandBox.Host.exe` directly or look at `service.name`.

## Test design notes
- TT-4 and TT-5 follow the plan's design and are `[DoNotParallelize]`. Both poll with a 30 s limit; the pause between polls is 20 ms.
- The AC-24 receiver uses `HttpListener`, not ASP.NET Core: Host's process-wide telemetry would also trace a second ASP.NET Core server. The test accepts only a `/v1/traces` body that contains `url.path` and `/api/health`, so the test client's own span does not count.
- The "unset" case of AC-20 sets nothing, so it relies on `OTEL_EXPORTER_OTLP_ENDPOINT` not being set on the machine that runs the tests.

## Findings
- Open findings from earlier rounds: none (round 1).
- New defects: none, in production code or in tests.

## Environment problems
None. No criterion is blocked.

## Manual checks for the user
| AC | Steps | Expected |
|---|---|---|
| AC-8 | Run `dotnet run --project src/AiSandBox.Host`, open `http://localhost:5080/` | The page shows `API: Healthy` |
| AC-9 | On the same page: F12, Network tab, block the request URL `/api/health`, reload | The page shows `API: unavailable` |

## Files
- New: `ClientRoutingTests.cs`, `ErrorHandlingTests.cs`, `TelemetryTests.cs` in `tests/AiSandBox.Host.UnitTests/`.
- Unchanged: production code, spec, plan, the implementer's tests and the test project file.
- The processes started for the checks are stopped, ports 5080 and 4318 are free, and the clones are deleted.
