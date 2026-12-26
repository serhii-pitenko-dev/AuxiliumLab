# Test report 1

## Pass (a): points of a training (T-1 to T-4)

All criteria of this pass are met. No defect in production code. One defect in existing tests (TD-1), fixed. The other passes of round 1 follow.

### Coverage
| Criterion | Method | Tests | Result |
|---|---|---|---|
| AC-1 | test | `PointRecorderTests`: `LearningsAfter6And4And15AndNoMoreEpisodesGiveThreePoints` (new), `PointsAddUpEverythingOnce`. `TrainingPointsTests.RunningTimeGoesOnOverTheStagesWithoutTheWaiting` (new). `TrainingBySpecTests` (7 cases): every point of whole trainings against `PointsBySpec` (new) | pass |
| AC-2 | test | `TrainingBySpecTests.BothLearnInTurns` (checks that an episode goes on over a point at which the sides change), `BothLearnAtOnce`, `EnemiesThatFindNoPlaceAreNotInTheAverage` (new: 0, 1, 2 and 3 placed enemies all occur). `PointRecorderTests.EpisodeWithoutAnEnemyIsNotInTheAverageOfTheirRewards` (new: 2/3) | pass |
| AC-3 | test | `TrainingBySpecTests` (enemies alone, in turns, at once with both in one message), `PointRecorderTests.MissingFigureIsLeftOutWithItsWeight` (new, 4 cases), `ml/tests/test_learned.py` (new) | pass |
| AC-4 | test, trainer | `test_learned.py`: `test_sides_in_turns_and_at_once_have_the_figures_of_their_own_learnings` (against what the library hands to its logger; prediction also calculated from the rollout), `test_equal_logits_and_equal_returns`. `test_figures.py` of the implementer | pass |
| AC-5 | test | `TrainingPointsStorageTests.MissingValuesAnd0AreNotTheSameInTheAnswer` (new: gRPC, PostgreSQL, text of the API answer), `GrpcTrainerTests`, `TrainingsApiTests` | pass |
| AC-6 | test | `TrainingPointsStorageTests` (new, 29 cases on PostgreSQL, see below), `TrainingPointsTests` | pass |
| AC-7 | test, trainer | `test_learned.py`: `test_reading_the_figures_changes_no_action_no_weight_and_no_optimizer` (one thread; against `learn` of before the feature, word by word; at every message; at once and in turns) | pass |
| AC-8 | test | `PointRecorderTests.StageHasAboutAHundredPointsAtMost` (4 cases) | pass |
| AC-16, API part | test | `SeriesFiguresTests.ThirtySeriesAreReadTogetherAndKnowTheirEqualReadyMaps` (new, PostgreSQL: 30, 31 is 400, groups), `ResultsApiTests.ThirtySeriesCanBeAskedForAndOneMoreCannot`, `CompareSeriesTests.EveryReadyMapIsInOneGroup` | pass |
| AC-17 | test | `TrainingPointsMigrationTests` (new): real runner on the state before with waiting, running and ended trainings; old rows unchanged with `xmin`; the three waiting ones (hero, enemies, both in turns) get their points | pass |
| OC-3 | one-off | `dotnet build AiSandBox.slnx`: 0 warnings, 0 errors. `check-references.ps1`: exit 0. `has-pending-model-changes`: none, both contexts | pass |

AC-6 in detail, each with enemies and without, points written by hand:
- Database lost before the save, at the insert of the points, before the commit, and after a commit whose answer is lost; at the second and at the last save of a stage. The insert case without enemies is only at the second save. `DatabaseProxy` (new) stands between Host and PostgreSQL and breaks the connection there. After it the next training runs and has all its points.
- Insert of the last point refused: no result and no model of the stage either. Without a fault the last point, result and model have the same `xmin`.
- Host ends, the trainer reports a failure, its connection breaks, its model is damaged.
- Cancel while the save waits for a lock: no point is left, the points of another training stay; deleting an ended training deletes its points.

### Full run
Commit `c5324c2` with the changed files below. `dotnet test --solution AiSandBox.slnx`, exit code 0:

| Project | Passed | Failed | Skipped |
|---|---|---|---|
| Decision.UnitTests | 92 | 0 | 0 |
| Host.UnitTests | 522 | 0 | 0 |
| Integrations.AI.UnitTests | 72 | 0 | 0 |
| Simulation.UnitTests | 1,508 | 0 | 0 |
| Statistics.UnitTests | 21 | 0 | 0 |
| UI.Web.UnitTests | 715 | 0 | 0 |
| IntegrationTests | 253 | 0 | 0 |
| Sum | 3,183 | 0 | 0 |

