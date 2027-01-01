# Test round 2: time per episode, time left per stage, TD-4

Tested: commit `ca93901` (T-20 to T-22) plus the uncommitted test files below. Scope: TT-10, so AC-55, AC-56, the changed parts of AC-12, and TD-4.

**Result: AC-12, AC-55 and AC-56 pass. No defect found.** TD-4 is css and is still to be looked at in the browser. During the round I changed production code in the real working copy by mistake for a few minutes; it is restored, see *Incident*.

## Coverage
*New* marks tests of this round; the others are the implementer's, checked against the spec.

| Criterion | Method | Tests | Result |
|---|---|---|---|
| AC-12 | test | `LearningPaceTests`; `TrainingTimeLeftTests`, new there `WaitingStagesOfDifferentLengthCountWithTheirOwnEpisodes` (no enemies) and `LastStageOfAnotherLengthHasOnlyItsOwnTime` (enemies) | pass |
| AC-55 | test | `TimeLeftTextTests`; `TrainingPageTests`, new there `TimesAreUnderTheirHeadsWithEnemies` (running and failed); new `TrainingStorageTests.TimePerEpisodeIsThatOfTheSavedTimes` (failed, second stage still *Running*, no time left in the API answer) | pass |
| AC-56 | test | `SavedSeriesTests`, `SavedTrainingTests`, each with a new test with uneven ticks; `FormatTests` with 4 new borders; `SeriesFiguresPageTests`; new `SeriesFiguresTests.TimePerEpisodeIsThatOfTheSavedTimeAndAllEpisodes`; `TrainingStorageTests` as above; new `ChartsChoiceTests.NoChartOffersTheTimePerEpisode` | pass |
| TD-4 (AC-41) | one-off | css: no unit test can prove it | for the Architect |

## What the implementer's tests did not prove
- **Stages of different length in a whole run.** All stages of a run had the same number of episodes. Now 1,300 / 600 / 1,900 and 500 / 700.
- **Finishing in a whole run.** New: without a full window (a stage that ends after two learnings), and in the last stage with a full window (no time for the whole training).
- **Exact ticks.** Their times were whole milliseconds. Now 1,234,567 ticks for 7 episodes; two stages that each show 0 s and together 1 s.
- **Values from the database through Host.** None before. For a series: 0.123456 s for 7 episodes, 2 of them failed, in all three answers (series, comparison, page of figures), with 12 used and 30 requested threads. Then a stopped series that is really resumed: time and episodes of both runs, threads of the second. For a training: stages, whole, and null without an episode.
- **Page with enemies**, whose table has more columns: values are under their heads; *Average time per episode* directly follows *Running time*.
- **Borders of the format**: 0.000999, 0.0099996, 9.994, 59.949999. The others (0.001, 9.996, 59.94, 59.95, 60) were there.
- **Charts**: checked on the lists of all axes and values, from which the pages fill their selects.

## Do the tests notice errors
| Planted error | Noticed by |
|---|---|
| Milliseconds instead of ticks | the two new tests with uneven ticks |
| Failed episodes not counted | `SavedSeriesTests`, 3 cases |
| Waiting stages counted as long as the running one | both new tests of `TrainingTimeLeftTests` |
| Time left also when not running | `TrainingPageTests`, 7 cases |
| Requested instead of used threads read | the new test of `SeriesFiguresTests` |

The third error first passed one of the new tests, because 600 + 2,000 is 2 x 1,300. I changed 2,000 to 1,900; then it was noticed.

## Run of the affected tests
- Base `4fede78`, HEAD `ca93901` with the test files below, uncommitted.
- `pwsh -NoProfile -File engineering/full-tests.ps1 affected 4fede78 -Classes SeriesFiguresTests,SeriesTests,SeriesRestartTests,SeriesRequestTests,TrainingStorageTests,TrainingOverGrpcTests`
- **Exit code 0**, of the script and of each project.

| Project | Passed | Failed | Skipped |
|---|---|---|---|
| Statistics.UnitTests | 23 | 0 | 0 |
| Decision.UnitTests | 92 | 0 | 0 |
| Integrations.AI.UnitTests | 72 | 0 | 0 |
| Simulation.UnitTests | 1,606 | 0 | 0 |
| UI.Web.UnitTests | 1,113 | 0 | 0 |
| Host.UnitTests | 553 | 0 | 0 |
| IntegrationTests (6 classes) | 58 | 0 | 0 |
| **Together** | **3,517** | **0** | **0** |

Changed test files, all under `tests/`: `AiSandBox.IntegrationTests/{SeriesFiguresTests,TrainingStorageTests}.cs`, `AiSandBox.Simulation.UnitTests/{SavedSeriesTests,SavedTrainingTests,TrainingTimeLeftTests}.cs`, `AiSandBox.UI.Web.UnitTests/Features/Statistics/Charts/ChartsChoiceTests.cs`, `AiSandBox.UI.Web.UnitTests/Features/Training/TrainingPageTests.cs`, `AiSandBox.UI.Web.UnitTests/Shell/FormatTests.cs`.

## Open findings of earlier rounds
- TD-1, TD-2, TD-3: fixed before, not part of this round.
- TD-4: the change is there (26rem on an own element inside the tooltip), but not proved by me.

## New findings
None.

## Incident
The first four planted errors were meant for a scratch clone. Making the clone failed because the folder existed from an earlier session, and my commands went on in the real working copy. There they changed, one after the other, `EpisodeTime.cs`, `SavedSeries.cs`, `TrainingRun.cs` and `TimeLeftText.cs`, built and ran unit tests, and ran `git checkout -- src` after each.
- Checked afterwards: no difference to HEAD under `src`, and the hashes of the four files are those of HEAD. Before each restore the only difference under `src` was my own change, so no other work was lost. The files of 0023 and of the Codex instructions were not touched.
- A Host started from this folder in those minutes could have been built with an error in it. The affected run has built everything again from the restored code.
- The last two errors (one of them the third again) were planted in a clone of its own, which is deleted.

## Environment problems
None. The integration tests used only their own containers.

## For the Architect
TD-4 and the look of the pages in the browser: tooltips at most 26rem wide, columns *Time per episode* and *Time left*, time in the heading.

## Manual checks for the user
None in this part.

## Browser check of the Architect (2026-12-31)
Host of commit 3f394fa on a scratch copy of the backup of the local database, 1700 x 950 px. The states of a running training were put into the answer of the API in the browser, because no training could run.

| What | Observed | Result |
|---|---|---|
| Finished training (real data) | 236 s / 5,000 episodes shown as `0.0472 s`, 317 s / 5,000 as `0.0636 s`, whole training `0.0554 s`; dashes in *Time left* | pass |
| Running, two waiting stages | `about 2 min` (127 s), `roughly 21 min` (1,272 s), `roughly 1 h 5 min` (3,816 s), heading `roughly 1 h 25 min` (5,215 s); nothing cut, no line above the table | pass |
| Not known, failed with a stage *Running* | *not known yet* in the running and waiting stages and in the heading; failed: only dashes, no time in the heading | pass |
| Last stage | not seen: the page still showed the state before; covered by the unit tests and by the browser check in implement-10 | - |
| TD-4 | *Min distance to hero at start* (mouse) and the tooltips of the new column and the heading wrap, about 430 px wide, not over their field | fixed |
| Series figures | 100 episodes, 41.6 ms in total: `less than 0.001 s with 12 threads` as the spec says | pass, see below |

Remark: a quick brain needs less than 0.001 s per episode (here 0.42 ms), so the value of such a series says nothing and two of them cannot be compared. The spec wants this text; the user is asked whether milliseconds shall be shown.
