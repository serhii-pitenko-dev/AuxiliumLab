# Plan: 0023-training-settings

Spec: `spec.md` (approved 2026-12-31). Branch: `feature/0023-training-settings` from `main` (61cff9b), merged dependencies: none (0021 is in `main`).

Order: A and B, C, D, *Documents*. One implementer session per task group: T-1 to T-3, T-4 to T-6, T-7 to T-9, T-10 to T-12, T-13 to T-15, T-16. A commit after each group.

## Decisions

### Parts A and B
- **Number of a stage**: `TrainingStageSettings.EnemyCount` (`int?`, null: calculated). `TrainingSettings.GetEnemyCount(stage)` is the only place that chooses between typed and calculated; maps, steps per turn, default turns, checks and answers use it. Overloads that take a size get the typed number as a parameter, so none can forget it.
- **API**: request `stages[i].enemyCount` (`int?`); answer: `enemyCount` as today (the number that counts) and new `isEnemyCountTyped`.
- **Room**: `EnemyAmount.GetLimit(width, height, distance, blockSharePercent)` in SharedKernel, the formula of requirement 7 in integers. `GetLargestValue` gets this limit as a parameter instead of the constant 50. It stands in `EnemyAmount`, which the UI may use already, so no new type crosses the border to the UI.
- **Where the room is checked**: only in Simulation, where new work is made: `EnemyRules.Calculate` (live run, series, preset) and `TrainingSettingsValidator.CheckStages`. Never in `EpisodeSetupValidator.Validate`, which runs for every episode. The checks of the number in the DTO validators of Host (`EnemyAmountRules.GetErrorOfNumber`, `CheckNumber`) go away: they run before the lookup of the request key and would give a second error. The limits of single values (1 to 50 of a typed number) and the distance stay in Host.
- `StartTrainingHandler` checks settings and stages after its first lookup of the key and before it asks the trainer, so a wrong number is 400 also when the trainer is off.
- **Order in `CheckStages`**: limits and marks of all stages, distance, number, turns.
- **Two smallest sizes**: `TrainingLimits.MinWidth/MinHeight` become those of `EpisodeLimits`; `ProposedStages.MinWidth/MinHeight` are 10. `TrainingOptionsDto` gets `proposalWidth`, `proposalHeight`; `width`, `height` are those of a stage.
- **Proposal**: the query gets `blockSharePercent` (omitted: 20). `ProposedStages.Create` leaves out stages without room and refuses when the largest has none.
- **Fewer than set**: `TrainingGame.OnStartedAsync` counts the enemies of the first state; `StageOutcomes` adds the ended games with fewer than `GetEnemyCount(stage)`. Saved with the progress, in the same save as the number of episodes. Null only for stages without enemies and those played before this feature.
- **Form**: `TrainingStageFields.TypedEnemyCount` (null: follows). `AreStagesChanged` compares it too. An answer to an automatic proposal is used only when a version number, raised by every change of rows or settings, is still the same.
- **Name**: `m` in `Training.CreateDefaultName` and `TrainingForm.NameOfHost`; new rows in the shared table of cases.

### Part C
- **The hit** is known in `Episode.Apply` (`MoveResult.BlockedByWall`) and goes out as `EpisodeStep.HitWall`. It is not saved and not in the API. `TrainingGame.OnStepAsync` marks the open decision of its `LearningActor`; that runs before the actor is observed again and before the result of the episode comes back.
- `TrainingReward.Calculate` gets the hit and adds the price before the one conversion to `float`. Without a hit nothing is added, so a price of 0 cannot change a bit.
- **Names**: `TrainingSettings.WallPenalty`, `EnemyRewardSettings.WallPenalty`; API `wallPenalty`, `enemyRewards.wallPenalty`. `TrainingLimits`: `MinWallPenalty` -1, `MaxWallPenaltyDecimals` 4. Every place that formats it (`0.##`) gets a text of its own with 4 decimals.
- `trainer.proto` and `ml/trainer` do not change; only `ml/tests` gets a test (AC-18).

