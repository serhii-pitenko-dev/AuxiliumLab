# Plan: 0013-model-training

Spec: `spec.md` (approved 2026-12-24). Branch: `feature/0013-model-training` from `batch/2026-12-24-1139`, which has 0011, 0009 and 0012.

## Decisions
**Boundaries**
- D-1 Simulation owns trainings, stages, reward, the queue and the saved models. It never sees gRPC, ONNX or Decision. New interfaces in `Simulation/Contracts`:
  - `ITrainer` (implemented by Integrations.AI): `Task<TrainerStatus> GetStatusAsync(ct)` (reachable, busy) and `Task<ITrainerSession> OpenAsync(TrainerStart, ct)`. `ITrainerSession : IAsyncDisposable`: `Start` (learning parameters and library versions the trainer reported), `StartStageAsync(TrainerStage, inputs, ct)` and `StepAsync(TrainerStep, ct)`, which return one `ActorAction` per game, and `FinishStageAsync(TrainerStep, ct)`, which returns the model file. Exceptions: `TrainerNotAvailableException` (not reachable or busy), `TrainerFailedException` (with the text of the trainer, null when the connection broke or was silent).
  - `IModelInputs` (implemented by Decision): `Version`, `GetSize(visionRadius)`, `StartEpisode(visionRadius, actorSpeed)`, which returns an `IModelInput` with `Write(Observation, Span<float>)`. One object per episode, so nothing can leak from one to the next.
  - `ITrainedModelLoader` (implemented by Decision): `Load(TrainedModelFile)` returns an `ITrainedModel : IDisposable`, opaque for Simulation, or throws `ModelUnreadableException`.
- D-2 `Decision/Contracts` (new, the first public types of Decision besides its module): `IModelEvaluatorFactory.Load(byte[] onnx)` and `IModelEvaluator : IDisposable` (`InputSize`, `Evaluate(ReadOnlySpan<float> input, Span<float> logits)`, thread-safe). Integrations.AI implements them with ONNX. The loader of Decision checks inputs, outputs, input version and that a test evaluation gives finite numbers.
- D-3 A loaded model travels explicitly: `EpisodeSetup.Model` (`ITrainedModel?`, not written to JSON) goes into `DecisionSetup`, which also gets the vision radius and the speed. No registry by id: that would be shared mutable state. Whoever loads it (series run, live run) disposes it after its last episode. In settings, commands and tables a model is only `long? ModelId`, the id of its training.
- D-4 The input and the memory of the model are one class in `Decision/Domain`, used by `IModelInputs` and by the new `TrainedModelDecisionMaker` alike. It does not reuse `CellMemory` of GoRight, which has the path search and other contents. Only cells that were really *seen* are remembered. The target of a blocked step that was never seen stays five zeros, because the spec says so for every cell that was never seen; that the step was blocked is one of the six other numbers.
- D-5 The model's outputs are numbered 0 to 8, `ActorAction` 1 to 9 (checked). On the wire and in all interfaces an action is always the number of `ActorAction`; only the trainer and `TrainedModelDecisionMaker` convert.

**Playing in a training**
- D-6 There is one episode loop, `EpisodeRunner` (F2). `TrainingRun` creates its own `EpisodeRunner` with an internal `IDecisionService` whose session hands the observation out and waits for the action. A game is one task that plays one episode after another. The run goes through the games strictly in their order: give the action, wait until the game asks for the next one or its episode has ended, start the next episode there. So numbers, maps and messages do not depend on threads.
- D-19 The last input of an ended episode (AC-6): `EpisodeRunner` asks for no decision after the last step, so its listener gets the last observation when it implements an internal interface of `Application/` for it (one call after the loop has its result). Nothing is added to `Contracts/`, and for every other listener nothing is calculated.
- D-7 `Domain/TrainingReward`: exit reward for the exit step, penalty / (turns x speed) for each step of the turn used up; *stay* uses `StepsLeftInTurn` of the observation before it. `Domain/RolloutSize`: requirement 5. `Domain/Training` and `TrainingStage`: states, progress, the rule of the two stages, errors. The last 1,000 outcomes are kept in the run; saved are their number, the won ones and the sum of the steps of the won ones.
- D-8 Seeds: `EpisodeSeed.Derive(seed XOR 0x547261696E696E67, number)`.

