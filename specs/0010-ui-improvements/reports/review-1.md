# Review report 1: 0010-ui-improvements

**Verdict: approve.** No blocker, no major finding, 2 new minor ones. The review is complete: every mechanical check ran.

- Reviewed commit: `382babc70e1de897e12b1d97b7284aa5e0e10b55`. Diff from base `9fb680cc25812873b817a33140e8c12f927b8b76`, whole feature.
- `src`, `docs` and `.claude` have not changed since `fbd9039`, the commit that the tester and the Architect checked.

## Mechanical checks
| Check | Result |
|---|---|
| `engineering/check-references.ps1` | pass, exit code 0. No project file changed |
| `Random.Shared`, `new Random(`, `Guid.NewGuid(`, `DateTime.Now`/`UtcNow` in `Domain/` and `Application/` | none |
| `using` in `Domain/` | only `System`, `SharedKernel` and own `Contracts`. No `Infrastructure`, no external library |
| Callers of the `Add<Context>` methods | only `Host/Program.cs` and `Migrations/Program.cs` |
| Types of `AiSandBox.UI.Web` in Host code | none, only the project reference |
| `AppException` subtypes | all 23 files take their code from `ErrorCodes`. The feature adds none |

## Open findings from earlier rounds
- TD-1 (minor, known): not examined again, stays as it is.

## New findings

**R-1 (RV-1), minor. A locked speed or pause does not say why it is locked when it has a wrong value.**
- Location: `src/AiSandBox.UI.Web/Features/Sandbox/Player/PaceFields.razor:49-60` and `:105-108`.
- Problem: type 99 in *Steps per second*, then switch on *As fast as possible*. The field is locked and shows only "Must be 1 to 50."; "Not used: as fast as possible" is neither under the field nor in the tooltip. MudBlazor shows the error instead of the helper text. Reproduced with a bUnit probe for the speed in the settings of Run. The pause has the same code.
- Why it matters: requirement 1 says that the reason why a field cannot be used is always there, also for a screen reader. `LimitedNumberField` and `PathField` handle this case by adding the reason to the error; `PaceFields` does not.
- The effect is small: the wrong value is not used and the switch stands next to the field. AC-3 names only the database and the model.
- Suggested fix: append `LockedReason` to the error while `Pace.IsFastest`, as `LimitedNumberField.GetError` does, with a test case "wrong value, then locked".

**R-2 (RV-2), minor. Unused parameter.**
- Location: `src/AiSandBox.UI.Web/Shell/BusyIconButton.razor:3` and `:21`.
- Problem: nobody sets `Class`. Both uses are in `EpisodeSettingsFields.razor`.
- Suggested fix: remove it.

## Review focus

**A live run never waits for a reader of the explored cells: confirmed by reading the code.**
- `ViewedEpisode.Append` takes only `ViewedEpisode.gate`. It never touches `ExploredCells`.
- Readers hold `ViewedEpisode.gate` only in `GetExisting`, for copying a reference and a count. They release it before they take the lock of `ExploredCells`, so the two locks are never held together.
- `LiveRunKeeper.FindEpisode` returns the episode under the lock of the keeper. The queries calculate after that lock is released.
- What a reader goes through is safe without a lock: steps below `count` never change, also when the array grows.

**`ExploredCells`**
- No value after the asked step can be in an answer: `GetExplored` filters by `<= step`, `GetNewlySeen` by the range of the page. A value once set is final.
- Memory is one `int` and one `bool` per cell, independent of the number of steps.
- A view is calculated once per cell in which the actor has stood.

**Explored set in the browser**
- Forward adds and back removes `newlySeen` of exactly the passed steps. All of them are in the window, because a step outside it leads to a jump.
- Step 0 uses the kept initial map; without it there is a read.
- An overtaken jump is dropped by its token before it changes anything.

**Pace**
- No event loop: the handlers only take values over, they never set the pace.
- `PaceFields` and `PlayerControls` unsubscribe when they are disposed.
- `RunPage.Show` applies the pace before `Play`, so the first step has the right wait.

**Forms**
- *Save as preset* checks only the two forms of the episode settings. Seed, episodes, threads and pace are outside of them.
- An invalid *Episodes per stage* blocks *Start* and changes no stage.
- The unchanged default name is sent as null.

**Accessibility**
- The full labels are in `aria-label`, and the reasons of the locked preset, radius and path fields are always shown. The exceptions are R-1 and TD-1.

## Acceptance criteria
- AC-3, 4, 6, 7, 8, 10, 11, 12: implemented. The tests named in `test-1.md` exist. Those of AC-7 were read in full, parts of those of AC-3 and AC-10. The expected values of AC-7 come from an independent calculation. The gap of R-1 is not covered by a test.
- AC-1, 2, 5, 9, 13: taken from the recorded one-off checks. The code and CSS behind them were read, the measurements not repeated.
- AC-14: open, for the user.

ADR 0004 and 0005, layer boundaries, glossary terms and the scope of the plan are respected. `overview.md` and `.claude/rules/simulation.md` describe the new rule correctly.

## Suspicions that were checked and are no defects
- Mouse arrows of *Episodes per stage*: bUnit suggested that the value would not reach the table before *Start*. In headless Edge with the real app the arrow gives the field the focus, and leaving it applies the value to all stages.
- An old error at a stage goes away when the common number replaces the wrong value (bUnit probe).

## Limits
- The full test suite was not run again; test round 1 counts. The UI tests and Host were built in a clone, with only three probes of the reviewer.
- The clone, its Host and the browser are stopped and removed. No database and no container was used. The repository is unchanged.
