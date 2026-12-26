# Plan: 0014-enemies

Spec: `spec.md` (approved 2026-12-25). Branch: `feature/0014-enemies` from `batch/2026-12-25-1710`, merged dependencies: none (batch: 0010 and 0015 are in the batch branch).

The work has the four parts of requirement 29, one after another: (a) T-1 to T-8, (b) T-9 to T-15, (c) T-16, (d) T-17. After each part the solution is green, its migration exists, and Host and UI offer and accept only what works. Each part gets its pass of the tester before the next one starts; the four passes together are test round 1.

## Decisions

### World and episode
- D-1. `World` holds all actors: the hero first, then the enemies in the order of their ids. Who may enter a cell is one function of `World` (requirement 5), used by hero and enemies. Blocks and exit stay in the arrays that never change; the cells of actors are kept apart.
- D-2. An observation is a snapshot of positions (requirement 8): it takes the positions of the actors when it is made (at most 51 values, no copy of the grid) and calculates the visible cells from it only when they are read. `VisibleObject` gets the id of the object, only for actors (null for blocks and the exit).
- D-3. `Episode` has per actor: rules (id, side, speed, radius), steps left, previous result. Turn order, counting (requirement 7) and the end are only here. `EpisodeResult` gets `AllSteps` and `CaughtBy` (id of the enemy, null otherwise). `EpisodeOutcome.Caught` = 3, `GridObjectKind.Enemy` = 4. New in Contracts: `ActorSide` (Hero 1, Enemy 2).
- D-4. Settings: number and distance belong to `MapSettings` (`EnemyCount`, `EnemyDistance`), the rest is a record `EnemySettings` (`Speed`, `VisionRadius`, `Brain`, from part (b) `ModelId`), a member `Enemies` of the settings of live run, series and preset. `EpisodeSetup` has `Enemies` of the engine (speed, radius, brain, from (b) model). The rule "0 enemies: saved as the defaults" and the sum of steps (requirement 2) are each one function in Domain, used by all three and by trainings. With a ready map its own number counts.
- D-5. `MapGenerator` draws the enemies after the blocks with the same generator (requirement 3). The way of an enemy to the hero is found with one flood from the hero (blocks and exit closed), not with one search per candidate.
- D-6. `DecisionSetup` holds the seed and one `ActorSetup` (id, side, speed, radius, brain, model) per actor. The allowed brains of a side are one table in Simulation Contracts, used by the validators, the options of the API and the engine.

### Brains
- D-7. `ChaserActor` and `GoRightActor` stay two classes with their own rules. Shared: `CellMemory` (gets what the Chaser needs: unknown as free, extra closed cells) and `Distances`. The order of the moves (spec 0012, requirement 4) exists once.
- D-8. GoRight without a visible enemy must take exactly the old path of the code: the 26 cases and the stored reference episodes are the check. The closed zone is a set made anew from every observation, never written into the memory.
- D-9. The random numbers of an actor come from its own sequence as before (id of the actor). Rule 3 of the Chaser draws like the brain Random, with the same function.

### Data, viewing, API
- D-10. Migrations: `Enemies` in (a), `TrainingSides` in (b), `TrainingPhases` in (c), `JointTraining` in (d) only when a column is missing. Existing rows are filled in SQL (0 enemies and the defaults, `all_steps` = `steps`), no default value stays on a column (as `TrainingStageSize`). A new migration changes the numbers in `OldSeriesTests` and `MigrationRunnerTests`.
- D-11. Recording format 3, ready map format 2 (requirement 22). The kinds of earlier versions are a table of their own without `enemy`, like `ActionsOfVersion1`. A file of each version stays in the tests.
- D-12. `ViewedEpisode`: a step has the cells of the hero after it, the union of the cells of the enemies, whether an enemy sees the whole map and whether the hero is seen. For a page the positions at its start come from one replay; within the page only the view of the actor that has moved is calculated again (AC-22). `ExploredCells` follows only the hero: a step of an enemy adds an empty list. All steps keep their numbers over all actors; a separate list of the numbers of the hero's steps serves the filter.
- D-13. `GET .../steps` gets the parameter `actor=hero`: the first `take` steps of the hero from the number `from` on, with `total` of all steps. The UI needs to go back too: `before` instead of `from` gives the last `take` ones before a number.
- D-14. API: `enemies` is a nested object in the requests of live run, series, preset and training and in their answers: `count`, `distance`, `speed`, `visionRadius`, `brain`, `modelId`, `modelName`. With a ready map `count` and `distance` are 400 with their field (`enemies.count`), also with 0. Options: a part `enemies` with limits and defaults, `brains` per side.
- D-15. Results: `caught` in the answers is an outcome; the number of the enemy (not its id) is calculated in one place of Simulation from the initial state and sent with the result and the live run.
- D-16. *Same conditions* (requirement 24): all settings equal except the brains, and then: all hero brains equal, or all enemy brains equal, over all series together.

