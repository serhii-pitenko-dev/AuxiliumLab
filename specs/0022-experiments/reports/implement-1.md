# 0022 implement-1: T-1, T-2, T-3

Done: T-1 (data, migration `Experiments`), T-2 (start), T-3 (stop, delete, last training deletes the experiment). Nothing is committed.

## Checks
| Check | Result |
|---|---|
| `full-tests.ps1 affected 4e9eab5... -Classes TrainingStorageTests,SelectedRowsTests,ModelsOfBothSidesTests,PresetStorageTests,TrainedModelTests,MigrationRunnerTests` | exit code 0 on the second run: Simulation 1785, UI 1225, Host 576, Decision 104, Integrations.AI 75, Statistics 23, integration 77 |
| First run of the same | 3 failures, all caused by this change: two counts of migrations in `MigrationRunnerTests` (17, now 18), and `EveryCodeHasItsOwnText` (see deviation 1) |
| `engineering/check-references.ps1` | passed, table not changed |
| New unit tests | 80 cases in `ExperimentRulesTests` and `ExperimentCommandTests`; the latter ran 4 more times without a failure |
| Temporary tests on PostgreSQL 18 (own container, deleted again) | see below |

`TrainingOverGrpcTests` and `TrainingPointsStorageTests`, which the plan also names as affected, were not in the list for this session and did not run.

Temporary PostgreSQL tests, each run once or a few times, confirmed:
- 4 equal starts at once with one key, 10 variants with 10 stages each: one experiment, trainings 1 to 10 in order with consecutive places; the repeated start gets id, name and seed.
- `varying_settings` is saved as `{ExitReward,BlockSharePercent}`.
- Cancel of a waiting variant, then *Stop* with one running: no trainings, stages or experiment left.
- A name that another transaction commits during the insert: `ExperimentNameTakenException`, no training saved.
- *Delete* with a model in a preset is refused and deletes nothing; afterwards it deletes 3 trainings, models and the experiment, and the running training behind it goes on.

## Interface for T-4 and later
- Commands: `IStartExperiment`, `IStopExperiment`, `IDeleteExperiment`, `StartExperimentCommand` (`ExperimentVariant(Settings, UseRadiusOfModel)`), `StartedExperiment`.
- Values: `VaryingSetting`, `VaryingSettings.GetAll(learns, hasEnemies)` and `ChangesGame()`, `ExperimentLimits` (2 to 10 variants, name 1 to 46).
- Errors: `InvalidExperimentException.Errors` (setting, text, variants; no variants = not about single ones), `ExperimentNotFoundException`, `ExperimentNameTakenException` (`Name`, `IsOfTraining`), `ExperimentInUseException` (`Variants`), `ExperimentPartlyDeletedException` (`Left`).
- T-4 can extend `Infrastructure/ExperimentReader.cs`. The name cases for the form are `ExperimentNameCase` in `tests/Shared/TrainingNameCases.cs`.

## Deviations and choices
1. **UI touched**: four texts in `UI.Web/Shell/ErrorTexts.cs`. The build does not need them, but an existing unit test demands a text for every code. T-6 can reword them.
2. `InvalidExperimentException` uses the existing code `InvalidEpisodeSetup`; the plan names no code for it. Errors of the name or key stay `InvalidEpisodeSetupException`.
3. Types and members that the plan does not name: `TrainingName` (the name in parts), `TrainingToDelete` (shared users of a model), `VariantDeletion` (both steps of *Stop* and *Delete*), `VariantState`, `ExperimentNameRefusedException`, `ExperimentLog`, `QueueCoordinator.NoticeChange`.
4. `NoticeChange` makes a loss after step 1 "unknown" also when no run was ended.
5. *Stop* of an experiment without waiting or running trainings does nothing and succeeds.
6. `ExperimentPartlyDeleted` also comes when the running variant was the only one, so nothing was deleted before it.
7. The row of a vision radius is refused when every variant plays with a model: it would have no meaning.
8. Different texts at the same setting are joined into one error that names all its variants.
9. No check constraint for "`experiment_id` and `variant`: both or none"; the domain ensures it. The foreign key is `RESTRICT`.
10. The enum array is mapped with `PrimitiveCollection(...).ElementType(e => e.HasConversion<string>())` without `HasColumnType`, which has a known problem (npgsql/efcore.pg issue 3636).

## What my tests do not prove yet
- **Retry after `ExperimentNameTakenException`**: taking it out of the retry in `StartExperimentHandler` fails no test. It matters when an abandoned save of the same start is committed between the look for the key and the look for the name. The retries after a refused save are covered.
- **PostgreSQL**: the unit tests use the in-memory store. The results above come from tests that no longer exist, so TT-3 and TT-5 have to cover them permanently.
- **Lock order**: the in-memory store asserts presets before experiment before trainings. Nothing tries two real transactions against each other (preset saved at the same moment in both orders, cancel against delete, start against delete), so freedom from deadlocks is by construction only.
- **Restart of Host between the two steps** of *Stop* or *Delete*: no test.
- **Loss after step 1 when a run was ended**: only the harder case without a run is tested for experiments.
- **Save committed after its time-out**: tested in memory for the start, not for *Stop* or *Delete*.
- **Migration on a database with old trainings**: read, not run. It adds only nullable columns.
- **AC-14** (a variant learns like the ordinary training): only settings, seed and stages are compared, not the messages to the trainer.
- **Models**: a model deleted between the form and the start is tested as an id that does not exist, not as two commands at once.

## Open for the architect
- T-5: `ApiExceptionHandler` does not map the four new codes yet; they would answer 400. No endpoint can raise them now.
- No blockers, and no conflict found between spec and code.

## Files
- New in `src/AiSandBox.Simulation/`: `Contracts/` (`VaryingSetting`, `VaryingSettings`, `ExperimentLimits`, `StartExperimentCommand`, `StartedExperiment`, `IStartExperiment`, `IStopExperiment`, `IDeleteExperiment`, `InvalidExperimentException`, `ExperimentNotFoundException`, `ExperimentNameTakenException`, `ExperimentInUseException`, `ExperimentPartlyDeletedException`); `Domain/` (`Experiment`, `ExperimentValidator`, `TrainingName`); `Application/` (`Commands/StartExperiment/`, `Commands/StopExperiment/`, `Commands/DeleteExperiment/`, `Experiments/`, `Trainings/TrainingToDelete`, `VariantState`, `ExperimentNameRefusedException`); `Infrastructure/` (`ExperimentMapping`, `ExperimentReader`).
- Changed there: `Training`, `ModelsToUse`, `StartTrainingHandler`, `CancelTrainingHandler`, `ISeriesUnitOfWork`, `QueueCoordinator`, `RequestKeyTakenException` (comment), `SeriesUnitOfWork`, `SimulationDbContext`, `TrainingMapping`, `DatabaseErrors`, `SimulationModule`.
- Elsewhere in `src/`: `AiSandBox.SharedKernel/ErrorCodes.cs`, `AiSandBox.UI.Web/Shell/ErrorTexts.cs`, `AiSandBox.Migrations/Simulation/Migrations/20270101174125_Experiments.cs` with designer file and snapshot.
- Tests: new `ExperimentRulesTests`, `ExperimentCommandTests`, `InMemorySeriesStore.Experiments`; changed `InMemorySeriesStore`, `SeriesTestHost`, `TestTrainer`, `DatabaseErrorsTests`, `EnemyTrainingRulesTests`, `tests/Shared/TrainingNameCases.cs`, `MigrationRunnerTests` (17 to 18).
