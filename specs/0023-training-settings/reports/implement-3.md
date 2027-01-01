# Implement 3: T-7, T-8, T-9

Done: T-7, T-8, T-9 (part C, penalty for a hit into a wall). Nothing is committed.

## Tests

- `full-tests.ps1 affected 61cff9ba -Classes TrainingStorageTests,TrainingOverGrpcTests,DatabaseTemplateTests,MigrationRunnerTests,EnemiesMigrationTests,EnemyWaysMigrationTests,LargerMapsTests,OldSeriesTests,TrainingPhasesMigrationTests,TrainingPointsMigrationTests,TrainingSidesMigrationTests,CollisionsMigrationTests`: exit 0. Passed: Simulation 1654, Host 572, UI 1174, Decision 92, Statistics 23, Integrations.AI 72, integration 65; none failed or skipped. After it I only wrapped one line of a tooltip, and built again.
- `check-references.ps1`: exit 0, its table is unchanged. No new package. `contracts/` and `ml/` are unchanged. No existing hash or fixture file changed.
- **Not checked in a real browser**, only with bUnit. Worth a look: the two long labels of the step penalty, and the line of the price with its highest cost, also in a narrow window.
- **Not proven by a test: price 0 is equal to before this feature, bit by bit** (AC-15). The code adds nothing without a hit, and adds 0 with one. A comparison with the base commit belongs to the tester, as the plan says.

## What was done

**T-7, Simulation**
- `EpisodeStep.HitWall`, set in `Episode.Apply` only for `MoveResult.BlockedByWall`. `TrainingGame.OnStepAsync` marks the open decision of the actor of the step. `TrainingReward.Calculate` gets the hit and adds the price before the one conversion to `float`.
- `WallPenalty` in `TrainingSettings` and `EnemyRewardSettings`, limits in `TrainingLimits`, checks in `TrainingSettingsValidator`, columns in `Infrastructure/TrainingMapping.cs`.

**T-8, migration and Host**
- Migration `20270101133744_WallPenalty`: two nullable columns `numeric(5,4)`, then one `UPDATE`: 0 where the other penalty of the same side is there, otherwise null.
- DTOs, `TrainingMapping`, `StartTrainingDtoValidator`, `TrainingRules` (`MustBeAWallPenalty`), `OptionsController` (`wallPenalty`, `wallPenaltyDecimals`).
- `RecordingMapping.WithoutZerosAtTheEnd` had `0.##` and would have rounded the price in the answer. Now `0.####`; its other users have at most 2 decimals, so their answers stay.

**T-9, UI**
- Two fields with the highest cost next to them, for example *at worst -15 per episode (1,000 turns x speed 3)*. Nothing is shown for 0, for a wrong price or speed, or while the turns of any stage are wrong.
- Labels: *Minus: for each hit into a wall*, *Minus: enemy, for each hit into a wall*. Those of the step penalties are now *Minus: no exit, for all steps of the longest episode together* and *Minus: no catch, for all steps of the longest episode together*.
- Both examples of half an episode say *without hits into a wall*. The page of a training shows both prices, also 0. *Start similar* copies them.
- `TrainingTexts.GetReward` shows up to 4 decimals. `LimitTexts.cs` (`0.##`) did not need a change: it formats only the limits -1 and 0. `TrainingPage.razor` did not need one either.

## The optional group `EnemyRewards` in EF Core

- Verified by running the real migration runner and Host on old databases: trainings of the hero have no rewards of the enemies, trainings of the enemies and of both sides have them with the price 0 (`EnemyWaysMigrationTests`, `TrainingPointsMigrationTests`, `TrainingSidesMigrationTests`).
- Assumption: a null in the new column of a training whose enemies learned would hide the whole group or fail. I found no official text on it and did not try it; the migration never leaves such a row.

## New tests

- `WallPenaltyTests` (Simulation): AC-15 without the comparison with the old code; AC-16 and AC-17 on scripted games; a hit in the last step; limits and the side that does not learn; two whole joint trainings that differ only in the prices, with several games at once: inputs are equal, only the rewards of the hits differ, and the saved sums differ by hits x price (for the enemies divided by two).
- `TrainingFormTests`: `HighestCostOfHitsFollowsEverythingItDependsOn`, `HighestCostOfAnEnemyHasItsOwnPriceAndSpeed`. `StartTrainingPageTests.PriceOfAHitShowsItsHighestCostOrItsError`.
- `TrainingsApiTests`: seven refused bodies.
- `TrainingStorageTests.PricesOfAHitAreKept` (integration, existing class): prices of all three kinds of training after a restart.

## Existing tests that were adapted

| Test | Change | Reason |
|---|---|---|
| `EnemyTrainingRulesTests`, `TrainingRulesTests` | `hitWall: false` in the calls of `Calculate` | new parameter |
| `OptionsApiTests` | `wallPenalty`, `wallPenaltyDecimals` in the expected JSON | new values |
| `TrainingsApiTests` | price in the expected answers and in the requests with every setting | new setting |
| `TestData` (UI) | price in defaults, limits and training | required members |
| `SettingsOfPagesTests` | two settings more | new fields |
| `TrainingWithEnemiesPageTests`, `StartTrainingPageTests.CalculatedValuesFollowEveryField` | new labels of the step penalties; the prices are typed and sent | requirement 13 |
| `StartSimilarTrainingTests`, `TrainingPageTests` | prices of both sides | requirement 14 |
| `TrainingFormTests.EveryChangeOfASettingReplacesATypedName` | three changes at the end of the list | new fields |
| `DatabaseTemplateTests`, `MigrationRunnerTests`, `OldSeriesTests`, `EnemiesMigrationTests`, `EnemyWaysMigrationTests`, `LargerMapsTests`, `TrainingPhasesMigrationTests`, `TrainingPointsMigrationTests`, `TrainingSidesMigrationTests` | number of migrations + 1 | new migration |
| `EnemiesMigrationTests`, `LargerMapsTests`, `TrainingPhasesMigrationTests`, `TrainingPointsMigrationTests`, `TrainingSidesMigrationTests` | the two columns are left out of the comparison of old rows (`SavedRows.WallPenaltiesOfTrainings`) | new columns |
| `EnemyWaysMigrationTests`, `TrainingPointsMigrationTests` | also check the prices of old rows | proof of the migration |

## Deviations and decisions

- I added one integration test and checks in two migration tests, although integration tests belong to the tester: they are the proof for the migration and the columns. The gRPC half and the Python half of AC-18 are not done; they are the tester's.
- `RecordingMapping.cs` is not named in the plan for this; see T-8.
- `RewardField` got a parameter `Width`; the price has 5rem instead of 4rem.

## Open questions

- None.
