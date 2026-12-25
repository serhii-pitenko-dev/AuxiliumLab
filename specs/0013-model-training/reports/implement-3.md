# Implementation round 3 (C): T-4, T-5

Result: T-4 and T-5 done. Nothing is committed. The migration is not applied to `aisandbox-postgres`; Host was not started.

| Check | Result |
|---|---|
| Build of the solution | 0 warnings, 0 errors |
| `check-references.ps1` | exit code 0 |
| `has-pending-model-changes` | none |
| Unit tests | 2,019 green (Decision 40, Host 328, Integrations.AI 31, Simulation 1,191, Statistics 14, UI.Web 415) |
| Integration tests, whole project | 136 green, 8 min 29 s |
| `SeriesRestartTests`, once in a later run of its own | **all 6 failed at 0 ms** (the run took 3.7 s), see below |

- **The failure of `SeriesRestartTests` is not explained.** 0 ms means that the start of the class failed, probably its database container; I had not kept the output. It passed in the whole run before and in five runs after.
- **The time of the integration tests** is longer than the 3 minutes of `rules/tests.md`. `SeriesCommandTests` takes 1:06 with this change and 1:09 on the last commit, so for that class it is not from here. Earlier whole runs of today took 4:47 to 6:01 with 119 to 126 tests. I did not compare the whole project.

## Done
- **D-9, rename:** `QueueCoordinator`, `QueueWorker`, `IQueueWorker`, `QueueWorkerService`, `QueueWorkerTests`. Done alone first, all tests green.
- **T-4:** `Training`, `TrainingStage`, `SavedModel`, `TrainingSettingsValidator`, `RolloutSize`, `TrainingReward`, `StageOutcomes`, `EpisodeSeed.DeriveForTraining`; the mappings; the columns of D-12; migration `20261224192347_Training`. It only adds: three tables and the nullable columns `series.model_id`, `series.deleted_model_name`, `presets.model_id`.
- **T-5:** `Application/Trainings/` (`TrainingGame`, `TrainingGames`, `TrainingRun`, `TrainingRunFactory`), the queue for both kinds, start, rename, cancel, the queries for one training, the list and the models, and `QueuePlace` for series and trainings.
- **Codes:** `TrainingNotFound`, `TrainingNameTaken`, `ModelInUse`, with texts in `ErrorTexts.cs`, because a UI test demands one for every code.
- **Files:** `src/AiSandBox.Simulation` (all layers), `src/AiSandBox.Migrations/Simulation`, `src/AiSandBox.Host` (`Program.cs`, `Series/QueueWorkerService.cs`), `src/AiSandBox.SharedKernel/ErrorCodes.cs`, `src/AiSandBox.UI.Web/Shell/ErrorTexts.cs`, tests.

## Decisions and deviations
- **`Training.Revision`** is the concurrency token, not xmin. A save of the progress can change only the row of the stage; then xmin of the training would not notice a late save after a recovery or a deletion.
- **A rename and the saves of the run wait for each other** (`TrainingRun.BetweenSavesAsync`). Otherwise one of them would look like a lost database.
- **Choice and recovery** read both tables in one REPEATABLE READ transaction. *Stop all* reads only series, because it never touches trainings.
- **Order of the queue:** position, then series before training, then id. The same in the choice and in `QueuePlace`.
- **The progress is saved before the trainer learns** from the rollout. The result of a stage and its model are saved in one transaction after the learning.
- **Every failure of a training is logged at `Error`**, also *interrupted* (requirement 24, taken literally).
- **Default name already taken:** the training takes the next id until its default name is free. So an id can be skipped.
- **The run starts its own `Activity`**, because the worker has no trace. An interrupted training has no TraceId.
- `SeriesReader` got its database access from the new `DatabaseReader`, which `TrainingReader` uses too. `PresetList` and trainings share `UserGivenName`.
- Two messages of the log now name trainings too ("No series and no training runs until it is back").

## Blockers and questions
No blocker, no conflict with the spec.

## For the tester
- **In memory:** `SeriesTestHost` has `Trainer` (`TestTrainer`), `Models` and methods for the training commands. `TestTrainer`: `Choose` (action per game and episode), `Hold`, `OnMessage`, `OnOpen`, `GetModel`, `KeepsMessages` (copies of all messages, only for short trainings). By default it finds every exit on 10x10 without blocks; on larger maps it does not. `HoldSave(save => save.Model is not null)` holds the end of a stage.
- `Completed` is saved a moment before the exchange with the trainer is closed: use `Trainer.UntilClosedAsync()`.
- **`TrainingStorageTests`** has the real database with a trainer in memory, used through the contracts, because there is no API yet.
- **Covered in part:** AC-1 to AC-3, AC-6 to AC-15, AC-19 (`TrainingRulesTests`, `TrainingRunTests`, `TrainingQueueTests`).
- **Open:** a training with `ScriptedTrainer` over gRPC, silence of the trainer inside a run, the whole path with the real trainer, memory and speed of a long training, a cancel while the trainer learns, the fixture `schema-0012.sql` (TT-6). `OldSeriesTests` runs the new migration on the older schemas.
- `HostFactory` sets `Trainer:Address` to port 1. `HealthTestHost` clears the configuration, so there the default address is used; no health test starts a training.

## For the next implementer (T-6, T-7)
**T-6**
- `SeriesSettings.ModelId` and `PresetSettings.ModelId` exist and are saved, but nothing checks them yet against brain, radius or existence.
- `SameConditions` compares the whole settings, so it must leave out `ModelId`.
- There is no way yet to read a saved model: `ISeriesUnitOfWork` only has `SetModel`.
- Look for the model after `LockPresetsAsync` when a preset is saved, and under the lock of the coordinator when a series starts. Cancel checks its rules the same way.
- `Series.DeletedModelName` is filled at the deletion for ended series. No answer shows it yet.
- A cancel is refused by presets with the model and by series that have not ended (`GetByModelAsync`, `Series.HasEnded`). Live runs are not part of this check.

**T-7**
- `ApiExceptionHandler` answers 400 for `TrainingNotFound`, `TrainingNameTaken`, `ModelInUse` and the trainer codes until they are mapped. `ModelInUseException` has `SeriesIds` and `PresetNames`.
- `InvalidEpisodeSetupException.Setting` names stages as `Stages[1].MaxTurns`, for `invalidFields`.
- Host does not map `Queue` and `ModelId` yet.
- For the options: `TrainingLimits`, `RolloutRules`, `TrainingStageSettings.CreateDefaults` are public.
- `FoundExitRate` is 0 to 1, not a percentage.

**T-9:** `.claude/rules/host-api.md` and `docs/architecture/overview.md` still have the old names (`ISeriesWorker`).
