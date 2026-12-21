# Review 1: 0003-debug-logging

Reviewed: `ce629072a3b0029799c4962d5b022c92de8833df..96c91f2`, read-only. The reviewer did not build or run tests; test and one-off results come from `test-1.md`, the test code was checked against the criteria.

**Verdict: approve.** No blocker or major findings, two minor.

## Mechanical checks
| Check | Result |
|---|---|
| `engineering/check-references.ps1` | pass: exit code 0, no violations |
| No `Random.Shared`, `new Random(`, `Guid.NewGuid(`, `DateTime.Now` or `DateTime.UtcNow` in `Domain/` and `Application/` | pass: no match in any `.cs` file of the repository |
| `Domain/` has no `using` of `Infrastructure` or an external library | pass: the folders hold only `.gitkeep` |
| Only Host calls `Add<Context>` | pass: only `src/AiSandBox.Host/Program.cs:40-42` |
| Host code uses no `AiSandBox.UI.Web` type | pass: only the project reference |
| Production `AppException` subtypes take codes from `ErrorCodes` | pass: there are none; the two subtypes are in tests |
| Commands and queries (ADR 0004) | not applicable: no use cases yet |

## Open findings from earlier rounds
None (first round).

## Acceptance criteria
| AC | Evidence | Assessment |
|---|---|---|
| AC-1 | OC-1 | covered; `git check-ignore` confirms that `logs/` is ignored |
| AC-2 | `UnexpectedExceptionIsLoggedTwiceWithTheTraceIdOfTheRequest` | covered: exactly two `ERR`, TraceId, offset, category, JSON, exception type, message and stack frame, status 500 |
| AC-3 | `CommittedLevelsKeepInformationOfOurCodeAndWarningsOfOthers`, `DebugOfOurCodeIsInTheFileAndNotOnTheConsole` | covered; the console check also proves that the capture works |
| AC-4 | `LevelChangedInAppSettingsTakesEffectWhileHostRuns` | covered, on a copy of the committed file |
| AC-5 | OC-2 | covered |
| AC-6 | OC-3 | covered; the committed file has the same values |
| AC-7 | OC-4 (Architect) | covered; the skill text was clarified after the run, all five steps of requirement 6 are still there |
| AC-8 | OC-5 | covered |
| AC-9 | `HostServesRequestsWhenLogFolderCannotBeCreated` | covered; also checks that no log file exists and that the console log works |

## Review focus
- **No production code change:** pass. Under `src/` only `appsettings.json` changed, no new package or project reference. The committed `AiSandBox` level is `Information`.
- **Logging rule against requirement 7 and ADR 0003:** pass. `ApiExceptionHandler` already follows the rule.
- **Skill against requirement 6:** pass, except RV-1. The implementer has the `Skill` tool, the tester already had it, both have the one line.
- **Docs (requirement 9):** pass.
- **Test host:** pass. Every test that starts Host uses `HostFactory`, one host at a time; the console is restored on disposal.
- `spec.md` is unchanged since the base commit.

## New findings

### RV-1, minor: the skill allows an edit that the tester must not make
- **Location:** `.claude/skills/debug-logs/SKILL.md:15`; compare `.claude/agents/tester.md:26-27`.
- **Problem:** the skill says that a missing `Debug` message can be added; for the tester the level in `appsettings.json` is the only allowed edit outside `tests/`. The paragraph also comes after step 5 (restore) and does not say that a new reproduction needs `Debug` switched on and restored again.
- **Why it matters:** a tester that follows the skill changes production code; an agent that adds a message and restarts Host at `Information` sees no `[DBG]` line.
- **Suggested fix:** limit the sentence to the implementer and add "then repeat steps 2 to 5".

### RV-2, minor: a startup failure of Host can be hidden behind a 30 s timeout in every test
- **Location:** `tests/AiSandBox.Host.UnitTests/HostFactory.cs:22-37` and `:51-55`.
- **Problem:** `DisposeAsync` waits until `Log.Logger` is reset, which only happens when Host is disposed. If `Program.cs` throws between `builder.Build()` and `app.RunAsync()`, nothing disposes Host; `DisposeAsync` then waits 30 s and its `TimeoutException` replaces the original exception.
- **Evidence:** derived from the code, not reproduced.
- **Why it matters:** the real cause is hidden, and at 30 s per test the run can exceed the limit of the `verify-build` hook. The tests still fail, so nothing wrong passes.
- **Suggested fix:** confirm with a temporary `throw` after `builder.Build()` in a scratch clone; if confirmed, override `CreateHost` in `HostFactory`: on an exception call `Log.CloseAndFlush()` and rethrow.