### Part D
- **Way of the numbers**: `EpisodeSetup.WithProbabilities` -> `DecisionSetup` -> `TrainedModelDecisionMaker` -> `ActorDecision.Probabilities` -> `EpisodeStep.Probabilities`. Type `MoveProbabilities` in `Contracts/`: a value of nine bytes, no array, nullable. Off: nothing is calculated. Rounding in `ActionDraw`, after the draw, from the exact numbers.
- **Who asks for it**: a live run always; a series when its recording settings say so and the episode can still be recorded; a training never.
- **Setting**: `RecordingSettings.WithProbabilities`, API `recording.withProbabilities`, omitted: false. `SaveLiveRun` sets it.
- **Recording format 4**: optional member `probabilities` in the step. Missing and `null` have to be told apart, and versions 1 to 3 ignore the member whatever it has; how the serializer does it is the choice of the implementer, checked by AC-28.
- **Actors**: `ViewedMapDto.actors`: id, side, number (enemies from 1), `hasModel`; in every map answer, so also for step 0. Simulation fills it (`ViewedState.Actors`) from the brains of the live run or the series.
- **Steps of one actor**: `StepRange.Actor` (`ActorId?`) replaces `OnlyHero`; API `actor=hero` or `actor=<id>`. `ViewedEpisode` keeps the numbers of the steps per actor; together they are as many as the steps. An id that is no actor of the episode: 400 at `actor`.
- **Next move**: `from=<shown + 1>&take=1&actor=<id>`, one read.
- **API of the numbers**: `probabilities` (`int[]?`) in `ViewedStepDto` and `RecordedStepDto`.
- **UI**: `ChosenActor` in `PlayerView` replaces `IsJournalOfHero`; the player resets it to the hero for a new run or recording. `HeroSteps` becomes `ActorSteps`, one object per chosen actor; the old one is closed and its answers are dropped. `NextMove` is a plain class with the states of requirement 18; it asks again when the progress of the episode changes and not only when a step is shown. Panel `ActorPanel.razor`, highlight in a map layer of its own above the vision, click in `MapPointer`.

## New packages, project references, migrations
- Packages and project references: none.
- Migration `StageEnemies` (Simulation): `training_stages.typed_enemy_count integer`, `training_stages.games_with_fewer_enemies bigint`, both nullable, no value for old rows.
- Migration `WallPenalty` (Simulation): `trainings.wall_penalty`, `trainings.enemy_wall_penalty`, `numeric(5,4)`, nullable. Old rows: 0 where the side has learned (its other rewards are there), otherwise null.
- Migration `MoveProbabilities` (Simulation): `series.recording_with_probabilities boolean`, nullable. Old rows: false where `recording_maximum` is there, otherwise null.

## Feasibility checks
| Check (from the spec) | How | Result |
|---|---|---|
| 1. Trainer and rollout work with episodes of one or two steps | scratch clone with the limits 2x1, whole trainings with the real trainer: 1 turn x speed 1; 40 turns x speed 3; a stage 2x1 before one with enemies on 2x2 | confirmed by running on 2027-01-01: all three completed, the sides learned 1 to 3 times, the models play in a live run. A learning still needs its 16,384 steps: with episodes of one step a stage of 1,000 episodes played 16,384. This is the existing rule of whole rollouts |
| 2. The real number of enemies is known where a training counts | read: `TrainingGame` is the listener of its episode and gets the first state | confirmed by reading |
| 3. About 40 bytes of JSON per step | calculated in the spec; AC-31 reports the real number | not needed for the design |

## Integrations
| Integration | Protocol | Contract (.proto file / endpoint) |
|---|---|---|
| Trainer (exists) | gRPC | `contracts/trainer.proto`, unchanged |

