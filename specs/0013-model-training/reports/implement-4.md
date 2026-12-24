# Implementation round 4 (D): T-6, T-7

Result: T-6 and T-7 done. Nothing is committed. No new migration and no new package. Host was not started.

| Check | Result |
|---|---|
| Build of the solution | 0 warnings, 0 errors |
| `check-references.ps1` | exit code 0 |
| `has-pending-model-changes` | none |
| Unit tests | 2,090 green (Decision 40, Host 374, Integrations.AI 31, Simulation 1,214, Statistics 15, UI.Web 416) |
| Integration tests, whole project, once and alone | 142 green, 7 min 31 s; `SeriesRestartTests` passed |

## Done
**T-6**
- `SeriesRun` loads the model at the start of its run, once, and shares it among its parallel episodes. It disposes it when all its episodes have ended, on every way out: completed, stopped, cancelled, too many failures, fault, lost database, shutdown.
- The row of the model is read in the same transaction as the choice of the next series, at every start and resume. A model that is missing or damaged ends the series as `Failed` with `SeriesFailureReason.ModelUnreadable = 5`; saved results stay and the queue goes on.
- A live run reads the model from the database at its start only (503 `DatabaseNotReady` without one; other brains need no database, as before). A model that cannot be loaded makes the live run `Failed` with the code `ModelUnreadable`. It is disposed after the episode.
- Radius: omitted means the one of the model, another one is 400 `visionRadius`. A model that is unknown or cannot be chosen, a model with another brain and `TrainedModel` without a model are 400 `modelId`.
- Series, live runs and presets answer with the name of the model, series and live runs also with *deleted*.
- *Same conditions* ignores the model id, not the radius.
- **The gap of 0012 is closed:** `ModelInPlayTests.SavedLiveRunKeepsItsBrain` saves a live run with `GoRight` and one with a trained model.

**T-7**
- `TrainingsController`, `ModelsController`, `GET /api/health/trainer`, `modelId` in the three requests, the queue in series and trainings, the block `training` in the options.
- `StartTrainingDtoValidator` checks everything, also the rules between two settings, so a bad request is 400 also when the trainer is off.
- `ApiExceptionHandler` has a status for every new code. `ModelInUse` also has `seriesIds` and `presetNames`. The text of the trainer is only in `GET /api/trainings/{id}`; a test checks that it is neither in an error answer nor in the log of the API errors.

**Files:** `src/AiSandBox.Simulation` (all layers), `src/AiSandBox.Host` (`Controllers`, `Trainings`, `Validation`, `Series`, `LiveRuns`, `Presets`, `ErrorHandling`, `Program.cs`), `src/AiSandBox.Api.Dtos`, `src/AiSandBox.SharedKernel/ErrorCodes.cs`, `SameConditions.cs`, tests. In the UI only what the build and its tests need: `ErrorTexts.cs`, `SeriesTexts.cs`, `ShownLiveRun.cs`.

## What protects a deletion against a new use of the model
| Pair | Protection | Who comes second |
|---|---|---|
| Cancel and start or resume of a series | The lock of `QueueCoordinator`: both are commands of the queue | A start finds no model: 400 `modelId`. A cancel finds the series: 409 `ModelInUse` |
| Cancel and a start that Host has given up and the database commits late | The row of the training: the start has it `FOR KEY SHARE`, the cancel takes it `FOR UPDATE` and looks for series only afterwards | The cancel waits for the late commit and is then 409 |
| Cancel and save of a preset (does not use the coordinator) | The table lock of the presets (`LockPresetsAsync`), which both hold until their commit; the preset reads the model after it. The row lock is a second one here | A preset finds no model: 400 `modelId`. A cancel finds the preset: 409 |
| Cancel and start of a live run | No lock. The live run has its own copy of the file after one read, so a deletion cannot harm it. `LiveRunKeeper` keeps the ids of deleted models, so *deleted* is right in both orders | The live run plays to its end, or is 400 when it reads after the deletion |
| Cancel and save of a live run | Like the start of a series | The save is 409 `ModelDeleted`, unless it was saved before: then it gets that series |

Both sides take their locks in the order presets, then training, so they cannot block each other for ever.

