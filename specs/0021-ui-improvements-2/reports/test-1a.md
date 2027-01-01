# Test round 1, slice 1: part T

Tested: commit `a068dfe` plus one new, uncommitted file, `tests/AiSandBox.IntegrationTests/DatabaseTemplateTests.cs`. Before part T: `e6fb12a`.

**Result: AC-45, 46, 47, 50 and the parts of AC-48 and 51 tested here pass. One minor finding (TD-1). AC-49 is at risk, see *For the architect*.**

## Coverage
| Criterion | Method | Tests or check | Result |
|---|---|---|---|
| AC-45 | test | `DatabaseTemplateTests`, 4 tests | pass |
| AC-46 | one-off (OC-1) | migration that throws, 2 classes | pass |
| AC-47 | one-off (OC-2) | lists of tests, diff | pass |
| AC-48, refusals | one-off (OC-3) | 6 broken copies | pass |
| AC-48, three full runs; each project alone after a clean build | one-off | not part of this slice | for the Architect |
| AC-49 | one-off (OC-4) | not part of this slice | for the Architect |
| AC-50 | one-off (OC-5) | 19 cases | pass, with TD-1 |
| AC-51 | one-off (OC-5) | rules read; `batch.ps1 merge` tried | pass |

## TT-1 (AC-45)
- `CopyIsEqualToADatabaseThatTheRunnerHasMigrated`: columns, constraints, indexes, views, triggers, functions, next ids, all rows with the migration history; compared again after the same rows were added to both. There are no views today; the query takes them when there are.
- `RowsAndTablesOfOneCopyAreNotInAnother`: rows and changed tables of one copy are not in another one or in a later one.
- `RunnerRunsOnceForAllThatAsk`: own server; the first caller gives up, 8 ask at once, 2 later. The history rows of all 10 copies have the same transaction ids, there is one template, and it accepts no connection.
- `ReadOnlyAndStoppedServerOfAClassDoesNotDisturbTheOthers`: an open transaction and new copies on the shared server work while another server is read-only and then stopped.
- The tests notice errors. In a scratch copy: runner per caller, 1 of 4 fails; template left open, 1 fails; one database for all, all 4 fail.

## One-off checks
Local clones in the scratch folder, no worktree. *Stand-in*: a `dotnet` placed first in `PATH`.

**OC-1.** New migration that throws, with the whole connection string in its message. `dotnet test --project tests/AiSandBox.IntegrationTests --no-build --filter "ClassName~SeriesRequestKeyTests|ClassName~PresetStorageTests"`: exit code 2, 15 of 15 failed, 0 skipped. All 15 have the output of the runner and name the same template, so it ran once. The password is replaced by `***`; no password of the form `pw-...` is in the output.

**OC-2.** `--list-tests json` on both commits:
- Integration tests: 253 before; 253 after without the 4 new ones (230 + 23), the same names and data rows, each as often as before. The lists have no class names; that no test changed its class comes from the diff.
- Unit tests: the 6 lists are identical (3,089).
- Diff of the tests: only preparation, namespace, place, comments, and `Token` passed as a parameter. No assertion, size, seed or limit of time changed. The limit of the migration runner is still 1 minute; when it is reached, the run now returns exit code -1 with its output instead of throwing.

**OC-3, refusals.** The older pass and the first three rows have real test output: the stand-in only added a filter (a few classes per project, 112 tests) and ran one project at a time. Each broken commit follows the older pass.

| Broken copy | `run`, `check`, `merge` | Reason given |
|---|---|---|
| Failing data row in the heavy project | refuse | exit code 2; 1 of 112 failed; project has not passed |
| Skipped data row in the heavy project | refuse | 1 skipped; project has not passed |
| Heavy project without a test | refuse | project has not passed with all its tests |
| Project deleted with its line in the solution | refuse | is missing |
| Left out of the solution only | refuse | is not in the solution |
| Run killed, on the commit that had the pass | `check`, `merge` refuse, also after a later commit with documents only | not finished |

