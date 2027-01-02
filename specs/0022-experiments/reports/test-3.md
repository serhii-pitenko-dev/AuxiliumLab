# Test report 3

Short round: only the fix of RV-1. **RV-1 is fixed, no new defects.** All tests pass. Code under test: a8446fb; two changed test files are not committed.

## Coverage
Only what the fix touches; all other results of rounds 1 and 2 stay valid. All by the method `test`, classes in `tests/AiSandBox.UI.Web.UnitTests/Features/Training/`.

| Criterion | Tests | Result |
|---|---|---|
| AC-1, requirement 1: switch off and on, common value emptied or 0 between | `TrainingVariantsTests` and `TrainingVariantsPageTests`: `CommonValueOfTheEnemiesDoesNotCountWhileItVaries` (implementer) | pass |
| AC-1: with the switch off the common value counts, and the request is that of a form without a table (*Hero* and *Enemies*, empty and 0) | new: `SwitchedOffTheCommonValueOfTheEnemiesCounts`; `TrainingRequestTests` (recorded requests, unchanged) | pass |
| AC-3: which rows go and stay | `VaryingEnemiesStayWhenOnlyTheHeroLearnsFromNowOn` (implementer), `EmptyValueOfTheEnemiesRemovesNoRowAndZeroDoes`, `RowsThatDoNotFitGoWhenTheSwitchGoesOnAgain`, `ChangeOf...RemovesExactlyWhatDoesNotFit` | pass |
| AC-4: common settings of the enemies are sent | `CommonValueOfTheEnemiesDoesNotCountWhileItVaries` | pass |
| AC-6: typed numbers without effect | `MarksAndTypedNumbersAreCheckedWhenOnlyTheVariantsHaveEnemies` (implementer) | pass |
| AC-6: a proposal uses variant 1, also when the last one was without enemies and the common value is empty | new: `ProposalHasTheValuesOfTheFirstVariantWithoutACommonValue` | pass |
| AC-7: a refused distance stands at its field without a common value | new: `RefusalOfTheEnemiesStandsAtItsFieldWithoutACommonValue` | pass |
| AC-24: *Start similar* of an experiment with varying enemies, then the common value changed with the switch off, and on again: the same request (*Enemies* empty and 0, *Hero* empty) | new: `StartSimilarExperimentTests.ChangedCommonValueOfVaryingEnemiesChangesNothing` | pass |

9 new cases in 4 tests. Run in a scratch clone with `src` of 29738fe (before the fix), now deleted: the 12 cases of the implementer and 5 of the new ones fail. The other 4, with the switch off, pass before and after, as they should: the fix changes nothing there.

Read as well: every use of `Conditions`, `HasEnemies`, `NeedsEnemies` and `Meaning` in the form and the page. No further finding. Accepted and not reported: a change to *Hero* sets an empty or 0 common value to 1.

## Run of the affected tests
- Base 9fbb378, commit a8446fb2914028353604d68e8d639673a97d35e3 plus the uncommitted `StartSimilarExperimentTests.cs` and `TrainingVariantsTests.cs`.
- `pwsh -NoProfile -File engineering/full-tests.ps1 affected 9fbb378 -Classes TrainingStorageTests`
- Exit code 0. No test was changed after it.

| Project | Passed | Failed | Skipped |
|---|---|---|---|
| UI.Web.UnitTests | 1455 | 0 | 0 |
| Host.UnitTests | 638 | 0 | 0 |
| IntegrationTests (`TrainingStorageTests`) | 10 | 0 | 0 |

## Open findings from earlier rounds
| Id | Result |
|---|---|
| RV-1 | fixed |

## New defects
None.

Observed outside this feature, not counted as a defect: two equal error notifications with exactly the same time make `NotificationDrawer.razor` throw (`@key="entry"`, equal records). It came up only with the fake clock, which stands still; the new test moves the clock between the two starts.

## Environment problems
None.

## Manual checks for the user
Unchanged: AC-28, steps in `test-1.md`.
