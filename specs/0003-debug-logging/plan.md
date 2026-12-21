# Plan: 0003-debug-logging

Spec: `spec.md` (approved 2026-12-21). Branch: `feature/0003-debug-logging` from `main`, merged dependencies: none (0001 is in `main`).

## Decisions
- D-1 **Configuration only.** `appsettings.json` gets the levels and a second sink; `Program.cs` does not change (requirement 5, confirmed by the experiment). `WriteTo` changes from a list to named entries (`Console`, `File`), so tests and one-off checks can override one setting by name (`Serilog:WriteTo:File:Args:path`).
- D-2 **Levels.** `Default` `Warning`; overrides `AiSandBox` `Information`, `Microsoft.Hosting.Lifetime` `Information` (start and stop messages), `Serilog.AspNetCore.RequestLoggingMiddleware` `Information` (request line). The console sink has `restrictedToMinimumLevel` `Information`.
- D-3 **Line format.** `{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] [{TraceId}] {SourceContext} {Message:lj} {Properties:j}{NewLine}{Exception}`
- D-4 **Tests that start Host do not run in parallel.** `AddSerilog` stores the logger in the process-wide `Log.Logger`: with parallel hosts all lines go to the file of the host that started last, and the file of one host can stay locked (seen in the experiment). `preserveStaticLogger: true` would solve it but is production code, which requirement 5 excludes. So `AiSandBox.Host.UnitTests` changes from `Parallelize` to `[assembly: DoNotParallelize]` with a comment giving the reason.
- D-5 **Test host.** One class derived from `WebApplicationFactory<Program>` in `Host.UnitTests` replaces the direct use everywhere: it sends the log to its own temporary folder and deletes the folder when it is disposed. The path is set with `ConfigureAppConfiguration` and an in-memory source. Not with `UseSetting`: on .NET 11 it goes through the command line provider, which also returns an empty value for the parent section, and Serilog then drops the sink (seen in the experiment).
- ADRs that apply: 0003 (logging). No new ADR.

## New packages, project references, migrations
- None. `Serilog.Sinks.File` 7.0.0 comes with `Serilog.AspNetCore` 11.0.1.

## Feasibility checks
Experiment on 2026-12-21 in a scratch clone.

| Check (from the spec) | How | Result |
|---|---|---|
| F1: AC-4 with the in-memory test host and a temporary `appsettings.json` | copy of the committed file in a temporary folder, `UseContentRoot(<folder>)`; level changed to `Debug` and back by rewriting the file | confirmed: each change took effect after about 0.3 s; only the middle `Debug` message is in the file, all three `Information` messages are, no `Microsoft.*` `Debug` message; the committed file is not touched |
| Own log folder per test host, removed afterwards | 8 test hosts in sequence and in parallel | confirmed in sequence, fails in parallel (D-4) |

## Integrations
| Integration | Protocol | Contract (.proto file / endpoint) |
|---|---|---|
| None | - | - |

## Implementation tasks (implementer)
| Id | Context / layer | Task | Files | Serves | Depends on |
|---|---|---|---|---|---|
| T-1 | Host | Serilog configuration of requirements 1 to 3 (D-1 to D-3). | `src/AiSandBox.Host/appsettings.json` | AC-1 to AC-6, AC-9 | - |
| T-2 | Host.UnitTests | Test host (D-5), used by every existing test that starts Host; no parallel tests (D-4). | `tests/AiSandBox.Host.UnitTests/` | AC-8, requirement 8 | T-1 |

`logs/` and `*.log` are already ignored by `.gitignore`.

## Process and doc tasks (Architect)
| Id | Task | Files | Serves |
|---|---|---|---|
| T-3 | Skill `debug-logs` (requirement 6); `Skill` tool for the implementer; one line for the implementer and the tester on when to use it. | `.claude/skills/debug-logs/SKILL.md`, `.claude/agents/{implementer,tester}.md` | AC-7 |
| T-4 | Logging rule (requirement 7), test host rule (D-4, D-5), docs (requirement 9). | `.claude/rules/{shared,tests}.md`, `docs/architecture/overview.md`, `CLAUDE.md` | requirements 7 to 9 |

## Test tasks (tester)
In `tests/AiSandBox.Host.UnitTests`, with the test host of T-2.

| Id | Kind | Covers | Notes |
|---|---|---|---|
| TT-1 | in-process | AC-2 | The throwing controller of `ErrorHandlingTests` can be reused. Read the file with `FileShare.ReadWrite`: Host still has it open. The request line is written after the response: poll with a time limit, no fixed delays. |
| TT-2 | in-process | AC-3 | Two hosts, one after the other: committed levels, and `AiSandBox` at `Debug`. Loggers come from the host's `ILoggerFactory`. Capture the console with `Console.SetOut` and restore it. |
| TT-3 | in-process | AC-4 | As in F1. Wait for a change by polling `ILogger.IsEnabled(LogLevel.Debug)` with a time limit. |
| TT-4 | in-process | AC-9 | For example a path below an existing file. |

Run the unit tests 5 times and report the green runs.

## One-off checks
Checks that change files run in a disposable clone in the scratch folder, never in the working copy.

| Id | Covers | Run by | Command or steps | Expected |
|---|---|---|---|---|
| OC-1 | AC-1 | tester | `dotnet run --project src/AiSandBox.Host` from the root, `GET /api/health`; stop only this process; `git status --short` | request line with a TraceId in `src/AiSandBox.Host/logs/host-<date>.log`; no new files |
| OC-2 | AC-5 | tester | Host in a disposable folder, committed file settings with only `fileSizeLimitBytes` lowered; 12 older `host-<yyyyMMdd>.log` files and one file with another name | the newest 10 `host-*.log` files remain; the other file is untouched |
| OC-3 | AC-6 | tester | read the committed `appsettings.json` | `104857600`, `Day`, 10, `AiSandBox` `Information` |
| OC-4 | AC-7 | Architect | clone with a planted bug in one endpoint that only a `Debug` message shows, and another local change in `appsettings.json`; an implementer fixes it with the skill. Second part: a symptom whose cause is not in the log | the cause comes from the log; the diff of `appsettings.json` is the same as before; in the second part the level is restored too |
| OC-5 | AC-8 | tester | after the unit tests: look for `host-*.log` in `src/AiSandBox.Host/logs/`, the test output folders and the temporary folder. Delete the log of OC-1 first, or compare times | none from the tests |

## Manual checks (user)
| Covers | Steps | Expected |
|---|---|---|
| None | | |

## Review focus (reviewer)
- No production code change; the committed level is `Information`.
- The logging rule and the skill say the same as requirements 6 and 7 and do not contradict ADR 0003.
- No test starts Host without the test host; none sets process-wide state that it does not restore.

## Risks
- Tests in sequence take longer than in parallel; acceptable while there are few.
- The skill and the agent definitions can be cached for a running session; OC-4 then gives the implementer the path of the skill file.
- 0002 is developed on its own branch: its tests clear all configuration sources and so write no log file. After both are merged, check the unit tests once.
