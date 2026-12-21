# Test 1: 0003-debug-logging

Tested on `acc3317` plus the new file `tests/AiSandBox.Host.UnitTests/LoggingTests.cs` (5 tests). No defects found; AC-7 is still open (Architect).

Unit tests: 6 runs, each 26 of 26 green (21 baseline + 5 new), about 12 to 13 s per run. No regression.

## Coverage

| Criterion | Method | Test or check | Result |
|---|---|---|---|
| AC-1 | one-off | OC-1 | pass |
| AC-2 | test | TT-1: `UnexpectedExceptionIsLoggedTwiceWithTheTraceIdOfTheRequest` | pass |
| AC-3 | test | TT-2: `CommittedLevelsKeepInformationOfOurCodeAndWarningsOfOthers`, `DebugOfOurCodeIsInTheFileAndNotOnTheConsole` | pass |
| AC-4 | test | TT-3: `LevelChangedInAppSettingsTakesEffectWhileHostRuns` | pass |
| AC-5 | one-off | OC-2 | pass |
| AC-6 | one-off | OC-3 | pass |
| AC-7 | one-off | OC-4 | for the Architect |
| AC-8 | one-off | OC-5 | pass |
| AC-9 | test | TT-4: `HostServesRequestsWhenLogFolderCannotBeCreated` (also checks that the console log keeps working, requirement 1) | pass |

The new tests can fail: in a scratch clone I made six wrong changes to `appsettings.json`, one at a time, and each made at least one of the tests for AC-2 to AC-4 fail (default level `Information`; no TraceId; no console minimum level; no request line override; no exception and no JSON properties; `AiSandBox` at `Debug`). The AC-9 test was not checked this way.

## One-off checks
- **OC-1**: `dotnet run --project src/AiSandBox.Host` from the root, `GET /api/health` gave 200. `src/AiSandBox.Host/logs/host-20261221.log` has the start messages and `[INF] [08fd77395ba7e555c41cd0bf723b0ac4] Serilog.AspNetCore.RequestLoggingMiddleware HTTP GET /api/health responded 200`. `git status --short` listed only my new test file. Host was stopped by its process id; the log and its folder are deleted.
- **OC-2**: Host built from the clone, run in a scratch folder with the committed settings and only `fileSizeLimitBytes` lowered to 5000; 12 older files `host-20261201.log` to `host-20261212.log` and `other.log`. After about 150 requests there were 6 files of today (`host-20261221.log`, `_001` to `_005`) and the newest 4 older ones: 10 in total. `other.log` is unchanged.
- **OC-3**: `git show HEAD:src/AiSandBox.Host/appsettings.json`: `fileSizeLimitBytes` 104857600, `rollingInterval` `Day`, `retainedFileCountLimit` 10, `AiSandBox` `Information`.
- **OC-5**: after the 6 test runs and before OC-1: no `src/AiSandBox.Host/logs/`, no `host-*.log` in the repository, no `aisandbox-host-*` folder in the temporary folder. The temporary folder has 7 `host-20261221*.log` files under `claude/s/370388654529/scratchpad`; they were there before the 5 runs, in the scratch folder of another session.

## For the Architect
- **OC-4 (AC-7)**: clone with a planted bug in one endpoint that only a `Debug` message shows, and another local change in `appsettings.json`; an implementer fixes it with the skill. Second part: a symptom whose cause is not in the log. Expected: the cause comes from the log; the diff of `appsettings.json` is the same as before; in the second part the level is restored too.

## Findings and problems
- Open findings from earlier rounds: none.
- New defects: none.
- Environment problems: none.
- Denied commands: none.
- Manual checks for the user: none.

## OC-4 (AC-7), run by the Architect: pass
Disposable clone with two planted bugs and another local change in `appsettings.json` (`AllowedHosts`); Host from the clone on port 5099. An implementer subagent, told only the symptoms, worked with the skill. A watcher recorded every change of the file.

| Part | Symptom | Cause found in | Level (watcher) | `appsettings.json` diff afterwards |
|---|---|---|---|---|
| 1 | `GET /api/grid/cells?width=4&height=3` gives 0 instead of 12 | the log: `Grid limit height is 0, limits file <path>`; the code names neither the value nor the file | `Debug` 17:47:40, `Information` 17:47:56 | same as before |
| 2 | `GET /api/grid/border?width=4&height=3` gives 14 instead of 10 | not in the log (no `Debug` line on this path); in the code | `Debug` 17:48:20, `Information` 17:48:33 | same as before |

Both fixes were built and run by the Architect: 12 and 10. Limits: both endpoints are in one small file, so part 2 was not a blind investigation. The implementer's remarks on the skill (what a missing `[DBG]` line means, where the TraceId comes from, when to restore, restart after new code) were added to the skill as clarifications; its steps did not change.
