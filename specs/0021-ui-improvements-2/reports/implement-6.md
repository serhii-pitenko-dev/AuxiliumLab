# Implementation 6: T-11

T-11 is done. Nothing is committed.

## Changed
- **Forms**: new `EnemyWayField.razor`, `EnemyValueField.razor` and `EnemyAmounts.cs` (rules, requests, texts) in `EpisodeForms/`, used by Run, Start series, presets and New training. The number comes only from `EnemyAmount`.
  - Run and Start series show the number inside the value field, for example `3 = 9`, so it stays visible with an error.
  - New training begins with *Per 10x10, by side* and has a column *Enemies* in the table of the stages.
  - More than 50 enemies is an error at the value, with map or stage, number and largest possible value. The turns use the number of their own stage.
  - With the value 0, a way other than *Fixed number* is sent and saved too.
- **Name**: `e3%`, `e3a`, `e3s`. The name test uses all `Keys`; `KeysWithFixedNumber` is removed.
- **Texts**: `3% of cells (27 enemies): ...`; for a training only the setting. On the page of a training the column *With enemies* (yes/no) is now *Enemies* with the number, 0 for a stage without them.
- **Charts**: axis *Setting of the enemies*, last group *Ready map*. Warnings by way and value, none with this axis or with *Number of enemies*.
- **Statistics**: `SameConditions.cs` ignores way and value. It compared whole records, so 9 enemies set in two ways had different conditions since T-10.
- **Layout**: preset, brain and way shrink when their line is full (`MaxWidth` of `CompactField`), otherwise a row of Start series with its own seed would wrap.
- **Tests**: 13 more in `UI.Web.UnitTests`, 1 more in `Statistics.UnitTests`.

Changed expectations of existing tests:
- The field is called *Enemies: the value* instead of *Number of enemies*.
- A new training without enemies sends its way with the value 0; before, it sent no enemies.
- The tests of a training with a fixed number choose this way first.
- The table of the stages has one more column.
- Two fixed numbers now give *The settings of the enemies are different.* instead of *The numbers of enemies are different.*

## Run
| What | Result |
|---|---|
| Build of the solution, `check-references.ps1` | no warnings, no violations |
| `UI.Web.UnitTests` | 913 passed |
| `Host.UnitTests` | 553 passed |
| `Simulation.UnitTests` (shares the table of names) | 1553 passed |
| `Statistics.UnitTests` | 22 passed |
| `SeriesFiguresTests` | 9 passed |

- One test process at a time. After the runs of Host, Statistics and `SeriesFiguresTests` only the UI was changed (two field widths, one method tidied).
- In the first full run of `UI.Web.UnitTests` 3 tests failed: two of my new ones with wrong expectations, and `CalculatedValuesFollowEveryField` because of the new column. I corrected the tests.
- `LeavingAsksWhileTheStartIsNotConfirmed(True)` did not fail in the three full runs.
- `PresetStorageTests` was not run: nothing in the storage or API of presets changed.

**Layout:** checked only as still pictures of the rendered pages in headless Edge, 1700 px, with the real style sheets. Run keeps its two lines and Start series its one, plus one with enemies, also with an own seed and a scrollbar. The table of the stages was below the picture. Not checked: the running program with Host, open lists, focus, errors, four rows. AC-35 stays open.

## Deviations and choices
- **Value 0** is one group *no enemies* in the charts and no difference in the warnings, whatever the way. Requirement 27 says *by way and value*, but requirement 20 says that 0 means no enemies in every way.
- **Same number set in two ways** is a warning in the charts, although *Same conditions* is met. That is how I read requirement 27.
- **Ready maps** have only a number: with one of them among the series, different numbers are still a warning.
- **Proposal for a larger map that would get too many enemies**: Host's reason stands in the message above the table, as for other refused proposals, not at the value field. An error there would block the start of stages that are valid. When the stages in the table have too many, the field shows it and nothing is asked.
- In a full row of Start series the way is cut (*Per 10x10, b...*); the tooltip has all of it.

## Open for later tasks
- T-17/T-18: a row of Start series with its own seed has only a few pixels left at 1700 px. The longer labels of requirement 33 must not make its fields wider.
- T-19: the exception for `EnemyAmount` is needed in `shared-kernel.md` and also in `frontend.md`, which allows only `ErrorCodes`.

## Open questions
1. Requirement 23 says the field shows why a proposal is not possible. Is the message above the table enough for a larger map (see above)?
