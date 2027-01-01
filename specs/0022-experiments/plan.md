# Plan: 0022-experiments

Spec: `spec.md` (approved 2026-12-31). Branch: `feature/0022-experiments` from `main` (4e9eab5), merged dependencies: none (0019, 0021, 0023 are in `main`).

Order: data and commands, queries, API, form, page and lists, documents. One implementer session per task group: T-1 to T-3, T-4 and T-5, T-6 and T-7, T-8 to T-10, T-11 to T-13, T-14. A commit after each group.

## Decisions

### Data
- **Aggregate** `Experiment` (Simulation, `Domain/`): id, name, normalized name, request key, number of variants at the start, varying settings, created. No values and no seed: they are read from its trainings. `Training` gets `ExperimentId` and `Variant` (both or none), set only at its creation. No list of trainings in the aggregate.
- Id from the sequence before the save, as with a training, because the automatic name has it.
- **Varying settings**: enum `VaryingSetting` in `Contracts/`, one value per setting of requirement 4, saved as an array of texts. `VaryingSettings.GetAll(learns, hasEnemies)` derives the possible ones from `TrainingSettings.GetDefaults`; no second table of what has a meaning. Whether a setting changes the game itself (requirement 18) is said there too.

### Start
- **Command** `StartExperimentCommand`: name, varying settings, one `TrainingSettings` per variant (with its `UseRadiusOfModel`), one list of stages, seed, request key. Host makes the variants from the common request and the rows, so the request cannot express any other difference. Simulation checks again that the variants differ only in the varying settings.
- **API request** `StartExperimentDto`: `name`, `variants` (number), `training` (the `StartTrainingDto` of today, its `name` must be omitted), `settings`: rows of `setting`, and either `numbers` or `brains` (`brain`, `modelId`), one per variant. In the row of a vision radius the value is null exactly for a variant that plays with a model; a common radius counts only for the variants without a model.
- **Checks in Host**: first the rows (requirement 9), then every variant as a `StartTrainingDto` with the existing `StartTrainingDtoValidator`; no copy of its rules. An error that is equal for all variants keeps its field (`training.<field>`); one of a single cell gets `settings[r].<numbers|brains>[v]`; any other keeps the field of the training and its text begins with the variants: *Variants 2 and 4: ...*.
- **Checks in Simulation**: `TrainingSettingsValidator.Check` for every variant; the first error of each variant, those at the same setting together, in one `InvalidExperimentException` with setting, text and variants.
- **Stages** are resolved once with the settings of variant 1 (in Host where turns or marks are omitted, in Simulation where the stages are), then checked against every variant.
- **Order of the handler** as in `StartTrainingHandler`: key, checks, trainer, lock, key again, create all in one transaction. The places in the queue are end + 0, 1, 2...
- **Models** of all variants are locked once, in ascending order of their ids, before the first variant is made: `ModelsToUse` gets a form for many ids. Locks per variant could wait for each other.
- **Names**: `Training.CreateDefaultName` is split into parts, so that an experiment can leave out those that vary and then the last ones until 46 characters. The form has the same in `NameOfHost`; both are tested with one table of cases.
- A taken name: `ExperimentNameTakenException` with the name and whether it belongs to a training; also after a unique index refused the save. An automatic name takes the next id.

### Stop and delete
- Both run completely inside one `QueueCoordinator.ExecuteAsync`, so nothing starts between the steps. Step 1 (one transaction): the waiting ones, for a delete also the ended ones. Step 2: `CancelRunAsync`, then a second transaction that looks at the state again.
- Order of the locks everywhere: presets, experiment, trainings by id. `CancelTrainingHandler` takes the lock of the experiment too, and deletes the experiment with its last training.
- The part of `CancelTrainingHandler` that looks for users of a model and keeps its last name moves to one class that all three commands use.
- *Stop* keeps the running one when it has ended by itself. *Delete* removes it then too, unless its model is used: `ExperimentPartlyDeleted` (409), and the experiment stays with this variant.
- Refused delete: `ExperimentInUseException` (409) with the users per training.

