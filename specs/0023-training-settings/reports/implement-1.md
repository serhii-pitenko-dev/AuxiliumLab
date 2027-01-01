# Implement 1: T-1, T-2, T-3

Done: T-1, T-2, T-3. Nothing is committed.

## Tests

- `full-tests.ps1 affected 61cff9b -Classes ...`: exit 0. Passed: Simulation 1639, Host 565, UI 1123, Decision 92, Statistics 23, Integrations.AI 72, integration 101; none failed or skipped.
- Classes: `PresetStorageTests`, `SeriesRequestKeyTests`, `TrainingStorageTests`, `TrainingOverGrpcTests`, `LiveRunTests`, `EnemiesTests`, `SeriesRequestTests`, `CollisionsMigrationTests`, `EnemiesMigrationTests`, `EnemyWaysMigrationTests`, `LargerMapsTests`, `TrainingPhasesMigrationTests`, `TrainingPointsMigrationTests`, `TrainingSidesMigrationTests`, `OldSeriesTests`, `MigrationRunnerTests`, `DatabaseTemplateTests`.
- `check-references.ps1`: exit 0, its table is unchanged.
- No reference fixture (hashes, episodes, old model) was changed.
- Not run: the heavy tests. I only read `TrainingBySpecTests`: its settings look possible under the new rule.
- The migration ran only in the databases of the test containers, not in the local one.

## What was done

**T-1, room for the enemies**
- `SharedKernel/EnemyAmount.cs`: `GetCells`, `GetLimit`, and `GetLargestValue` with a limit.
- `Simulation/Domain/EnemyRules.cs`, `EpisodeSetupValidator.cs`: the room is checked for a new live run, series and preset. `EpisodeSetupValidator.Validate` has no room check, so resumed series, old trainings and the replay of a saved live run are not refused by it.
- Host: the check of the number left `EpisodeSettingsValidator`, `EnemyAmountRules`, `EnemySettingsDtoValidator` and `StartTrainingDtoValidator`.

**T-2, stages**
- `TrainingStageSettings.EnemyCount` (typed number). `TrainingSettings.GetEnemyCount` is the only place that decides between it and the calculated one; the map, the steps per turn and the default turns go through it.
- A stage can be from 2x1; the proposal keeps its own minimum of 10x10 (`ProposedStages.MinWidth`, `MinHeight`) and uses the block share. Stages without room are left out; a largest map without room is refused.
- `TrainingSettingsValidator.Check` is called after the lookup of the request key and before the trainer is asked. Order: limits, marks, distance, number, turns.
- The default name has `m` when a stage has a typed number.
- `GamesWithFewerEnemies`: counted in `TrainingGame`, `TrainingGames`, `StageOutcomes`, saved with the stage. Null for a stage without enemies and for stages of before.
- Migration `20270101123806_StageEnemies`: two nullable columns, no change of data.

**T-3, Host**
- `StartTrainingStageDto.EnemyCount`, `TrainingStageDto.IsEnemyCountTyped` and `GamesWithFewerEnemies`, `ProposedStagesQueryDto.BlockSharePercent`, `TrainingOptionsDto.ProposalWidth` and `ProposalHeight`; mapping, options and validators.

**UI, only so that it compiles and works as before**: `EnemyAmounts.cs`, `TrainingForm.cs`, `StartTrainingPage.razor` (the proposal uses the limits `ProposalWidth` and `ProposalHeight`).

`git status` has the full list of files.

## New tests

- Simulation: `EnemyRoomTests` (formula, limit and one more, typed number, name, proposal, order of errors, count of games).
- Host `TrainingsApiTests`: `NumberOfAStageArrivesInTheCommandAndCountsForItsTurns`, `AnswerHasTheNumberThatCountsAndWhetherItWasTyped`, `EnemiesWithoutRoomAreRefusedWithoutTrainerAndDatabase`, and new rows in the tests of wrong settings. `EnemyWaysApiTests.ProposalIsRefusedForTheSameReasons`: new rows.

## Existing tests that were adapted

| Test | Change | Reason |
|---|---|---|
| Simulation `EnemyTrainingRulesTests`, `EnemyAmountTests`, `SavedTrainingTests`, `InMemorySeriesStore.Trainings` | signatures, new member | new parameters |
| Simulation `TrainingRulesTests` | signatures; wrong sizes are now 1 wide and 0 high (were 9) | smaller stages |
| Simulation `EnemyWaysTests` | `FiftyEnemies...`: the training starts with 20x20, not 10x10; `ThousandTurns...`: distance 1 | no room on 10x10 |
| Simulation `EnemyTrainingStagesTests.EveryProposalFollowsTheSpec` | the expected proposal knows the room | new rule of the proposal |
| `Shared/TrainingNameCases` | 49.99% is now 27.49% | the most that fits on 10x10 with 50% blocks |
| Host `EnemiesApiTests` | `EveryLimitIsAccepted` on 150x100; `LongestEpisode...` on 10x10 (was 3x2) with distance 1; `TooManySteps...` with distance 1 | room |
| Host `EnemyWaysApiTests.TooManyEnemiesAreRefusedWithTheLargestValue` | rows of `/api/series` and `/api/presets` removed | see below |
| Host `OptionsApiTests`, `TrainingsApiTests` | new limits and fields | new API |
| UI `TestData`, `StartTrainingPageTests` (width 9 is now 1), `TrainingFormTests` (height 9 is now 101) | new limits and fields | 9 is valid now |
| Integration `EnemiesTests.PresetAndSavedLiveRunKeepBothSides` | the presets at the limits have a map of 150x100 | no room on 10x10 |
| Integration, tests of migrations (`EnemiesMigrationTests`, `EnemyWaysMigrationTests`, `LargerMapsTests`, `TrainingPhasesMigrationTests`, `TrainingPointsMigrationTests`, `TrainingSidesMigrationTests`, `OldSeriesTests`, `MigrationRunnerTests`, `DatabaseTemplateTests`, `CollisionsMigrationTests`) | one migration more; the two new columns are left out of the comparison of rows (`SavedRows.LaterColumnsOfStages`) | new migration |

**Coverage that moved.** For series and presets the number is now checked in Simulation behind the database, which the Host unit tests do not have. The rule itself is covered by `EnemyWaysTests` and `EnemyRoomTests`. The refusal with its field path over the API for these two is **not covered by any test until TT-3**.

## Deviations and decisions

1. `ProposedStagesQueryDtoValidator` still checks the room in Host. A proposal has no request key, and its fields are named `enemyCount` and `enemyValue`, while Simulation names `Enemies.Count` and `Enemies.Value`.
2. A number without room now has the code `InvalidEpisodeSetup` instead of `ValidationFailed`, because Simulation refuses it. The field paths are the same.
3. `StartTrainingDtoValidator` still checks distance and turns. It leaves out the error of the turns when the number does not fit, so that there is one error.
4. `EnemyAmount.GetCells` is public, so that AC-10 can compare it with the generator.
5. The plan does not name the API field of the count of games: it is `gamesWithFewerEnemies`.
6. A new stage with enemies starts with 0. A stage that was waiting before the migration has null until it is played and saved.
7. The error of the distance proposes "a stage without enemies" in every mode, as the spec says, although only trainings of the hero can have such stages.

## Open

- For T-4 and T-5: the UI does not send `blockSharePercent` with its query of the proposal, so Host uses 20%. Its form still checks the number only against 50, so the refusal comes from Host. The name that the UI proposes has no `m` yet, and the shared name cases have no row with `m`.
- Later migrations (T-8, T-10) change the counts in the migration tests again.
- No blockers.