## Decisions and deviations
- **New code `ModelDeleted`** (409). The spec asks for 409 without a code when a live run is saved whose model is gone; `ModelInUse` and `LiveRunStateConflict` say something else.
- **`ISavePreset` returns id, radius and name of the model** instead of only the id. These are values that the server chose, which ADR 0004 allows.
- **`IStartLiveRun` is asynchronous now**, because of the read of the model.
- **The name of the model of a live run is the one at its start.** A rename afterwards does not change it: reading a live run must not need the database.
- **`GET /api/options` lists `TrainedModel`** as a brain. Until T-8 the forms therefore offer it without a way to choose a model, and Host answers 400 `modelId`. T-8 has to close this before a release.
- `RecordingMapping.WithoutZerosAtTheEnd` and the rule for names are shared now, instead of a second copy.

## Open questions and blockers
None.

## For the tester
- New: `ModelInPlayTests` (Simulation), `TrainingsApiTests` (Host), `TrainedModelTests` (integration: API, real database, real brain, real ONNX file; its trainer is in memory and returns `model-r3.onnx`), one test in `CompareSeriesTests`.
- `TrainingStorageTests.ModelInUseIsKeptAndAnEndedSeriesKeepsItsName` is removed. It wrote the columns by SQL; `TrainedModelTests` covers the same through the API.
- `SeriesTestHost.Models.Loaded` counts the models that are not disposed; `Store.SetModelFile` damages or removes one.
- AC-11: 409 is tested for a running, a stopped and an interrupted series and a preset, not for a `Queued` series; `Failed` series after a deletion are not tested.
- AC-17: 1 against 8 threads and running the same live run twice are not tested with a model. A run with 4 threads against one with 1 thread and a restart is.
- AC-18: a running training whose first stage is finished is not tested as a choice, only one before its first result.
- Not tested: a resume at the same moment as a cancel, and a live run that starts between the read of its model and the deletion.

## For the next implementer (T-8, T-9)
**Endpoints**

| Request | Body, answer | Errors |
|---|---|---|
| `POST /api/trainings`, optional `Idempotency-Key` | `StartTrainingDto` → `TrainingStartedDto` (201; 200 repeated) | 400; 409 `TrainingNameTaken`; 503 `TrainerNotAvailable`, `DatabaseNotReady` |
| `GET /api/trainings?skip=&take=` | `PagedListDto<TrainingSummaryDto>` | 400, 503 |
| `GET /api/trainings/{id}` | `TrainingDto` | 404 `TrainingNotFound`, 503 |
| `PUT /api/trainings/{id}/name` | `RenameTrainingDto` → 204 | 400; 404; 409 `TrainingNameTaken` |
| `DELETE /api/trainings/{id}` | 204 | 404; 409 `ModelInUse` with `seriesIds`, `presetNames` |
| `GET /api/models` | `ModelDto[]` | 503 |
| `GET /api/health/trainer` | `HealthDto`, always 200: `Healthy` or `Unhealthy` | |

**What the UI must show**
- 400 of a stage has the field `stages[0].maxTurns`, `stages[0].episodes` or `stages[0].side`; a wrong number of stages has `stages`.
- `OptionsDto.Training` has all defaults and limits. The default of the turns is `DefaultTurnsPerSide` x side. `Rollout` has the numbers for steps per game and games; the formula is in the comment of `RolloutRulesDto`.
- `ModelInUse`: name the series and presets of the answer. `ErrorTexts` has only a general text, and `ApiException` does not carry these two lists yet.
- `TrainerNotAvailable`: the page also needs the command that starts the trainer.
- `ModelDeleted`: *Save* of a live run is disabled when `LiveRunDto.ModelDeleted` is true and it was not saved before.
- `SeriesDto.ModelDeleted`: the name with *(deleted)*.
- `TrainingDto.Failure.TrainerText` is text of a program: plain text only, never as markup or in a notification.
- `TrainingDto.HasUsableModel`: whether *Run* and *Start series* are shown.
- `Queue` (`Before`, `HeldBy` with `Kind`, `Id`, `Name`, `State`) is only there while `Queued`. `Name` is null for a series. `State` `Interrupted` means that the queue waits for the user.
- With a model: send `brain: TrainedModel` and `modelId`, and either no radius or the one of `ModelDto`. `ShownLiveRun.CreateState` sets `ModelName` to null until the first read; T-8 can fill it from the chosen model.
- `SeriesTexts.GetFailureReason` has the text for `ModelUnreadable`; the failure of a live run uses `ErrorTexts`.