### Queries
- `IGetExperiment`: one snapshot with all remaining trainings as the existing `TrainingProgress`, their numbers, state, counts and time left. `IListExperiments`: pages, by creation and id descending.
- State and counts are calculated in one place (`ExperimentStatus` in Simulation) from the states of the trainings, for the list and the page.
- **Time left** is calculated in Simulation from exact running times (`RunningTimeLeft` for R); the UI only rounds and words it.
- Sorting, best success, and the remark about different conditions are in the UI (`ExperimentTable`), from counts of the answer. `TrainingStageDto` gets the counts behind the shares when the double is not enough to tell equal shares; the implementer checks that and says so in the report.

### API
- `POST /api/experiments` (header `Idempotency-Key`), `GET /api/experiments?skip=&take=`, `GET /api/experiments/{id}`, `POST /api/experiments/{id}/stop`, `DELETE /api/experiments/{id}`.
- `TrainingDto` and `TrainingSummaryDto`: new `experiment` (`id`, `name`, `variant`) or null.
- `GET /api/options`, training: limits of the number of variants and the longest name of an experiment; the varying settings per mode, with and without enemies, in `TrainingDefaultsDto`.
- Error codes: `ExperimentNotFound`, `ExperimentNameTaken`, `ExperimentInUse`, `ExperimentPartlyDeleted`.

### Form
- **No copy of the checks**: what `TrainingForm` has of one training is split into `TrainingValues` (the values of all settings that can vary, immutable, with the own radius and that of the model) and `TrainingConditions` (mode, way of the enemies, values and stages: meaning, radius, numbers of enemies, room, calculated values, and all local checks). The form without the switch uses one `TrainingConditions`; with it one per variant. Refusals of the server stay in the form.
- This split is T-8, a change without new behavior: all existing tests of the form stay unchanged and green before T-9 begins.
- `VariantTable`: switch, number, rows, cells, remarks about removed rows. A row is a setting with one cell per variant. The value from before a model is kept in the cell, as in the form of today.
- Calculated values of a stage are ranges: calculated per variant, then lowest and highest, one text when they are equal.
- An error of a stage that only some variants have stands at the field of the stage and names them.
- The proposal uses the conditions of variant 1. The version number of spec 0023 is also raised by the switch, rows and cells.
- Files: `VariantTable.cs`, `VaryingRow.cs`, `VariantTable.razor`, `VariantCell.razor`; `StartTrainingPage.razor` only hosts them.
- Sending: `ExperimentStart` as `RepeatableStart`, `CommandSender.StartExperimentAsync`; the form has one open start at most, of either kind.

### Pages
- Addresses: `/experiments`, `/experiments/{id}`; `likeExperiment=<id>` at New training; Charts takes `training` several times.
- Charts already shows up to 10 trainings, added by its dialog, and reads them in one round. `ShownTraining` gets the number of its variant from the answer.
- The page of an experiment reuses `TrainingTexts`, `TimeLeftText.Round` and the texts of the settings.

## New packages, project references, migrations
- Packages and project references: none.
- Migration `Experiments` (Simulation): table `experiments` (unique `normalized_name`, unique `request_key`); `trainings.experiment_id` (foreign key, no cascade) and `trainings.variant`, both nullable, unique together. No values for old rows.

## Feasibility checks
| Check (from the spec) | How | Result |
|---|---|---|
| Charts can show several trainings from its address | read `ChartsPage`, `ChartsView`, `TrainingSet` | confirmed by reading: the set holds 10, is read in one round, and a deleted one is reported once; only the parameter is for one |
| The form can check several trainings without a copy of its code | read `TrainingForm`, `TrainingStageFields` | confirmed by reading: the local checks depend only on values, mode, way and stages. Needs the split of T-8 |
| Several trainings in one transaction under the lock | read `QueueCoordinator`, `SeriesDatabase`, `SeriesUnitOfWork` | confirmed by reading |

## Integrations
| Integration | Protocol | Contract (.proto file / endpoint) |
|---|---|---|
| Trainer (exists) | gRPC | `contracts/trainer.proto`, unchanged |