**Queue**
- D-9 `SeriesCoordinator`, `SeriesWorker` and `ISeriesWorker` become `QueueCoordinator`, `QueueWorker` and `IQueueWorker`, because they now run both. The current run is an `IQueueRun` (kind, id, `Completion`, `Shutdown`, `Cancel`, `LoseDatabase`), implemented by `SeriesRun` and `TrainingRun`. Rules, lock and handling of a lost database stay as they are; one lock for all commands of both kinds.
- D-10 Places: `GetEndOfQueueAsync` is the highest position of both tables + 1, under the lock. The choice reads both tables in one `REPEATABLE READ` transaction, because the comment in `ChooseNextAsync` explains why two moments would be wrong.
- D-11 `TrainingRun` waits up to 1 minute, trying again every second, both when the trainer cannot be reached and when it is busy. This is what lets "container stopped, then `up --wait`, then the next one runs" (AC-23) work.

**Storage**
- D-12 Tables in `simulation`: `trainings`, `training_stages` and `trained_models` (one row per training: the model of the last finished stage, replaced in the transaction that saves the result of the stage), both with a cascade from `trainings`. `series` gets `model_id` and `deleted_model_name`, `presets` gets `model_id`; no foreign key, because an ended series keeps the id after the deletion. A cancel writes the last name into the ended series in its own transaction, so nothing of the training itself remains (AC-10).
- D-13 The id is taken from the sequence of the table before the insert, because the default name has it. The name has a unique index on its normalized form, as presets have.
- D-14 A cancel against a start or a preset (AC-11): series and trainings are under the lock of the coordinator; saving a preset is not, so the cancel first takes `LockPresetsAsync`, and saving a preset with a model looks for the model after it has that lock.

**API and errors**
- D-15 A start looks for the request key first (a read), then asks the trainer (2 seconds at most, outside the lock), then runs the command, which looks for the key again.
- D-16 New codes in `ErrorCodes`: `TrainerNotAvailable` (503), `TrainingNotFound` (404), `TrainingNameTaken` (409), `ModelInUse` (409, with the ids of series and the names of presets), `ModelDeleted` (409, saving a live run), `ModelUnreadable` (reason of a series, failure of a live run). An unknown or unfit model, or a wrong radius, in a request is 400 with the field.
- D-17 *Before it* in the queue counts everything that comes before: the running or interrupted one and the waiting ones with a lower place.
- D-18 The stage in which a training failed stays *running* in the data (the spec has four states of a stage); the UI shows it as *failed*, because the training is `Failed`.

## New packages, project references, migrations
- .NET, versions of the spec: `Google.Protobuf` 3.37.1, `Grpc.Net.Client` 2.85.0, `Grpc.Tools` 2.86.0 (`PrivateAssets=all`), `Microsoft.ML.OnnxRuntime` 1.32.0, all only in `AiSandBox.Integrations.AI`.
- No package for the scripted trainer: a gRPC server package is not in the spec. The tests answer gRPC by hand on Kestrel with HTTP/2 (5 bytes of frame header, the message, the trailer `grpc-status`), with the message classes of Integrations.AI.
- Projects: `src/AiSandBox.Integrations.AI` (references Simulation, Decision, SharedKernel; messages generated `internal`, `InternalsVisibleTo` its tests, Host.UnitTests and IntegrationTests), `tests/AiSandBox.Integrations.AI.UnitTests` (references Integrations.AI, Decision, Simulation, SharedKernel). `Host`, `Host.UnitTests` and `IntegrationTests` may reference Integrations.AI. All in `check-references.ps1`, `AiSandBox.slnx`, `overview.md`.
- Migration `Training` of the Simulation context (D-12).
- Trainer image: `python:3.13-slim` and the versions of the spec, torch from the CPU index of PyTorch, `grpcio-tools` 1.86.1 only in the build stage.