## Implementation tasks (implementer)
| Id | Context / layer | Task | Files | Read first | Serves | Depends on |
|---|---|---|---|---|---|---|
| T-1 | SharedKernel, Simulation | `EnemyAmount.GetLimit`; the check of the room in `EnemyRules` and `CheckStages`, order of the checks; `StartTrainingHandler` | `EnemyAmount.cs`, `EnemyRules.cs`, `TrainingSettingsValidator.cs`, `StartTrainingHandler.cs`, callers of `GetLargestValue` | `MapGenerator.cs`, `EpisodeSetupValidator.cs`, `Series.cs`, `PresetList.cs`, `LiveRunKeeper.cs` | AC-9 to 13 | - |
| T-2 | Simulation | Typed number, smallest sizes, proposal with block share, name, count of games, migration `StageEnemies` | `TrainingStageSettings.cs`, `TrainingSettings.cs`, `TrainingLimits.cs`, `ProposedStages.cs`, `Training.cs`, `TrainingStage.cs`, `StageOutcomes.cs`, `StageCounts.cs`, `TrainingGames.cs`, `TrainingGame.cs`, `TrainingStageProgress.cs`, `TrainingStageMapping.cs`, `TrainingReader.cs`, `AiSandBox.Migrations` | `RolloutSize.cs`, `SavedTraining.cs`, rule `migrations.md` | AC-3 to 8, 14 | T-1 |
| T-3 | Host | API of A and B; checks of the number leave the DTO validators | `StartTrainingStageDto.cs`, `TrainingStageDto.cs`, `ProposedStagesQueryDto.cs`, `TrainingOptionsDto.cs`, `OptionsController.cs`, `TrainingMapping.cs`, the validators in `Validation/` | `InvalidRequest.cs`, `ApiExceptionHandler.cs` | AC-3 to 5, 8, 11 to 13 | T-2 |
| T-4 | UI | Typed number in the form: field, mark, reset, rows, proposals, name, errors | `TrainingForm.cs`, `TrainingStageFields.cs`, `StartTrainingPage.razor`, `app.css` | requirements 1 to 4 | AC-1, 2, 4, 6 | T-3 |
| T-5 | UI | *At most N* and errors in New training, Run, Start series, presets; smaller stages, size of the proposal | `EnemyAmounts.cs`, `EpisodeForm.cs`, `EnemyValueField.razor`, `TrainingForm.cs`, `EpisodeSettingsFields.razor` | requirements 5 to 8 | AC-8, 9, 11, 12 | T-4 |
| T-6 | UI | Page of a training: typed mark, *Fewer enemies*; *Start similar*, *Run*, *Start series* from a stage | `StageProgress.razor`, `TrainingTexts.cs`, `TrainingForm.FillWith`, `EpisodeValues.cs`, `FilledFormPage.cs` | requirements 4, 9 | AC-6, 14 | T-5 |
| T-7 | Simulation | Hit in `EpisodeStep`, `LearningActor`, `TrainingReward`; settings, limits | `Episode.cs`, `EpisodeStep.cs`, `TrainingGame.cs`, `TrainingGames.cs`, `LearningActor.cs`, `TrainingReward.cs`, `TrainingSettings.cs`, `EnemyRewardSettings.cs`, `TrainingLimits.cs`, `TrainingSettingsValidator.cs` | `World.cs`, `MoveResult.cs` | AC-15 to 18 | T-6 |
| T-8 | Simulation, Host | Migration `WallPenalty`, mapping, DTOs, validators, options | `TrainingMapping.cs` (both), `StartTrainingDto.cs`, `EnemyRewardsDto.cs`, `TrainingDto.cs`, `TrainingDefaultsDto.cs`, `TrainingOptionsDto.cs`, `StartTrainingDtoValidator.cs`, `AiSandBox.Migrations` | `DecimalRules` | AC-19 | T-7 |
| T-9 | UI | Two fields, highest cost, texts, page, copy | `TrainingForm.cs`, `StartTrainingPage.razor`, `RewardField.razor`, `SettingTexts.cs`, `TrainingTexts.cs`, `TrainingPage.razor`, `LimitTexts.cs` | requirements 13, 14 | AC-19, 20 | T-8 |
| T-10 | Simulation, Decision | `MoveProbabilities` from the draw to the step; setting of the series; migration `MoveProbabilities` | `Contracts/` (`MoveProbabilities`, `ActorDecision`, `DecisionSetup`, `EpisodeSetup`, `EpisodeStep`, `RecordingSettings`), `ActionDraw.cs`, `TrainedModelDecisionMaker.cs`, `EpisodeRunner.cs`, `Episode.cs`, `SeriesRun.cs`, `LiveRunKeeper.cs`, `SaveLiveRunHandler.cs`, `SeriesMapping.cs`, `AiSandBox.Migrations` | `EpisodeDecisions.cs`, `EpisodeRecorder.cs`, `RecordingPlaces.cs` | AC-21 to 23, 27, 29 | T-9 |
| T-11 | Simulation | Recording format 4; steps per actor; list of the actors | `RecordingFormat.cs`, `ViewedEpisode.cs`, `ViewedStep.cs`, `ViewedState.cs`, `StepRange.cs`, `Recording.cs`, `RecordingKeeper.cs`, the handlers of steps and states | `ActorViews.cs`, `GetRecording` | AC-24, 26, 28 | T-10 |
| T-12 | Host | API of D | `StepRangeDto.cs`, `ViewedStepDto.cs`, `ViewedMapDto.cs`, `RecordedStepDto.cs`, `RecordingSettingsDto.cs`, new `ViewedActorDto.cs`, `StepMapping.cs`, `RecordingMapping.cs`, `StepRangeDtoValidator.cs`, `SeriesMapping.cs`, `LiveRunMapping.cs` | `InvalidRequest.cs` | AC-26, 27 | T-11 |
| T-13 | UI | Chosen actor: dropdown, click, highlight, journal of any actor | `PlayerView.cs`, `ActorSteps.cs` (from `HeroSteps.cs`), `Journal.cs`, `JournalList.razor`, `IEpisodeSource.cs` and both sources, `IApiClient.cs`, `ApiClient.cs`, `MapPointer.razor`, `MapView.razor`, `PlayerMap.razor`, new layer and dropdown, `EpisodeMap.cs`, `app.css` | `EpisodePlayer.cs`, `PlayerPart.cs`, `JournalTexts.cs` | AC-24, 30, 33 | T-12 |
| T-14 | UI | Probabilities in the lines; `NextMove` and `ActorPanel.razor` | `JournalTexts.cs`, `JournalList.razor`, new files, `EpisodePlayerView.razor`, `app.css` | requirements 17 to 19, 21 | AC-23, 25, 26, 33 | T-13 |
| T-15 | UI | Checkbox *Record move probabilities*; shown and copied with the recording settings | `RecordingFields.cs`, `BatchSettings.razor`, `SeriesTexts.cs`, `SeriesCardLines.cs`, `SettingTexts.cs` | requirement 20 | AC-27 | T-14 |
| T-16 | docs | `glossary.md`, `overview.md`, comments and tooltips that name old limits | - | requirement 23 | - | T-15 |