### Models and training, from (b)
- D-17. `SavedModel` has the key (training, side) and keeps the version of its input. Only the side of a field says which model of a training is meant: `ModelId` of the hero is the hero model, `Enemies.ModelId` the enemy model. Existing models: side hero, version 1.
- D-18. The trainer always sends a model for every learning side; Host checks that each side is there exactly once and can be loaded, and saves in the transaction of the stage only those of sides that have learned at least once. So a side that has never learned has no row and cannot be chosen, and a pair is never mixed from two stages.
- D-19. `ModelInput` makes both versions: the first five groups and the last six numbers with the same code, version 2 adds the two groups between them. The turn of the observing actor is counted by its own memory (a turn begins with the full number of steps), nothing new in the observation. `IModelInputs` asks for version, side, radius and speed.
- D-20. **One contract and one way of collecting for all trainings**, with and without enemies: the trainer has its own code that fills the rollout (requirement 18), `HostGames` and `collect_rollouts` go. Without enemies the number of decisions per rollout is games x steps per game of spec 0013 and Host ends a stage only with a full rollout, so rollouts, games and the end of a stage are as before.
- D-21. The learner of a side keeps one PPO object over all stages (the size of a stage no longer matters to it). For a learning it gets a `RolloutBuffer` of the library with exactly the completed decisions, one after another per game and actor in the order of the steps; then `train()` of the library. Bootstrap at the cut: the stored value of a pending decision, or, for an actor that decides in this same message, the value of its new input from the weights before the learning.
- D-22. **How a game goes on in a message**: until it needs an action of the trainer, or until a whole episode has begun and ended without one. So a message can end two episodes of a game and can have no decision at all, it always ends, and a side that never acts does not stop the stage (AC-16).
- D-23. `TrainingGame` answers `DecideAsync` for actors of Host at once from a session of the real `IDecisionService` that has only these actors, and waits for the trainer only for the others. `EpisodeRunner` stays the only loop and is not changed for this.
- D-24. Rewards only in Domain (`TrainingReward`, one per side). Host adds up per actor what happens between two of its decisions and sends it with the completed decision.
- D-25. Progress with enemies is saved when the trainer reports a new learning or 5 seconds after the last save, whichever is first, and at the end of a stage. Without enemies as before. The numbers of learnings come from the trainer and are not calculated a second time in Host.
- D-26. `TrainingSettings` has `Learns` (`Hero`, `Enemies`, `BothInTurns`, `BothAtOnce`), the opponent (brain, model id, radius), rewards per side and the threshold as optional members; null means "has no meaning here". Which are needed is one table in `TrainingSettingsValidator`; Host uses the same rule for its field errors.
- D-27. `ProposedStages` stays the only calculation of proposals and default turns, now with who learns, number, speed and distance of the enemies (requirement 19). The endpoint, a start without a list and the form use it.
- D-28. The model of an opponent is loaded when the training starts to run, used by all games and disposed at the end. Missing or unreadable: `Failed` with the reason *engine failed*, the log has the cause. Cancel of a model in use looks also at `Queued` and `Running` trainings; `ModelInUse` gets their names. The locks keep their order: presets, then trainings, these by id.
- D-29. The database of the user is not migrated and its trainer image not rebuilt in this run. One-off checks use a PostgreSQL container of their own and an image with a tag of its own.

## New packages, project references, migrations
- Migrations of Simulation as in D-10. No packages, no references.