## Feasibility checks
| Check (from the spec) | How | Result |
|---|---|---|
| F1: a cancel in the middle of *learn* frees the trainer without a restart | experiment outside the repository: the image of the spec with a trainer that has the structure of T-1; client cancels 1.5 seconds after the end of a rollout of 60,000 steps with radius 10, the next training starts in the same process; twice | confirmed twice: the learning went on to its end (about 7 seconds after the cancel), then the trainer was free; until then the next training was refused as busy, after that it ran to its end through two stages (8 and 3 games) in the same process |
| F2: the engine can be driven from outside for several games in step, without a second episode loop | experiment on a copy of the code, only through `IEpisodeRunner`, `IDecisionService` and `IEpisodeListener`: 3 games, 5,000 steps | confirmed: 148 episodes ended at different steps, two runs gave the same order, ends and seeds; a cancel ended all while they waited; an exception in one reached the caller and ended all |

## Integrations
| Integration | Protocol | Contract |
|---|---|---|
| Host -> trainer | gRPC, plain HTTP/2 on `127.0.0.1:15451` (setting `Trainer:Address`), one bidirectional stream per training, opened by Host (decided in the spec) | `contracts/trainer.proto` |

`contracts/trainer.proto`, package `aisandbox.training.v1`:
```proto
service Trainer {
  rpc GetStatus(StatusRequest) returns (StatusReply);           // busy or not; never waits for a training
  rpc Train(stream HostMessage) returns (stream TrainerMessage); // a second one at the same time: RESOURCE_EXHAUSTED
}
message HostMessage { oneof message { StartTraining start_training = 1; StartStage start_stage = 2; Step step = 3; } }
message StartTraining { sint64 seed = 1; int32 input_version = 2; int32 input_size = 3; }
message StartStage { int32 games = 1; int32 steps_per_game = 2; repeated float inputs = 3; }  // game after game
message Step {
  repeated float inputs = 1;       // of an ended game: the first input of its next episode
  repeated float rewards = 2;
  repeated bool ended = 3;
  repeated float last_inputs = 4;  // only of the ended games, in their order
  bool finish_stage = 5;           // only with the last step of a rollout: learn, then send the model
}
message TrainerMessage { oneof message { Started started = 1; Actions actions = 2; StageModel stage_model = 3; Failure failure = 4; Alive alive = 5; } }
message Started { map<string, string> learning_parameters = 1; map<string, string> versions = 2; }
message Actions { repeated int32 actions = 1; }  // numbers of ActorAction, 1 to 9
message StageModel { bytes onnx = 1; }           // input "input" [batch, input_size], output "logits" [batch, 9]
message Failure { string text = 1; }
message Alive {}
```
Host closes its side of the stream when the training is over and cancels the call in every other case.

## Implementation tasks (implementer)
Rounds: A = T-1; B = T-2, T-3; C = T-4, T-5; D = T-6, T-7; E = T-8, T-9. After each round the solution builds without warnings and all unit tests are green.

