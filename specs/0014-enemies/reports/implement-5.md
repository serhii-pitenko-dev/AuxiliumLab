# Implement 5: T-12 and T-13

Trainings with enemies in which one side learns (`Hero` with or without enemies, `Enemies`), in Domain, Application, Infrastructure and Migrations of Simulation. Nothing is committed.

## Checks
- `dotnet build AiSandBox.slnx --no-incremental`: 0 warnings, 0 errors. `check-references.ps1`: ok. `dotnet ef migrations has-pending-model-changes`: none.
- Unit tests, one project after another: 0 failed: Decision 92, Host 450, Integrations.AI 58, Simulation 1,430, Statistics 20, UI 672 (2,722).
- **Not run**: the integration tests (they compile). The migration was applied to no database; I read its SQL script. The new queries of `TrainingReader`, `SeriesReader` and `SeriesUnitOfWork` were only translated to SQL without a database (a temporary test, removed).
- No speed was measured.

## T-12 (Contracts, Domain)
- `LearningMode` (saved numbers 1 to 4) and `LearningModes` (`Available`, `Learns`, `GetSides`, `IsJoint`). `BothInTurns` and `BothAtOnce` are refused with an error of `Learns`.
- `TrainingSettings`: `Learns`, opponent, enemies, rewards per side, threshold; null means "has no meaning here". `TrainingSettings.GetDefaults(learns, enemyCount)` is the one table of what is needed.
- `TrainingSettingsValidator`: limits per side, stage marks, 20,000 steps of a side that learns, 100,000 steps of all actors, distance smaller than the width of every stage with enemies. 0 enemies: their other settings are checked, but saved as the defaults.
- `ProposedStages.Create(width, height, settings)` stays the only calculation (stage without enemies first in mode `Hero`, too narrow stages left out, turns lowered to both limits, 30,000 episodes for `Enemies`). The old signature with the speed remains for the hero without enemies.
- `TrainingReward.Create(side, settings, maxTurns)`: one per side. What an actor gets is calculated from its last decision and the end of the episode, because nothing else gives a reward in between.
- `Training`: learnings and stage of the saved model per side, success by exits or catches, stages without enemies neither count nor reset for the early end, default names, last name of a deleted opponent.
- `SavedModel` has the key (training, side); `ModelChoice` and `EpisodeSetupValidator` check both sides; `SideBrains` lets enemies have a trained model.

## T-13 (Application, Infrastructure, Migrations)
- `TrainingGame`: the actors that do not learn get a session of the real `IDecisionService` with only them; `EpisodeRunner` is unchanged and the only loop. `TrainingGames.PlayAsync`: every game plays until it needs an action, at most one whole episode without a decision per message. `LearningActor` keeps the open decision.
- `TrainingRun`: one loop for both kinds. Without enemies as before (save before every learning, end only with a full rollout). With enemies: end with the message that reaches the number, save after a learning or 5 seconds, 8 games, 8,192 and 256 decisions, input version 2 in all stages. A side without a learning gets no model.
- The model of the opponent is read when the training is chosen, loaded before the trainer is opened, disposed last. Missing or unreadable: `EngineFailed`, and the trainer is not asked.
- Series, live runs, presets and trainings use models of both sides (`ModelsToUse`, locks by ascending id; `LoadedModels`). Deleting a training looks at presets, series (either side) and trainings; those with `Queued` or `Running` refuse it, ended ones keep the name.
- Migration `20261226102655_TrainingSides`: no default is left on a column. `hero_model_stage` of existing trainings is the last finished stage, `hero_learnings` stays null (was never counted). `Down` deletes trainings of the enemies and all models of enemies and fills numbers where a value had no meaning; hero trainings with enemies stay but look as if they had none.
- Statistics: `SameConditions` treats the model of the enemies as a part of their brain (needed because enemies can now have one).
- Host only compiles and behaves as before. `BrainRules.GetOffered` hides `TrainedModel` for enemies; T-14 removes it.

## What T-14 builds on
**Start**: `StartTrainingCommand(Settings, Seed, Stages, Name, RequestKey, UseRadiusOfModel)`. Begin with `TrainingSettings.GetDefaults(learns, count)` and overwrite what the request has. `UseRadiusOfModel`: no radius was asked for the opponent.

