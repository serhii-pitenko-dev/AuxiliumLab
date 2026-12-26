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