| Id | Context / layer | Task | Files | Read first | Serves | Depends on |
|---|---|---|---|---|---|---|
| T-1 | contracts, ml | The contract above. The trainer: `VecEnv` adapter whose step sends the actions and waits for the next message; a new PPO per stage that gets weights and optimizer; collect and learn in turns until `finish_stage`; ONNX export of the policy part; the work on its own thread, the handler sends its messages and `Alive` every 10 seconds, also while it learns; the end of the call sets a flag that the next read or send sees; the trainer is busy until that thread has ended. An error is sent as `Failure` with the end of its traceback. Service `trainer` in `compose.yaml` (`127.0.0.1:15451:50051`, health check through `GetStatus`, no volume, profile none), fixed versions, tests in `ml/tests` with the `unittest` of Python: AC-27, AC-28 | `contracts/trainer.proto`, `ml/**`, `compose.yaml`, `.dockerignore` | the F1 trial (path in the prompt); keep a reference to the server object, without one Python deletes it and the port closes | AC-24, AC-27, AC-28 | - |
| T-2 | Simulation `Contracts`, Decision | The interfaces of D-1 and D-2, `BrainKind.TrainedModel = 3`; the input with its memory (requirement 7), the drawing of the action (requirement 16, one `Pcg32.Next()` / 2^32 per decision), the decision maker, the loader | `Simulation/Contracts/*`, `Decision/Contracts/*`, `Decision/Domain/ModelInput.cs`, `ActionDraw.cs`, `TrainedModelDecisionMaker.cs`, `Decision/Application/*` | `GoRightDecisionMaker`, `Pcg32` | AC-4, AC-5, AC-16 | - |
| T-3 | Integrations.AI, Host | The project, its module, the ONNX evaluator (one thread per call, shared session), the gRPC client (silence of 2 minutes with `TimeProvider`, every gRPC error becomes one of the two exceptions), registration in Host, `Trainer:Address`, `check-references.ps1` | `src/AiSandBox.Integrations.AI/**`, `Directory.Packages.props`, `AiSandBox.slnx`, `Host/Program.cs`, `appsettings.json` | `contracts/trainer.proto` | AC-12, AC-16, AC-25 | T-1, T-2 |
| T-4 | Simulation Domain, Infrastructure, Migrations | `Training`, `TrainingStage`, `TrainingSettings` with limits and defaults, `RolloutSize`, `TrainingReward`, names, errors, seeds; mappings, migration, unit of work, readers | `Simulation/Domain/*`, `Infrastructure/*`, `src/AiSandBox.Migrations/Simulation/**` | `Series.cs`, `SeriesMapping.cs`, `SeriesUnitOfWork.cs`, `PresetList.cs` | AC-1, AC-2, AC-3, AC-7, AC-8, AC-15 | T-2 |
| T-5 | Simulation Application | D-9 to D-11; `TrainingRun` (games, exchange, progress after every rollout, result and model of a stage in one transaction, ends and errors); commands start, rename, cancel; queries list, get, models; the place in the queue of both kinds; logging with the id of the training | `Application/**` | `SeriesCoordinator`, `SeriesWorker`, `SeriesRun`, `SeriesDatabase`, the F2 trial (path in the prompt) | AC-6 to AC-15, AC-19 | T-3, T-4 |
| T-6 | Simulation Application, Statistics | Models in series, live runs and presets: the check of model and radius, loading at the start of a run, `SeriesFailureReason.ModelUnreadable`, the failure of a live run, deletion rules (D-14), name and *deleted* in the answers, saving a live run whose model is gone; *same conditions* ignores the model id | `StartSeries`, `SaveLiveRun`, `StartLiveRun`, `SavePreset`, `LiveRunKeeper`, `SeriesReader`, `SameConditions.cs` | these files | AC-11, AC-17, AC-18 | T-5 |
| T-7 | Host, Api.Dtos | The endpoints of requirement 22, validators, mapping, options, `modelId` and model name wherever a brain is given or answered, the queue in lists and single answers, `GET /api/health/trainer` | `Host/Controllers/*`, `Host/Trainings/*`, `Host/Validation/*`, `Api.Dtos/*`, `ErrorHandling/*` | `SeriesController`, `SeriesMapping`, `EpisodeSettingsValidator`, `OptionsController` | AC-1, AC-14, AC-18, AC-19 | T-6 |
| T-8 | UI | Menu *Training*; `Features/Training/`: form, list, page; models in the brain field of all forms with the locked radius; the waiting lines in Executions; the text of *Stop all*; *Save* of a live run disabled when its model is deleted and it was not saved | `UI.Web/Features/Training/**`, `Features/EpisodeForms/*`, `Features/Series/**`, `Features/Sandbox/**`, `Shell/TopMenu.razor`, `Routes`, `Api/*` | `StartSeriesPage`, `ExecutionsPage`, `EpisodeForm` | AC-20, AC-21, AC-26 | T-7 |
| T-9 | Docs | Requirement 25: ADR 0006, the four rows of ADR 0003, the note in ADR 0002, `overview.md` (under 300 lines), `glossary.md`, `CLAUDE.md` (under 100 lines), the rules, the README part about the trainer if there is one | `docs/**`, `CLAUDE.md`, `.claude/rules/*` | ADR 0003, ADR 0005 as a model | requirement 25 | T-8 |

