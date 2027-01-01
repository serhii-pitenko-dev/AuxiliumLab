# 0022 implement-2: T-4, T-5

Done: T-4 (queries in Simulation) and T-5 (API in Api.Dtos and Host). Nothing is committed. No blockers.

## Checks
| Check | Result |
|---|---|
| `full-tests.ps1 affected 4e9eab5... -Classes TrainingStorageTests,SelectedRowsTests,TrainingOverGrpcTests,TrainingPointsStorageTests,ModelsOfBothSidesTests` | exit code 0 on the first run: Simulation 1810, UI 1225, Host 638, Decision 104, Integrations.AI 75, Statistics 23, integration 90 (with `MigrationRunnerTests`, added by the script) |
| `engineering/check-references.ps1` | passed, table not changed |
| New unit tests | `ExperimentQueryTests` (Simulation), `ExperimentsApiTests` (Host) |
| Temporary test on PostgreSQL 18 (own container; test file deleted) | passed, see below |

The temporary test ran once with the real Host and a scripted trainer:
- 2 variants started by the API ran to *Completed*; the page had state *Ended* and both counts.
- Every `training` of the page was, as text, the same JSON as `GET /api/trainings/{id}`, for ended and for waiting ones with their place in the queue.
- Snapshot: 400 transactions moved "running" from one of 4 variants to the next while the page was read 682 times. Every answer had exactly one running variant, 3 places in the queue and matching counts.
- List: pages, total, order by id for an equal creation time, `varying_settings` read from the array, counts for a mix of completed, failed, waiting and deleted variants equal to those of the page.
- `experiment` in the list of trainings; 404 after the experiment was deleted.

## API
All names of settings are those of `VaryingSetting`. They are read ignoring case, as other names.

| Endpoint | Answer |
|---|---|
| `POST /api/experiments` (`Idempotency-Key`) | 201, or 200 for a repeated one: `{"id":7,"name":"Exits","seed":5}` |
| `GET /api/experiments?skip=&take=` | `{"items":[...],"total":9}` |
| `GET /api/experiments/{id}` | the experiment |
| `POST /api/experiments/{id}/stop`, `DELETE /api/experiments/{id}` | 204 |

Request:
```json
{"name":"Exits","variants":3,
 "training":{"learns":"Enemies","enemies":{"count":1},"seed":5,"stages":[{"width":10,"height":10}]},
 "settings":[
  {"setting":"ActorBrain","brains":[{"brain":"Random"},{"brain":"TrainedModel","modelId":3},{"brain":"TrainedModel","modelId":5}]},
  {"setting":"VisionRadius","numbers":[7,null,null]}]}
```
- Required: `variants`, `settings`. `training` can be omitted (all defaults).
- `EnemyValue` is the value of the common way, `training.enemies.way`; `count` and `value` are omitted there.
- A common radius next to a model is ignored for this variant, also when the brain is a common model.

List item:
```json
{"id":3,"name":"Exits","varyingSettings":["ExitReward"],"created":"2027-01-01T10:00:00+00:00",
 "status":{"state":"Running","variants":4,"left":3,"ended":2,"failed":1,"deleted":1}}
```
One experiment: the same fields, and
```json
{"gameSettings":["EnemyValue"],"timeLeft":{"seconds":420.5},"variants":[{"variant":2,"training":{"id":12}}]}
```
- `status.state`: `Queued`, `Running`, `Ended`. `status.variants` is the number at the start.
- `training` is the whole `TrainingDto` (shortened here).
- `timeLeft`: `null` when no variant runs; `{"seconds":null}` when it is not known yet. Not rounded.
- `TrainingDto` and `TrainingSummaryDto`: `"experiment":{"id":3,"name":"Exits","variant":2}` or `null`.
- Options, `training`: `variants` (`min` 2, `max` 10, `default` null), `maxExperimentNameLength` (46), and `varyingSettings` in `withEnemies` and `withoutEnemies` of every mode.

## Errors
| Status, code | Extra fields |
|---|---|
| 404 `ExperimentNotFound` | - |
| 409 `ExperimentNameTaken` | `name` (the taken one, can be `Exits v2`), `isOfTraining` |
| 409 `ExperimentInUse` | `variants`: `[{"trainingId":12,"variant":1,"name":"Exits v1","seriesIds":[3],"presetNames":["Large"],"trainingNames":[]}]` |
| 409 `ExperimentPartlyDeleted` | `variants`: the same with the one that is left |
| 400 `ValidationFailed` | `errors`, from the checks in Host |
| 400 `InvalidEpisodeSetup` | `errors`, from Simulation |

Field paths, `r` = row and `v` = variant - 1, both from 0. Checked in this order: when a row is wrong, the variants are not checked.

