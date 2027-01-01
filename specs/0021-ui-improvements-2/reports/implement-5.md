# Implementation 5: T-9, T-10

T-9 and T-10 are done. Nothing is committed. The local database was not touched. The migration has run only on test databases, and its `Down` has never run.

## Changed
- **Calculation**: new `EnemyWay.cs`, `EnemyAmount.cs` in `AiSandBox.SharedKernel`: number, largest value, short text for the name. Whole numbers only.
- **Simulation**: settings of trainings, series, live runs and presets have the way and the value (`EnemyAmount`); `MapSettings.EnemyCount` stays the calculated number. `EnemyRules.cs` has the refusals. Limits, proposal, default turns and `TrainingGames` take the number of the stage. The automatic name has `e3`, `e3%`, `e3a`, `e3s`.
- **Storage**: `enemy_way`, `enemy_value` in `trainings`, `series`, `presets`; `trainings.enemy_count` can be null (only a fixed number has it). Migration `20261227140702_EnemyWays`: existing rows get the fixed number they had; series on a ready map get no way.
- **API**: `enemies.way/count/value`; answers also have the calculated `count` (null in a training that is not fixed); `enemyCount` per stage and in the proposal; query `enemyWay/enemyCount/enemyValue`; options `ways`, `value`, `valueDecimals`. New `EnemyAmountRules.cs`.
- **UI.Web**: only what it needs to compile and to work with a fixed number (`ApiClient.cs`, `ShownLiveRun.cs`, `RunAxis.cs`, `RunSetting.cs`, `TrainingPage.razor`, `StageProgress.razor`, `TrainingForm.cs`).
- **Tests**: new `EnemyAmountTests`, `EnemyWaysApiTests`, `tests/Shared/TrainingDefaults.cs`; round trips on PostgreSQL in `PresetStorageTests` and `TrainingStorageTests`; the migrated numbers in `TrainingPointsMigrationTests`; more cases in `TrainingNameCases.cs`.

Changed expectations of existing tests:
- Answers and settings have the way and the value; there is one more migration.
- Three old migration tests no longer compare `xmin` for `trainings`, `series` and `presets`, because the new migration writes these rows. They still compare all old columns.
- `TrainingOverGrpcTests` still expected names without `s3`, left over from T-7 (that report says the class was not run). 4 cases failed; I corrected the two names.

## Run
At most 2 test processes at once.

| What | Result |
|---|---|
| Build of the solution, `check-references.ps1` | no warnings, no violations |
| `dotnet ef migrations has-pending-model-changes` | no changes |
| `Simulation.UnitTests` | 1553 passed |
| `Host.UnitTests` | 553 passed |
| `UI.Web.UnitTests` | 900 passed |
| `Decision`, `Statistics`, `Integrations.AI` unit tests | 92, 21, 72 passed |
| `PresetStorageTests`, `TrainingStorageTests` | 14, 4 passed |
| `SeriesRequestTests`, `LiveRunTests`, `EnemiesTests` | 6, 6, 5 passed |
| `EnemiesMigrationTests`, `OldSeriesTests` | 1, 5 passed |
| `TrainingOverGrpcTests`, `SeriesReadyMapsTests`, `SeriesFiguresTests` | 22, 9, 9 passed |
| Also, because I changed them: `MigrationRunnerTests`, `LargerMapsTests`, `DatabaseTemplateTests`, `SeriesRequestKeyTests`, `RecordingViewingTests` | 6, 7, 4, 5, 9 passed |
| `TrainingSides-`, `TrainingPhases-`, `TrainingPointsMigrationTests` | 1 each, passed |

`PresetStorageTests`, `TrainingStorageTests`, `EnemiesMigrationTests`, `TrainingOverGrpcTests` and `DatabaseTemplateTests` first failed because of test expectations or my new tests, and passed after I corrected the tests. The program was not changed for them.

`StartTrainingPageTests.LeavingAsksWhileTheStartIsNotConfirmed(True)` (UI.Web) failed once: the dialog was still open after 30 s. It then passed twice alone and in two full runs of the project. I did not find the cause.

`SeriesRecordingBufferTests` was not run, so there is nothing new about the `shutdown` case.

**Not checked:** the heavy project (changed, only compiled), the other integration classes, a browser, speed.

## Deviations and choices
- **Presets are not JSON.** The plan says so, but they are a table with columns. So the migration adds the two columns there too and sets the fixed number.
- The value is also saved for a fixed number, so there are no half-empty settings in the database.
- Too many enemies in a training: the error names the stage with the most cells. What is possible there is possible in every stage.
- An explicit way `FixedNumber` without `count` is refused; without way and count there are no enemies, as today.
- With a ready map, a way without its value gets two errors: the way must be omitted, and the value is missing. The second one is misleading, but only a raw request can cause it.
- `Down` gives a training that is not fixed its rounded value as the number, because the old version knows only one number. A queued one would play with other numbers.
- Names have at most 39 characters (`PPO enemies 150x100 b50 r10 s10 e49.99%`). This value is refused on that map, so the common table has the case with 10x10.

## Open for later tasks
- T-11: the form has no way yet, so its name test uses only the cases with a fixed number (`KeysWithFixedNumber`); switch it to `Keys`. `SeriesTexts.GetEnemies` shows no number for a training set in another way.
- T-19: `.claude/rules/shared-kernel.md` says the UI never gets value objects of SharedKernel, but the plan lets the form use `EnemyAmount`. The rule needs the exception.

## Open questions
None.