| Setting (= field of the error) | Needed when | Default |
|---|---|---|
| `Learns` | always | `Hero` |
| `BlockSharePercent`, `ActorSpeed` | always | 20, 3 |
| `VisionRadius` | always; 1 to 10 when the hero learns, else -1 to 100 | 5 |
| `ActorBrain`, `ModelId` | hero does not learn; id exactly with `TrainedModel` | `GoRight` |
| `Enemies.Count` / `.Distance` / `.Speed` / `.VisionRadius` | always; count at least 1 unless `Hero` | 0 / 5 / 2 / 5 |
| `Enemies.Brain`, `Enemies.ModelId` | enemies exist and do not learn | `Chaser` |
| `ExitReward`, `Penalty` | hero learns | 1, -1 |
| `CaughtPenalty` | hero learns with enemies | -1 |
| `EnemyRewards.CatchReward` / `.CatchBonus` / `.ExitPenalty` / `.Penalty` | enemies learn | 1 / 0.2 / -1 / -1 |
| `ThresholdPercent` | one side learns | 80, with enemies 30 |
| `Stages`, `Stages[i].Width`, `.Height`, `.Episodes`, `.MaxTurns`, `.WithEnemies` | | `GetDefaultEpisodes(learns)`, `GetDefaultTurns(w, h, settings, withEnemies)` |

- A training with enemies in mode `Hero` and no marked stage is an error of `Stages`. `ProposedStages.Create` itself throws `Enemies.Distance` for a map that is too narrow; it expects valid settings.
- **Answers**: `TrainingProgress.Sides` (side, learnings or null, usable model), `.OpponentModel`; per stage `CaughtRate`, `TurnLimitRate`, `StepsPerGame` null with enemies. The threshold of a single stage is `Settings.GetThreshold(stage)`.
- **Models**: `ModelSummary` has `Side` and `SeesEnemies`; the name of a model is id and side.
- **Episodes**: `EnemySettings.ModelId`, `UseRadiusOfEnemyModel` / `useRadiusOfEnemyModel`, `EnemyModel` in the answers of series and live runs, `EnemyModelName` of presets. Errors are of `Enemies.ModelId` and `Enemies.VisionRadius`.
- `ModelInUseException.TrainingNames` is not in the answer of the API yet (`ApiExceptionHandler`).
- `TrainingMapping` in Host uses `GetValueOrDefault` for the settings that can be null now: right for trainings without enemies, wrong for others until T-14.
- `TrainingSummary` has no `Learns`; add it if the list shall say whose success it shows.

## Tests
- New: `EnemyTrainingRulesTests` (settings, proposal, rewards of AC-13, early end, names), `EnemyTrainingRunTests` (scripted trainer and opponent), one for the model of the enemies in `EpisodeSetupTests`, one in `CompareSeriesTests`.
- `TestTrainer` now counts learnings as the real one and checks every message: a decision is completed once, only when its actor decides again or the episode ends, and only learning sides are asked.
- Adapted: the row `Enemies.Brain = TrainedModel` of `EpisodeSetupTests` is replaced by the new test, because that brain is allowed now with a model. `EnemyBrainsTests` leaves `TrainedModel` out, as it does for the hero.
- `tests/Shared/ScriptedCall.PlayAsync` reports one learning per side at the end of every stage; with 0 no model would be saved.
- Integration tests: numbers of migrations raised by one, new columns left out of the comparison of old rows. `EnemiesMigrationTests` compares trainings, stages and models without `xmin`, because this migration must write them; it also checks the new values.

## Deviations and interpretations
1. D-26 places the table of needed settings in the validator. It is `TrainingSettings.GetDefaults` in Contracts, which the validator uses, because Host needs it too and cannot see Domain.
2. `CaughtPenalty` with 0 enemies is refused as "has no meaning". The spec does not say it explicitly.
3. With 0 enemies a brain or model of the enemies is no error and is not looked up, also in series, live runs and presets.
4. `Down` does not touch series and presets with a model of the enemies; the version before does not know that brain for them.

## For the tester
- Run at least `EnemiesMigrationTests`, `OldSeriesTests`, `LargerMapsTests`, `MigrationRunnerTests`, `TrainingStorageTests`, `TrainedModelTests` and `TrainingOverGrpcTests`. `Down` has no test.

## Open questions
None that block T-14. Please confirm interpretation 2.