Before every hand-over the implementer runs `full-tests.ps1 affected -Classes ...` with the classes below that the task touches.

## Test tasks (tester)
What the code did before (proposals, episodes, messages to the trainer, schema) is recorded from a scratch clone of the base commit, never from the branch.

| Id | Kind (unit/integration/e2e) | Covers | Notes |
|---|---|---|---|
| TT-1 | unit (UI) | AC-1, 2, 6, 8, 9, 11, 12, 20 | form, rows, held back answers, `m` in the shared table of cases |
| TT-2 | unit | AC-4, 5, 8 (limits, proposals), 9 to 12 | AC-10 compares with the cells of `MapGenerator` itself |
| TT-3 | integration | AC-3, 7, 11, 13, 14 | new `SmallMapsTests`, `StageEnemiesMigrationTests` with `schema-0021.sql`; `PresetStorageTests`, `SeriesRequestKeyTests`, `TrainingStorageTests` |
| TT-4 | unit | AC-14 to 17, 19 | scripted episodes; messages with price 0 equal to the stored hashes |
| TT-5 | integration | AC-16, 18 (Host), 19 | `TrainingOverGrpcTests`, `TrainingBySpecTests` (heavy), migration of the prices |
| TT-6 | unit (Python, in the image) | AC-18 (Python) | `ml/tests`, the image is built first |
| TT-7 | unit | AC-21 to 24, 26, 28, 29 | model with known outputs; hand-written files of version 4 |
| TT-8 | integration | AC-21, 26, 27 | `SeriesRecordingsTests`, `RecordingViewingTests`, `ModelsOfBothSidesTests`, `LiveRunTests`, migration of the recording settings |
| TT-9 | unit (UI) | AC-23 to 26, 33 | both sources, held back answers, the gap of more than 100 steps is checked by the test |
| TT-10 | integration, real trainer | AC-8 (training on 2x1) | see OC-1: the automatic test uses the scripted trainer, the run with the real one is the one-off check |

## One-off checks
| Id | Covers | Run by (tester / Architect for UI or subagents) | Command or steps | Expected |
|---|---|---|---|---|
| OC-1 | AC-8 | tester | Host of the branch on a scratch database with the trainer of the branch: a training on 2x1 | completed, at least one learning, first states 2x1, the model plays in Run |
| OC-2 | AC-30 | Architect | the same Host, browser; dark and light; 150x100 | as in the AC |
| OC-3 | AC-31 | tester | two series of 100 recorded episodes on 50x50, 15 enemies, models on both sides, same seed and threads, with and without the checkbox | same moves; steps, lists, bytes in the database and peak memory of Host in the report. No limit, so the computer does not have to be quiet |

No measurement of speed or memory with a limit in this feature.

## Manual checks (user)
After the full run. The local database gets the three migrations first, with a backup and only after the user's yes.

| Covers | Steps | Expected |
|---|---|---|
| AC-32 | New training: read the labels of the two kinds of penalty; Run with enemies: choose an enemy, read journal and panel | clear |

## Review focus (reviewer)
- The room is checked only for new work and after the lookup of the key; no old series, training or preset can be stopped by it.
- One place decides the number of a stage.
- Order of the random numbers, inputs of the model and messages to the trainer are unchanged; the draw uses the exact numbers (invariants, ADR 0006).
- A hit belongs to the decision that made it: last step, catch by another actor, several games with the same ids.
- Null (no data, not counted) never becomes 0.
- Old versions of recordings; `null` against missing.
- Late answers in the player; number of reads and of kept steps.
- Migrations: no rewards for a side that has not learned.

## Risks
- Tests of Host without a database that expect an error for too many enemies get another answer now, because the check moved behind the lookup of the key. They move to Simulation or to the integration tests; the tester lists them.
- The form for New training is the most complex class of the UI; the version number for proposals touches all its settings.
- The feature is large. `state.md` is updated after every task group, so another session can go on.