## Implementation tasks (implementer)
| Id | Context / layer | Task | Files | Read first | Serves | Depends on |
|---|---|---|---|---|---|---|
| T-1 | Simulation, Migrations | `Experiment`, `VaryingSetting(s)`, experiment and variant in `Training`, name in parts, mapping, unit of work, unique names, migration `Experiments` | new `Domain/Experiment.cs`, `Contracts/VaryingSetting.cs`, `VaryingSettings.cs`, `ExperimentLimits.cs`; `Training.cs`, `TrainingMapping.cs`, new `ExperimentMapping.cs`, `SimulationDbContext.cs`, `ISeriesUnitOfWork.cs`, `SeriesUnitOfWork.cs`, `DatabaseErrors.cs`, `AiSandBox.Migrations` | rule `migrations.md`, `TrainingSettings.GetDefaults`, `tests/Shared/TrainingNameCases.cs` | AC-4, 13, 25 | - |
| T-2 | Simulation | Start: command, handler, checks of all variants, models locked together | new `Application/Commands/StartExperiment/`, `Contracts/StartExperimentCommand.cs`, `IStartExperiment.cs`, exceptions; `ModelsToUse.cs`, `SimulationModule` | `StartTrainingHandler.cs`, `TrainingSettingsValidator.cs`, `ProposedStages.cs` | AC-5, 7, 9, 11 to 14 | T-1 |
| T-3 | Simulation | Stop, delete, last training deletes the experiment; shared class for the users of a model | new `Application/Commands/StopExperiment/`, `DeleteExperiment/`; `CancelTrainingHandler.cs` | `QueueCoordinator.cs`, `TrainingRun.cs`, `LiveRunKeeper.cs`, `PresetList.cs` | AC-15 to 18 | T-2 |
| T-4 | Simulation | Queries: one experiment, list, state, counts, time left; experiment in the answers of trainings | new `Application/Queries/GetExperiment/`, `ListExperiments/`, `ExperimentReader.cs`; `TrainingReader.cs`, `SavedTraining.cs`, `TrainingProgress.cs`, `TrainingSummary.cs` | `RunningTimeLeft.cs`, `DatabaseReader.cs`, `QueueReading.cs` | AC-19, 20, 22, 29 | T-3 |
| T-5 | Host | API: DTOs, validator, mapping, controller, options, error codes | `Api.Dtos` (`StartExperimentDto`, `VaryingSettingDto`, `ExperimentDto`, `ExperimentSummaryDto`, `TrainingExperimentDto`...), `ExperimentsController.cs`, `Validation/StartExperimentDtoValidator.cs`, `Trainings/`, `ApiExceptionHandler.cs`, `ErrorCodes.cs`, `OptionsController.cs` | `StartTrainingDtoValidator.cs`, `TrainingMapping.cs`, `InvalidRequest.cs`, rule `host-api.md` | AC-2, 7, 11, 12, 19 | T-4 |
| T-6 | UI | API client, start with key, error texts, addresses | `IApiClient.cs`, `ApiClient.cs`, `CommandSender.cs`, new `ExperimentStart.cs`, `ErrorTexts.cs`, `Routes.cs`, `TopMenu.razor` | `TrainingStart.cs` | AC-12 | T-5 |
| T-7 | UI | List of experiments; column and link in Trainings and on the page of a training | new `Features/Training/Experiments/ExperimentsPage.razor`; `TrainingsPage.razor`, `TrainingPage.razor` | `TrainingTable.cs`, `Paging` | AC-19 | T-6 |
| T-8 | UI | Split of the form without new behavior | `TrainingForm.cs`, `TrainingStageFields.cs`, new `TrainingValues.cs`, `TrainingConditions.cs` | `EnemyAmounts.cs`, `EnemyRoom`, `SideBrains` | AC-1 (switch off) | T-7 |
| T-9 | UI | Variants in the form: table, cells, checks, ranges, proposals, name, size, seed text | new `VariantTable.cs`, `VaryingRow.cs`, `VariantTable.razor`, `VariantCell.razor`; `TrainingForm.cs`, `StartTrainingPage.razor`, `SeedField.razor`, `SettingTexts.cs`, `app.css` | requirements 1 to 8, 10 | AC-1 to 10, 13 | T-8 |
| T-10 | UI | Sending of an experiment, refusals at cells, lost answers | `TrainingForm.cs`, `StartTrainingPage.razor` | requirement 9 | AC-7, 11, 12 | T-9 |
| T-11 | UI | Page of an experiment: table, sorting, best, remarks, time left, *Stop*, *Delete*, late answers | new `Features/Training/Experiments/ExperimentPage.razor`, `ExperimentTable.cs`, `ExperimentTexts.cs`, dialogs | `TrainingPage.razor`, `PollingComponent`, `TimeLeftText.cs`, requirements 12, 13, 16 to 19 | AC-16, 17, 20 to 22, 29 | T-10 |
| T-12 | UI | Charts with several trainings and the number of the variant | `Routes.cs`, `ChartsPage.razor`, `ChartsView.razor`, `ShownTraining.cs`, `ChartTexts.cs`, `LineTooltip.cs`, `TrainingCharts.razor` | requirement 20 | AC-23 | T-11 |
| T-13 | UI | *Start similar* of an experiment | `FormSource.cs`, `FilledFormPage.cs`, `StartTrainingPage.razor`, `TrainingForm.cs` | requirement 21 | AC-24 | T-12 |
| T-14 | docs | `glossary.md` (*experiment*, *variant*), `overview.md` (tables, flow *train a model*), tooltips | - | requirement 24 | - | T-13 |