## Test tasks (tester)
The scripted trainer is one class in `tests/Shared`, used by Integrations.AI.UnitTests and IntegrationTests. Tests of the rules of a training use an `ITrainer` in memory.

| Id | Kind | Covers | Notes |
|---|---|---|---|
| TT-1 | unit (Decision, Simulation, Integrations.AI) | AC-2 to AC-8, AC-16 | AC-16 needs model files of the real trainer: made once in the image by a script in `ml/`, stored in the tests with the 256 inputs and outputs |
| TT-2 | unit (Simulation, controlled clock) | AC-8, AC-12, AC-14, AC-15, AC-19 | silence of 2 minutes, wait of 1 minute |
| TT-3 | integration | AC-1, AC-9 to AC-13, AC-15, AC-17 to AC-19 | with the scripted trainer over real HTTP/2; concurrent starts, cancel against start and preset in both orders |
| TT-4 | unit (UI, bUnit) | AC-20, AC-21 | |
| TT-5 | Python, in the image | AC-27, AC-28 | `docker compose run --rm trainer python -m unittest discover -s tests` |
| TT-6 | integration | AC-25 | migration on an empty database and on one with the schema before, with series and presets (new `schema-0012.sql` fixture) |

## One-off checks
| Id | Covers | Run by | Steps | Expected |
|---|---|---|---|---|
| OC-1 | AC-24 | Architect | `docker compose build trainer`, `up -d --wait`, `docker port`, a connection to the LAN address of the computer, `pip freeze` in the image | ready; only 127.0.0.1; versions of the repository |
| OC-2 | AC-25 | tester | full build, `check-references.ps1`, `dotnet ef migrations has-pending-model-changes` | 0 warnings, no violations, none pending |
| OC-3 | AC-23 | Architect | in the UI and with Docker, trainings with small stages: stop the container during a training with a second one waiting, `up -d --wait`; kill my own Host process, start it; cancel during a long learning | as in the AC; the next one within a minute after the cancel |
| OC-4 | AC-29 | Architect, announced, computer quiet | one stage 100x100, 10,000 turns, speed 2, radius 10, 100 episodes; time of the learning from the log of the trainer, peak of `docker stats` read every second; cancelled after the first learning | report only, no limit |
| OC-5 | AC-22 | Architect, announced, computer quiet | a training with all defaults from the UI, with a live run during it; then series of 1,000 episodes on 10x10, 20x20 and 30x30 with the model, Random and GoRight, the same seed | report only: time of every stage, found exits |

Order: OC-1 to OC-3, then the measurements OC-4 (about 5 minutes) and OC-5 (10 to 20 minutes, then some minutes for the series) as the last step of the test round.

## Manual checks (user)
| Covers | Steps | Expected |
|---|---|---|
| AC-26 | `docker compose up -d --wait`, start Host, menu *Training*, *New training*, *Start*, watch the page | it is obvious which map the model is learning on, how far it is and how well it does |

## Review focus (reviewer)
- One sequence over two tables: places, choice, recovery, *Stop all*, a cancel during a save, a save that was given up and is committed late.
- `TrainingRun`: every end leaves no game, no stream and no loaded model behind; nothing is saved after a cancel; the order of the games decides everything that has a number.
- Input: the same in training and play, nothing that was not observed; numbers of the actions (D-5).
- Threads: the ONNX session is shared, inputs and random numbers are not.
- The text of the trainer reaches only the page of the training: not the log of the API errors, not notifications.
- Boundaries: ADR 0002 to 0006; gRPC and ONNX only in Integrations.AI; ADR 0004 for commands and queries.
- An old database keeps its series, places and presets.

## Risks
- Size: the largest feature so far. Five implementer rounds, each with a green build, keep the pieces reviewable.
- `_setup_learn`, `collect_rollouts` and `train` of Stable-Baselines3 are used one by one instead of `learn`, because Host decides when a stage ends. The version is fixed, and AC-28 covers it.
- The rename of D-9 touches many tests; it is done first and alone, before any behavior changes.