## Feasibility checks
| Check (from the spec) | How | Result |
|---|---|---|
| F1: the engine driven from outside for several games when the deciding actor changes from step to step, no second loop | Throwaway copy of the repository (outside it): `World` and `Episode` with enemies, the unchanged loop of `EpisodeRunner`, 8 games as in D-22 and D-23, 2 enemies, 1,200 episodes per run | confirmed: every message had the actors that wait, 91,960 and 119,376 decisions asked and answered |
| F2: short exchange between Host and the trainer with both sides, unequal inputs, last reward out of turn, one learning per side | The same program against an image with the contract below and collecting as in D-21; inputs of 611 and 251 numbers, 2,048 decisions per rollout; the unchanged PPO of the library | confirmed: both at once 21 and 25 learnings, in turns 15 and 14 with changes after 2, enemies alone 2 with rests above 256, hero without enemies always exactly 2,048; two models of each joint stage; the call ends with `OK` |

## Integrations
| Integration | Protocol | Contract (.proto file / endpoint) |
|---|---|---|
| Trainer (exists, ADR 0006) | gRPC, one bidirectional stream per training as before | `contracts/trainer.proto`, changed as below, no compatibility with the old one |

| Message | Fields |
|---|---|
| enum `Side` | `SIDE_UNSPECIFIED` 0, `HERO` 1, `ENEMY` 2 |
| `StartTraining` | `sint64 seed`, `int32 input_version`, `repeated LearningSide sides` (`Side side`, `int32 input_size`), `int32 learnings_per_phase` (0: all sides learn at the same time; otherwise the sides take turns in the order of the list) |
| `StartStage` | `int32 games`, `int32 rollout_decisions`, `int32 min_last_decisions`, `repeated Decider deciders` |
| `Step` | `repeated Completed completed` (`int32 game`, `int32 actor`, `float reward`, `bool ended`), `repeated Decider deciders` (`int32 game`, `int32 actor`, `Side side`, `repeated float input`), `bool finish_stage` (deciders are then used only for the value at the cut) |
| `Actions` | `repeated int32 actions`: one per decider, in their order; `repeated Learnings learnings` (`Side side`, `int32 count`, since the start of the training) |
| `StageModels` (instead of `StageModel`) | `repeated SideModel models` (`Side side`, `bytes onnx`), `repeated Learnings learnings` |
| `Started`, `Failure`, `Alive`, `GetStatus` | unchanged |

`learnings_per_phase` is refused by the trainer unless it is 0 or there are two sides. The answer to every `StartStage` and `Step` is one `Actions`, also an empty one, or one `StageModels`.