| Path | Text |
|---|---|
| `variants` | `'Variants' must not be empty.`, `'Variants' must be between 2 and 10. You entered 11.` |
| `name` | as for a training, 1 to 46 |
| `training.name` | `Must be omitted: every training is called like the experiment, with the number of its variant.` |
| `idempotencyKey` | as for a training |
| `settings` | `Must have at least one setting that varies.`, `Must have at most 20 settings.` |
| `settings[r]` | `Must be given.` (null) |
| `settings[r].setting` | `Must be one of: ...`, `Is already in another row.`, `Has no meaning in this training and must be omitted.`, `Has no meaning, because every variant plays with the radius of its model.` |
| `settings[r].numbers` or `.brains` | `Must be given.`, `Must have one value for each of the 3 variants, but has 2.`, `Must be omitted for a brain.` (numbers), `Must be omitted for a setting that is no brain.` (brains) |
| `settings[r].numbers[v]` | `Must be given.`, `Must be a whole number.`, `Must be above 0 in every variant.` (value of the enemies), `Must be null, because the variant plays with the radius of its model.`, or the text of the ordinary field |
| `settings[r].brains[v]` | `Must be given.`, or the text of the ordinary field, also for its `modelId` |
| `training.<field>` of a setting in a row | `Must be omitted, because it varies.` |
| `training.<field>`, also `training.stages[i].<field>` | the text of the ordinary field when all variants have it, otherwise it begins with `Variant 2: ` or `Variants 2, 3 and 4: ` |

Errors of Simulation have the same paths, but their text always begins with the variants, also at a cell. Examples:
- `training.stages[0].maxTurns`: `Variant 2: Stages[0].MaxTurns is 3000, which gives 309000 steps of all actors, but at most 100000 are possible.` (AC-11)
- `settings[1].numbers[1]` and `settings[1].numbers[3]`: `Variants 2 and 4: Enemies.Count is 40, which gives 40 enemies on a map of stage 1 ... Enemies.Count is 50, ...`. Simulation joins different texts at one setting (implement-1, 8), so each cell has the texts of all.

## Decisions to know
1. **Omitted turns** that do not fit another variant are refused by Simulation, after the look for the key. Given ones are refused in Host, as for a training.
2. **AC-20, counts not added.** The doubles are enough: 333 of 1,000 is above 332 of 997, and for all shares of up to 1,000 episodes different ones have different doubles and equal ones the same. A unit test tries every pair of count and number.
3. **R while a stage is finishing** and others wait: the time of the waiting stages, as the page of a training shows it. R is 0 only when the last stage is finishing. Requirement 19 can also be read as 0 in both cases, which would leave out whole stages.
4. **One source**: `ExperimentStatus` derives state and counts for list and page. The list counts per experiment in the database.

## Deviations and additions
1. `gameSettings` in the answer of an experiment is not in the plan: the UI needs to know which settings change the game (requirement 18), and only Simulation knows it.
2. `InvalidExperimentException` also has `VaryingSettings`. Without it the handler of the errors could not find the row of a setting.
3. `ExperimentStatus` and the other results are in `Contracts/`, as the rules want it for results.
4. UI: no change in `src`. Five test files got the new required fields of the DTOs.
5. New types that the plan does not name: `VaryingField` (a setting in the request of a training), `ExperimentErrors` (paths and texts), `TimeLeftOfExperiment`.

## What my tests do not prove yet
- **PostgreSQL**: no permanent test reads the list or the page from the real database. The results above come from a test that is gone; TT-3 should cover them, above all the snapshot.
- **A known time left in a real run**: tested with values by hand; in a whole run only "not known yet" and "no variant runs".
- **Repeated start through HTTP**: that Host refuses nothing that Simulation would refuse now follows from the order of the checks; no test repeats a key against a real database with changed rules, a trainer that is off, or a deleted variant.
- **409 from real commands through HTTP**: the answers are tested with exceptions of a fake.
- **A model that is deleted or of the other side**, through HTTP: only in Simulation (implement-1). The mapping of `ModelId` to a cell has no test of its own.
- **Speed** of the list with many experiments was not measured.
- AC-14 was not part of this task.

## Files
- Simulation, new: `Contracts/` (`TrainingExperiment`, `ExperimentState`, `ExperimentStatus`, `ExperimentSummary`, `ExperimentList`, `ExperimentProgress`, `IGetExperiment`, `IListExperiments`), `Application/Queries/GetExperiment/`, `Application/Queries/ListExperiments/`. Changed: `TrainingProgress`, `TrainingSummary`, `InvalidExperimentException`, `SavedTraining`, `StartExperimentHandler`, `ExperimentValidator`, `ExperimentReader`, `TrainingReader`, `SimulationModule`.
- Api.Dtos, new: `StartExperimentDto`, `VaryingSettingDto` (with `VaryingBrainDto`), `ExperimentStartedDto`, `ExperimentDto` (with `ExperimentVariantDto`, `ExperimentTimeLeftDto`), `ExperimentStatusDto`, `ExperimentSummaryDto`, `TrainingExperimentDto`, `VariantInUseDto`. Changed: `TrainingDto`, `TrainingSummaryDto`, `TrainingDefaultsDto`, `TrainingOptionsDto`.
- Host, new: `Controllers/ExperimentsController`, `Trainings/ExperimentMapping`, `Trainings/VaryingField`, `Validation/StartExperimentDtoValidator`, `Validation/ExperimentErrors`. Changed: `OptionsController`, `ApiExceptionHandler`, `InvalidRequest`, `TrainingMapping`, `Program`.
- Tests, new: `ExperimentQueryTests`, `ExperimentsApiTests`. Changed: `InMemorySeriesStore.Experiments`, `InMemorySeriesStore.Trainings`, `SeriesTestHost`, `SavedTrainingTests`, `TrainingsApiTests`, `OptionsApiTests`, and in the UI `TestData`, `ChartData`, `TrainingsPageTests`, `DeleteInEveryListTests`, `DeleteSelectedTests`.