`docker run --rm aisandbox-trainer:0019a python -m unittest discover -s tests`: 43 passed.

No test failed from load or timing.

### Findings
| Id | Severity | Where | What |
|---|---|---|---|
| TD-1 | minor, in tests, fixed | `TrainingSidesMigrationTests` and the five other integration test classes that count migrations | They expected the number of migrations without `TrainingPoints`. To repeat: run `TrainingSidesMigrationTests` at `c5324c2`: 2 expected, 3 applied. The numbers are 1 higher now. Seen failing in `TrainingSidesMigrationTests`; the first run had a second failure whose name was not kept, most likely `TrainingPhasesMigrationTests` |

Open findings from earlier rounds: none.

### Environment problems
None.

### Not checked
- How well a model learns (spec).
- A server that does not answer at all for 30 s was not tried on PostgreSQL for points; the unit test `SaveThatIsReportedAsLostHasItsPointsOnce` has only the reported loss.

### Manual checks for the user
None in this pass.

### Files
New: `ml/tests/test_learned.py`; in `tests/AiSandBox.IntegrationTests`: `DatabaseProxy.cs`, `PointsBySpec.cs`, `TrainingPointsStorageTests.cs`, `TrainingPointsMigrationTests.cs`, `Fixtures/schema-0014-phases.sql`.

Changed: in `tests/AiSandBox.IntegrationTests`: `TrainingBySpec.cs`, `TrainingBySpecTests.cs`, `LearningsBySpec.cs`, `SeriesFiguresTests.cs`, and for TD-1 `EnemiesMigrationTests.cs`, `LargerMapsTests.cs`, `MigrationRunnerTests.cs`, `OldSeriesTests.cs`, `TrainingPhasesMigrationTests.cs`, `TrainingSidesMigrationTests.cs`; in `tests/AiSandBox.Simulation.UnitTests`: `PointRecorderTests.cs`, `TrainingPointsTests.cs`.

## Pass (b): page *Charts* and *Show chart* (T-5 to T-8)

AC-9 to AC-16 (pages) and AC-18 are met. No defect in production code or tests, so no TD-2.

### Coverage
In `tests/AiSandBox.UI.Web.UnitTests/Features/Statistics/Charts`; (new) is of this pass, the rest of the implementer.

| Criterion | Method | Tests | Result |
|---|---|---|---|
| AC-9 | test | `LinePlotterTests`: `PointsAreWhereTheirValuesAre` (8 values on 3 axes), `PointsWithTheSamePlaceLieAboveEachOther`, `SharesAreCalculatedFromTheCounts`, `MissingZeroAndHugeNegativePredictionsAreThreeDifferentThings`, `PointWithoutEpisodesHasOnlyTheFiguresOfTheAlgorithm` (the last four new), `TooltipHasTheRealValueOfAPointOnTheEdge`. `ChartScaleTests` | pass |
| AC-10 | test | `LinePlotterTests`: `EverySideHasItsOwnValues` (new), `JointTrainingHasALineForEverySideOrOne`. `ChartsChoiceTests.EleventhTrainingHasRoomOnlyWhenBothSidesOfAnotherAreRemoved` (new) | pass |
| AC-11 | test | `ChartsChoiceTests` (new): `ChartsFollowTheAxisAndTheTrainingsAndLinesKeepTheirColours`, `BothKindsKeepTheirChoicesUntilANewVisit`, `TicksOfTheDialogCountEveryTrainingOnce`, `ThirtySeriesAreTheMostThatCanBeAdded`. `ChartsPageTests.ChartsHaveTheirOwnVerticalAxisAndTheKindsKeepTheirSettings` (6 charts) | pass |
| AC-12 | test | `ChartsReadingTests` (new, see below), `ChartsPageTests` (polling until the end, late answer, gone training, 503) | pass |
| AC-13 | test | `ChartsPageTests.DialogHasAReasonForEveryTrainingWithoutPointsAndAddsOneSide`, `ChartsChoiceTests.TrainingWithoutPointsHasAReason` (new) | pass |
| AC-14 | test | `ChartsRunsTests.GroupsColoursAndMarksAreThoseCalculatedByHand` (new: the series of the criterion, places, heights, colours and texts in the page; 33.3%, 44.4%, 22.2%), `BarPlotTests` (new: `TooltipNamesOnlySettingsThatDifferBetweenTheDrawnSeries`) | pass |
| AC-15 | test | `RunDifferencesTests` (every row alone with all 4 axes; new: all rows together, equal ready maps from different places, mixed maps, no enemies), `ChartsRunsTests.PageNamesTheDifferencesOfTheDrawnSeries` (new), `ChartsPageTests.ReadyMapIsNotDrawnWithTheShareOfBlocksAndIsBackAfterwards` | pass |
| AC-16, pages | test | `ChartsChoiceTests` (new: `ShowChartHasExactlyTheTickedSeries`, `ShowChartHasBothSidesOfTheTraining`), `ChartsPageTests.ShowChart...` (reasons of the disabled button, 30 and 31), `SeriesFiguresPageTests.TicksAreKeptOverThePagesAndLimitTheComparison` (still at most 10) | pass |
| AC-18 | test | `ChartsRunsTests` (new): `NamesOfModelsAreTextAndCanBeToldApart`, `NamesOfTrainingsAreTextAndCanBeToldApart` (legend, list, tooltip, dialog). `ChartTextsTests` | pass |
| OC-3 | one-off | `dotnet build AiSandBox.slnx --no-incremental`: 0 warnings, 0 errors. `check-references.ps1`: exit 0. `has-pending-model-changes`: none, both contexts | pass |
| AC-19 (OC-1), AC-20 (OC-2), OC-4 | one-off | steps in the plan | for the Architect |