## Implementation tasks (implementer)
| Id | Context / layer | Task | Read first | Serves | Depends on |
|---|---|---|---|---|---|
| T-1 | (a) Simulation Contracts, Domain | D-1 to D-6: kinds, sides, settings, limits, validator, placing, moves, turn order, end, result, observation | `World`, `Episode`, `MapGenerator`, `EpisodeSetupValidator`, `VisibleCells`, `PathSearch` | AC-1 to AC-7 | - |
| T-2 | (a) Decision, `EpisodeRunner` | D-6 to D-9: session per actor, Chaser, GoRight with enemies, version 1 input that ignores enemies; log messages | `DecisionService`, `EpisodeDecisions`, `GoRightActor`, `CellMemory`, spec 0012 with `brain-cases.md` | AC-8 to AC-10, AC-12 | T-1 |
| T-3 | (a) Simulation Application, Infrastructure, Migrations | D-10 to D-12, D-15: series, presets, live run, results, filter, formats, viewing, migration `Enemies` | `SeriesRun`, `LiveRunKeeper`, `RecordingFormat`, `ViewedEpisode`, `ExploredCells`, the mappings, migration `TrainingStageSize` | AC-6, AC-18, AC-19, AC-22 | T-1 |
| T-4 | (a) Statistics | D-16, *caught* as a loss | `SameConditions`, `FiguresCalculator` | AC-18 | T-3 |
| T-5 | (a) Api.Dtos, Host | D-13, D-14: DTOs, validators, mappings, options | `EpisodeSettingsValidator`, `EpisodeSettingsMapping`, `MapDtoValidator`, `RecordingMapping`, `OptionsController` | AC-3, AC-6, AC-18 | T-3, T-4 |
| T-6 | (a) UI, forms | Requirement 27 for Run and Start series, presets, saved live run, statistics and recording texts | `Features/EpisodeForms/*`, `Series/Start/*`, `Sandbox/Run/*` | AC-21 | T-5 |
| T-7 | (a) UI, map and player | Requirements 25, 26 | `Features/Sandbox/Player/*` | AC-20 | T-5 |
| T-8 | (a) rules | `.claude/rules/simulation.md`, `decision.md`, `statistics.md`, `host-api.md`: only the sentences that are wrong now (hero alone, one speed, one radius) | - | requirement 28 | T-7 |
| T-9 | (b) contract, ml | The contract, own collecting, one learner per side, export per side (D-20, D-21); tests of `ml/` on the new contract; `toy_game.py`, `make_model_examples.py` | all of `ml/`, D-21 | AC-15 | T-8 |
| T-10 | (b) Decision | D-19: input version 2, models of enemies, loader for both versions | `ModelInput`, `TrainedModelLoader`, `TrainedModelDecisionMaker` | AC-11, AC-12 | T-8 |
| T-11 | (b) Simulation Contracts, Integrations.AI | New shape of `ITrainerSession`, client | `GrpcTrainerSession`, `ITrainerSession` | AC-14 | T-9 |
| T-12 | (b) Simulation Domain, Application | D-17, D-18, D-22 to D-28 for `Hero` with enemies and `Enemies`: settings, proposal, rewards, stage marks, threshold, end of a stage, run, opponent, cancel | `Training*`, `TrainingGames`, `TrainingGame`, `TrainingRun`, `CancelTrainingHandler`, `ModelChoice` | AC-13, AC-14, AC-16, AC-26, AC-17 | T-10, T-11 |
| T-13 | (b) Infrastructure, Migrations | Migration `TrainingSides`, readers, choice of a model per side, checks of use | mappings and readers of trainings and models | AC-17, AC-19 | T-12 |
| T-14 | (b) Api.Dtos, Host | Settings and answers of trainings, models with side and *sees enemies*, options, proposal | `StartTrainingDtoValidator`, `TrainingMapping`, `ModelsController` | AC-3, AC-12, AC-26 | T-13 |
| T-15 | (b) UI | New training (who learns, enemies, opponent, rewards, marks of the stages), page of a training, lists of models per side with the mark | `Features/Training/*`, `EpisodeForms/ModelList.cs` | AC-21, AC-26 | T-14 |
| T-16 | (c) all layers | `BothInTurns`: phases in the trainer, setting, two models saved together, stages *finished*, page, form | T-9 to T-15 | AC-14 to AC-17, AC-21 | T-15 |
| T-17 | (d) all layers | `BothAtOnce` | T-16 | AC-14 to AC-17, AC-21 | T-16 |

Existing tests are adapted by the implementer with the task that breaks them, never weakened: a test of the old contract is replaced by one that checks the same promise on the new one. `overview.md`, `glossary.md`, ADR 0006 and the rules for ML and integrations are written by the Architect after (d).

## Test tasks (tester)
| Id | Pass | Kind (unit/integration/e2e) | Covers | Notes |
|---|---|---|---|---|
| TT-1 | (a) | unit | AC-1, AC-2 | Reference of the maps 1 to 1,000 from the code of the base commit, made in the scratch folder as in 0015 (TT-2); independent flood for the way of an enemy |
| TT-2 | (a) | unit | AC-3, AC-4, AC-5, AC-6 | Scripted decision service; literal expected steps |
| TT-3 | (a) | unit | AC-7 to AC-10 | Expected steps of Chaser and GoRight calculated by hand and drawn as maps in the test |
| TT-4 | (a) | unit + integration | AC-18, AC-19 | Database at the migration before, filled by SQL; stored files of the formats 1 and 2 |
| TT-5 | (a) | unit (bUnit) | AC-20, AC-21 (episodes) | Against an independent union of the views |
| TT-6 | (b) | unit | AC-11, AC-12, AC-13 | Expected inputs written by hand; unequal rewards |
| TT-7 | (b) | unit + integration | AC-14, AC-16, AC-17 (one side), AC-26, AC-19 (trainings) | Scripted trainer that notes every decision it was asked for |
| TT-8 | (b) | trainer (unittest, in the image) | AC-15 | Advantages by an own calculation in the test, not by the code under test |
| TT-9 | (c), (d) | unit, integration, trainer | AC-14 to AC-17 for the joint modes, AC-21 | Weights compared bit by bit |

