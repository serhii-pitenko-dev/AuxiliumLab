# Implementation report 1: T-1 to T-4

T-1 to T-4 are done. Nothing is committed. T-5 to T-8 are not started.

## What was built

- **T-1, figures of a learning.** `Learnings.learned` in `contracts/trainer.proto`. `Learner.learn` returns the decisions, randomness and prediction that the library has logged; the logger is cleared before each learning, so an old figure cannot be taken for a new one. A non-finite figure is not sent. `GrpcTrainerSession` returns the figures with the answer in which a side has learned.
- **T-2, points of a run.** `PointRecorder` adds up episodes and learnings and cuts the points. `TrainingRun` keeps them until the next save has succeeded.
- **T-3, saving.** Table `simulation.training_points`, migration `20261226160334_TrainingPoints`. It only creates this table (key: training and number; deleted with the training).
- **T-4, API and Statistics.** `GET /api/trainings/{id}/points?after=n`, `points` (the count) in the list of trainings, up to 30 series in a comparison, and `readyMapGroups` in its answer.

## Example calculated by hand

`PointRecorderTests.PointsAddUpEverythingOnce` has it with written-out numbers: two learnings in one interval (100 and 300 decisions), missing figures, a stage that ends between learnings, and a next stage. `TrainingPointsTests.EpisodeOverACutCountsWholeInTheLaterPoint` runs an episode over a cut through the whole run.

## Choices the plan left open

- The last point of a stage is cut right after the trainer's answer, before its models are checked. If a model is bad, the failure still saves the point. In a training with enemies the points can then have more episodes than the saved progress of the stage.
- The session refuses an answer as a failure of the trainer when a number of learnings rises by anything but 1, or when the figures and the number do not fit.
- `points` is only in the list of trainings, not in the answer for one training. If the page of one training (T-8) needs the count, it has to be added there or taken from `/points`.
- Names: `readyMapGroups` holds the series ids per equal ready map. A map that cannot be read is alone; generated maps are in no group.

## Deviations

None from the plan. No SQL script was added: the repository keeps scripts only as test fixtures of the state before a migration, and those come from the tester.

## For the architect and the tester

- **Equal returns (AC-4).** The library reports "no prediction" only when the returns are exactly equal. Equal rewards other than 0 (seen with 0.5) differ by float rounding, and then it reports a finite, very low, meaningless value, which is sent and saved as the spec says. A test of "missing" must use rewards of 0. Please decide whether the chart must handle such values.
- The integration tests compile and their doubles are adapted, but they were not run. So the new table, its mapping and the `/points` query have not run against a real PostgreSQL yet.

## Checks

| Check | Result |
|---|---|
| Build of the solution | 0 warnings, 0 errors |
| Unit tests | all green: Decision 92, Host 522, Integrations.AI 72, Simulation 1,501, Statistics 21, UI.Web 715 |
| `ml/` tests in `aisandbox-trainer:0019` | 40, all green |
| `engineering/check-references.ps1` | exit 0 |
| Pending model changes | none, both contexts |

The image `aisandbox-trainer:0019` is still on the computer. No container of the user was touched.

## Files

Main new files: `Domain/PointRecorder.cs`, `Domain/TrainingPoint.cs`, `Infrastructure/TrainingPointMapping.cs`, `Application/Queries/GetTrainingPoints/`, `Contracts/{LearningFigures,TrainingPointFigures,IGetTrainingPoints}.cs` (all in `src/AiSandBox.Simulation`), `ReadyMapGroups.cs` (Statistics), `TrainingPoint*Dto.cs` (Api.Dtos), `TrainingPointsQueryDtoValidator.cs` (Host), the migration, `ml/tests/test_figures.py`, `PointRecorderTests.cs`, `TrainingPointsTests.cs`.

Changed: `contracts/trainer.proto`, `ml/trainer/{learner,training}.py`, `GrpcTrainerSession.cs`, `TrainingRun.cs`, `TrainingGames.cs`, `LearningActor.cs`, `SeriesUnitOfWork.cs`, `TrainingReader.cs`, `SimulationModule.cs`, `CompareSeriesHandler.cs`, `SameConditions.cs`, `StatisticsLimits.cs`, `TrainingsController.cs`, `Program.cs`, mappings and DTOs, and the tests and test doubles that these changes broke. In the UI only two tests were adapted.