AC-12 in detail (`ChartsReadingTests`), late answers both with a read that ends when it is cancelled and with one that does not:
- Removed and added again while the old read is open; *Refresh* during a read; page left, then an answer or a 404.
- Training that ends between the read of its state and of its points: its last point comes once, in this read or the next one, and then nothing is read.
- One of three trainings answers 404 (state or points), 503 or 500: the others get their new points; only the 404 takes its line away, with one message.
- Runs: a series removed, or removed and added again, during a read; 503 with *Refresh* keeps the bars.
- A poll without news draws nothing. A new point draws only its own line again, as long as the axes stay the same. A moving pointer draws no line and no bar.

Whether the tests notice faults was tried in a scratch copy (deleted) with 10 changes of the program. 9 were noticed, one of them (a late answer that names a removed series) only after its test was extended. The tenth, no check that a training is still there when its answer comes, changes nothing that the page does: a removal already ends the read.

### Full run
Commit `d01649e` with the changed files below. `dotnet test --solution AiSandBox.slnx`, exit code 0, 16.6 minutes:

| Project | Passed | Failed | Skipped |
|---|---|---|---|
| Decision.UnitTests | 92 | 0 | 0 |
| Host.UnitTests | 522 | 0 | 0 |
| Integrations.AI.UnitTests | 72 | 0 | 0 |
| Simulation.UnitTests | 1,508 | 0 | 0 |
| Statistics.UnitTests | 21 | 0 | 0 |
| UI.Web.UnitTests | 871 | 0 | 0 |
| IntegrationTests | 253 | 0 | 0 |
| Sum | 3,339 | 0 | 0 |

`docker run --rm aisandbox-trainer:0019b python -m unittest discover -s tests`: 43 passed, exit code 0. The image is removed.

The tests of the page (`ClassName~Charts`) were repeated 5 times: no failure.

### Findings
New: none. TD-1 of pass (a): fixed.

### Environment problems
None.

### Not checked
- Real sizes, a real mouse and WebAssembly: bUnit has no browser, so every drawing in the page tests is 800 wide (OC-1, OC-4).
- Speed (OC-2).
- The entry *Charts* in the menu has no test (OC-4).

### Manual checks for the user
| Criterion | Steps | Expected |
|---|---|---|
| AC-21 | Open *Statistics*, *Charts* with own trainings and series | clear and readable |

### Files
New: `ChartsReadingTests.cs`, `ChartsChoiceTests.cs`, `ChartsRunsTests.cs`, `ChartsPageTestBase.cs` (the helpers that were in `ChartsPageTests`).

Changed: `ChartsPageTests.cs` (helpers moved, no assertion changed), `LinePlotterTests.cs`, `BarPlotTests.cs`, `RunDifferencesTests.cs`.