Before every hand-over the implementer runs `full-tests.ps1 affected -Classes ...` with the classes below that the task touches.

## Test tasks (tester)
What the code did before (requests, names, schema, messages to the trainer) is recorded from a scratch clone of the base commit, never from the branch.

| Id | Kind (unit/integration/e2e) | Covers | Notes |
|---|---|---|---|
| TT-1 | unit (UI) | AC-1 to 10, 12 (form), 13 (form) | rows, cells and ranges by hand-written numbers; request with the switch off equal to that of the base commit; held back proposals |
| TT-2 | unit | AC-3, 4, 7, 11, 13, 22 | Simulation and Host; every setting of requirement 4; the list of wrong requests of requirement 9 |
| TT-3 | integration | AC-9, 11, 12, 15, 18, 19, 25 | new `ExperimentStartTests`, `ExperimentsMigrationTests` with the schema of the base commit; starts at the same time; a save committed after its time-out |
| TT-4 | integration | AC-14 | `TrainingOverGrpcTests`: messages of a variant equal to those of the ordinary training, scripted trainer with hits |
| TT-5 | integration | AC-16 to 18 | new `ExperimentDeletionTests`: a preset saved at the same moment in both orders, Host down between the two steps, users of models of both sides |
| TT-6 | unit (UI) | AC-16, 17 (dialogs), 19 to 24, 29 | table with known results, both directions, equal shares, held back answers |

Integration classes that the change can affect besides the new ones: `TrainingStorageTests`, `TrainingOverGrpcTests`, `TrainingPointsStorageTests`, `SelectedRowsTests`, `ModelsOfBothSidesTests`, `PresetStorageTests`, `TrainedModelTests`, `MigrationRunnerTests`.

## One-off checks
| Id | Covers | Run by (tester / Architect for UI or subagents) | Command or steps | Expected |
|---|---|---|---|---|
| OC-1 | AC-27 | tester | Host of the branch on a scratch database with the real trainer: an experiment with 2 variants, one stage of 100 episodes | both end, page and Charts show what the saved points say |
| OC-2 | AC-26 | Architect | the same Host, browser; 10 variants with 5 settings, long names, narrow window, keyboard | as in the AC. The UI has no dark theme (found in 0023), so that half of the AC is checked only as the absence of colors of its own |

No measurement of speed or memory in this feature.

## Manual checks (user)
After the full run. The local database gets the migration first, with a backup and only after the user's yes.

| Covers | Steps | Expected |
|---|---|---|
| AC-28 | New training with *Several variants* on, 3 or 4 variants and two settings; then the page of an experiment | the form is not overloaded, the table is clear |

## Review focus (reviewer)
- With the switch off nothing has changed: request, name, checks, proposals. The split of the form is the largest risk.
- All or nothing at the start; the key is looked up before every possible refusal.
- Order of the locks (presets, experiment, trainings by id) in all commands, also against a start that was given up.
- Nothing of a stopped or deleted experiment runs or is saved later; what ended by itself is kept by *Stop*.
- A model in use is never deleted, and no row refers to an experiment that is gone.
- State, counts and possible settings have one source each.
- Exact comparison of shares; the radius of a model per variant.
- Invariants: no `Guid`, `DateTime.Now` or shared state in `Domain/` and `Application/`.

## Risks
- `TrainingForm.cs` has 1,076 lines and many tests; the split can take longer than planned. It is a commit of its own, so it can be taken back alone.
- The commands with two transactions are the hardest part to test; the in-memory store of the unit tests has to know experiments too.
- The feature is as large as 0023. `state.md` is updated after every task group, so another session can go on.