**What is checked of a training** (user decision, 2026-12-26, for all models and algorithms): that the program does exactly what the settings say, never how well a model learns; the user explores that in the product. No long training for the sake of its result.

| Check | Where |
|---|---|
| What a model sees: small map, numbers calculated before (blocks, exit, enemies, radius) | TT-6 (AC-11) |
| An action is executed by the actor for which it was chosen, also with several enemies and games in one message | TT-7 (AC-14) |
| Rewards: scripted episode, the sum is exactly that of the settings, each side its own | TT-6 (AC-13) |
| End of an episode: win, loss and turn limit each with its own reward and its own count, the last reward is not lost | TT-6, TT-7 (AC-13, AC-14) |
| Who learns: the weights of a learning side change, those of the other do not | TT-8, TT-9 (AC-15) |
| Settings: every value of the form arrives unchanged in the request, in the saved training and, where the trainer needs it, in its message | TT-7 with bUnit (AC-14, AC-21) |
| Finished model: for equal inputs Python and .NET choose the same action, also for version 2 and for an enemy | TT-6 with stored examples (AC-12) |
| Control task with a known answer | OC-2 |

## One-off checks
| Id | Covers | Run by (tester / Architect for UI or subagents) | Command or steps | Expected |
|---|---|---|---|---|
| OC-1 | AC-22 | Architect, announced to the user right before and after (about 2 minutes, computer quiet) | Host in Release with a database of its own (D-29); a recorded episode 150x100 with 50 enemies and at least 1,000 steps in all; 1 request to warm up, then 10 times the last 100 steps after another recording was read, so that it is loaded anew each time | the slowest answer below 1 second |
| OC-2 | AC-23 | tester | Real trainer (image of this branch, tag of its own), Host with a database of its own; four trainings on 10x10 with one enemy; `BothInTurns` with 1 learning per phase; then a live run with every model. Before them the control task: hero alone on 2x1, no blocks, speed 1, 1 turn, rewards fixed in the check, about 100,000 episodes (first 20,000: only 2 learnings, see TD-5) | each learning side has learned at least twice, every model plays; nothing else of the four trainings is judged. Control task: the exit is the neighbour cell, a random hero finds it in about 1 of 9 episodes, a trained one nearly always; if not, look for the fault in the chain or in the check |
| OC-3 | AC-24 | tester | `dotnet build AiSandBox.slnx`, `pwsh -NoProfile -File engineering/check-references.ps1`, `dotnet ef migrations has-pending-model-changes` for Simulation | 0 warnings, 0 errors, no violations, no pending changes |
| OC-4 | usability of each part (requirement 29) | Architect | After each part: the pages of this part in the browser with a real Host | no error, the part can be used |

## Manual checks (user)
| Covers | Steps | Expected |
|---|---|---|
| AC-25 | Run: 3 enemies, start, watch the episode, switch both areas off and on | the two areas, their overlap and the actors can be told apart; it is clear whether the hero is seen |

## Review focus (reviewer)
- Requirement 2: without enemies nothing changes, in maps, steps, results, saved bodies, trainings. Any use of `Steps` that means all steps now, and the other way round.
- D-2: an observation that is read late. D-12: views of a page in the middle of a turn.
- D-20 to D-22: every decision completed exactly once, pending ones over a cut, the end of a stage, a game without decisions; the old rollouts without enemies.
- D-17, D-18, D-28: a model of the wrong side or of an older stage; cancel against a start at the same time; order of the locks.
- D-10: the migrations on real data.
- ADR 0002 to 0006; the invariants on randomness and shared state.

## Risks
- The size of the feature. Each part ends green and usable; when a later part has to stop, the state of the parts before is kept on the branch.
- GoRight with enemies: a second condition in old code. D-8 has its check.