`check` before the new run refused too in the first five. In the third row the only reason is the missing line of the project: neither the exit code nor the totals showed it.

**OC-5, AC-50.** Real script, build and lists of tests. The test runs were a stand-in that only recorded the call, except in the two failing cases. "Both" = both integration projects completely.

| Change | `-Classes` | Started |
|---|---|---|
| UI | - | UI.Web, Host |
| `Decision` | one class of each project | Decision, Host, Integrations.AI, the two classes |
| `Decision` | - | Decision, Host, Integrations.AI, both |
| `SharedKernel` | `MigrationRunnerTests` | all 6 unit test projects, the class |
| `tests/Shared/VisionCases.cs` | - | Host, Simulation, UI.Web (all that link it) |
| `tests/Shared/ScriptedTrainer.cs` | `TrainingOverGrpcTests` | Integrations.AI, the class |
| `tests/Shared/Integration/SeriesHost.cs` | - | both |
| `brain-cases.md` | - / `GoRightTests` | Host, both / Host, the class |
| Integration test | - / its class | both / the class |
| New uncommitted integration test | - / its class | both / the class |
| UI and `Statistics` | `SeriesFiguresTests` | UI.Web, Host, Statistics, the class |
| `global.json` | - | all 8 completely |
| Only documents | - | nothing |
| Unknown class | `NoSuchTests` | exit code 1 |
| Failing new unit test (real) | - | Statistics, exit code 1 |
| Failing new integration test (real) | its class | the class, exit code 1 |

The output names project, class and reason each time. After every change `check` and `merge` refused although an older pass existed; for the two real failing cases `merge` refused already because `main` had moved on in the clone. After documents only, both accepted.

**OC-5, AC-51.** Read from *implement* to the merge: `CLAUDE.md`, `tests.md`, `implementer`, `tester`, `SKILL.md`, stages `implement`, `test`, `review`, `batch`. Only `stages/review.md`, *Full run*, starts it, by the main session, with the repetition after a failure; `batch.md` points there. `batch.ps1 merge` refused a finished feature without a run, with a pass only of its base, with a failed run and with a really killed run. With a pass and a later commit of documents it merged. The failed run and the pass were stand-ins that printed the saved real output.

## Test runs
In the working copy, one project after the other, `dotnet test --project <project> --no-build`, exit code 0 each:

| Project | Passed | Failed | Skipped | Duration |
|---|---|---|---|---|
| `AiSandBox.IntegrationTests` | 234 | 0 | 0 | 7 min 41 s |
| `AiSandBox.Heavy.IntegrationTests` | 23 | 0 | 0 | 7 min 31 s |
| Unit tests, 6 projects | 3,089 | 0 | 0 | - |

- The durations are no measurement: a game and my checks in the clones ran at the same time.
- `full-tests.ps1 affected` was not run in the working copy. Part T changes the solution, so it would start all 8 projects at once, against the limit of 2 test processes. The runs above are the same projects, all complete. If `affected passed` needs the script itself, it is still open.

## Findings
| Id | Severity | Where | Summary |
|---|---|---|---|
| TD-1 | minor | `engineering/full-tests.ps1`, `affected` | A changed integration test is not run when only another class is named |

**TD-1** (requirement 39, AC-50). Steps: change `SeriesRequestTests.cs`, run `affected <base> -Classes GoRightTests`. Expected: the changed test runs, or the script says that its class is not named. Actual: only `GoRightTests` runs and the script reports that the affected tests passed. The spec makes the caller responsible for naming changed classes, and the full run at the end still finds an error, so minor.

## Environment problems
None.

## For the architect
- **AC-49 is at risk.** The two projects took 7 min 41 s and 7 min 31 s one after the other. At the same time in a full run they can hardly be faster than the longer one, and half of the 15 minutes that the plan expects before part T is 7 min 30 s. The computer was not idle, so this decides nothing.
- `TODO-MEASURE` in `.claude/agents/implementer.md` still waits for the measurement.

## Manual checks for the user
None in part T.
