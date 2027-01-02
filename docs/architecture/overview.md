# Architecture overview

The entry point to the architecture: keep it under 300 lines; details go to ADRs. Terms: `glossary.md`.

## Purpose
The repository AuxiliumLab builds one product, AiSandBox (projects `AiSandBox.*`). AiSandBox runs actors in a grid world: a hero that looks for the exit, and enemies that catch it. Each actor's actions are chosen by a brain (Random, GoRight for the hero, Chaser for the enemies, a trained model, later A* and Scripted). Series of episodes are run to compare brains by statistics, and trainings make new models. Long-term direction: `docs/product-vision.md`.

## Principles
- Backend is a modular monolith. Each bounded context is one project with its own onion as folders: `Contracts/` (public), `Domain/`, `Application/`, `Infrastructure/` (internal), plus one public DI module class that Host and the migration runner call (ADR 0003).
- Contexts use each other only through `Contracts/`. In-process events are planned for the first feature that needs them (ADR 0003).
- API DTOs are validated with FluentValidation in Host; contexts never see API DTOs (ADR 0003).
- Application use cases are commands or queries (lightweight CQRS): commands change state through the domain; queries read through read ports straight into DTOs, bypassing the domain. Folders `Application/Commands/<Name>/` and `Application/Queries/<Name>/`; one database, no separate read store. The simulation loop is not split (ADR 0004).
- `AiSandBox.Host` is the only external door. The UI talks only to the Host API.
- UI and integrations have a simplified structure, no onion.
- Episodes of a series run in parallel and independently, with a configurable degree of parallelism (ADR 0002).
- Series and trainings run in one background worker hosted by Host, never inside an HTTP request. They wait in one queue, one runs at a time. A series can be stopped, resumed and cancelled, a training only cancelled (ADR 0002, 0003, 0006); an experiment is several trainings in this queue.
- Each context that stores data owns its PostgreSQL schema and its `DbContext`; it never reads or writes another context's schema. No business logic in the database (ADR 0003).
- Errors are typed exceptions handled at one point each in Host and in the worker; expected game outcomes are results, never exceptions (ADR 0003).

## Projects
| Project | Responsibility | Contents |
|---|---|---|
| `src/AiSandBox.Simulation` | World, episode loop, series, trainings, experiments | `Contracts/`: `IEpisodeRunner` (runs one episode from an `EpisodeSetup` and gives the caller's `IEpisodeListener` the initial state and every step), `IDecisionService` and `IEpisodeDecisions` (per-episode decision session), the commands and queries of series, trainings, experiments and models, `IQueueWorker`, `ITrainer` (implemented by Integrations.AI), `IModelInputs` and `ITrainedModelLoader` (implemented by Decision), the limits of all settings, their data types. `Domain/`: grid objects, grid, map generation, check of a ready state, turns, steps, what an actor sees within its vision radius, end conditions, the shortest path, the states and counters of a series, the seed of an episode, the recording filter, a recorded or watched episode and its state after any step, presets; a training with its stages, reward and size of a rollout; an experiment and the check of its variants. `Application/`: the episode loop with cancellation and `Debug` messages; `QueueCoordinator` and `QueueWorker`, which run the series and trainings of the one queue; the run of a series, which records episodes, and the run of a training, which plays its games in step with the trainer; the commands and queries, the format of recordings and ready maps; the live run and the one recording that is being viewed, both in memory. `Infrastructure/`: tables `series`, `ready_maps`, `episode_results`, `recordings`, `presets`, `experiments`, `trainings`, `training_stages`, `training_points` and `trained_models`; the totals that Statistics asks for. |
| `src/AiSandBox.Decision` | Single entry point for decisions | Implements `IDecisionService`; `StartEpisode` returns an `IEpisodeDecisions` session per episode, the service keeps no per-episode state. `Contracts/`: `IModelEvaluatorFactory` and `IModelEvaluator` (implemented by Integrations.AI). `Domain/`: internal `IDecisionMaker`, `RandomDecisionMaker`, `GoRightDecisionMaker` and `ChaserDecisionMaker` (every actor has its own memory of what it has seen; own path search), `TrainedModelDecisionMaker`; the input of a model with its memory, the drawing of the action. `Application/`: the service and its session, which calls each brain once per step with the observations of its actors; the loader that checks a model file. Later: A*, Scripted. |
| `src/AiSandBox.Statistics` | Results and comparison | `Contracts/`: `ICompareSeries`, the figures of 1 to 30 series side by side, whether they have the *same conditions*, and which of them have an equal ready map; `IListSeriesFigures`, the completed series in pages with their figures. `Application/`: these queries; they ask Simulation (`IListSeries`, `IGetSeriesResults`) and calculate rates (also *blocked steps*, *walked into an enemy* and *in each other's way*) and averages. Stores nothing: its schema is empty. |
| `src/AiSandBox.Integrations.AI` | gRPC and ONNX, nowhere else | `Training/`: the client of the trainer (`contracts/trainer.proto`), implements `ITrainer` of Simulation. `Models/`: evaluates a trained model in Host with ONNX, implements `IModelEvaluatorFactory` of Decision. |
| `src/AiSandBox.SharedKernel` | Minimal shared kernel | `AppException` base, `ErrorCodes` constants, basic value objects such as `Position`, the calculation of the number of enemies and of the room for them (`EnemyAmount`, `EnemyWay`), the random number generator `Pcg32`. No dependencies, no context-specific types. Referenced by the contexts, Integrations.AI, Api.Dtos and Host (ADR 0003). |
| `src/AiSandBox.Api.Dtos` | Data exchanged with the UI | DTOs (for example `PositionDto`); domain value objects are never exposed to the UI, except `EnemyAmount` and `EnemyWay` of the shared kernel. Referenced by Host and Web. |
| `src/AiSandBox.Host` | External door, composition root | MVC controllers, FluentValidation of API DTOs, DI composition (calls each context's module), Serilog + OpenTelemetry, the `IExceptionHandler` that maps errors to ProblemDetails, the hosted service that runs `IQueueWorker`, the one that ends a live run at the shutdown. Later: the in-process event bus (with its first user). References Web only to serve its static files. |
| `src/AiSandBox.UI.Web` | UI | Blazor WebAssembly with MudBlazor. `Features/<Area>/` (page, components and logic together), `Api/` (one typed client, retries, `ApiException`), `Shell/` (layout, notifications, polling, error texts). Progress by polling (ADR 0005). |
| `src/AiSandBox.Migrations` | Database schema | EF Core migrations of all contexts (`MigrationsAssembly`), console runner, SQL scripts, seeds, statistics views. |
| `tests/AiSandBox.IntegrationTests` | Tests that need PostgreSQL | MSTest, Testcontainers: the runner as a process, Host through the in-memory test host. One server for most classes; every test has its own database, a copy of one that the runner has migrated. |
| `tests/AiSandBox.Heavy.IntegrationTests` | The same, for the groups of tests that take minutes | Runs at the same time in a process of its own; shares its helpers with the project above through `tests/Shared/Integration`. |
| `contracts/` | Cross-process contracts | `trainer.proto`: Host and the trainer. |
| `ml/` | The trainer | Python with Stable-Baselines3, runs in a container (service `trainer` of `compose.yaml`); its tests in `ml/tests` run in its image. |
| `tests/AiSandBox.<Context>.UnitTests` | Unit tests per context | MSTest. |
| `tests/AiSandBox.Integrations.AI.UnitTests` | Unit tests of Integrations.AI | MSTest; the client with a scripted trainer (a gRPC server on Kestrel, `tests/Shared`), ONNX with model files of the real trainer. |
| `tests/AiSandBox.Host.UnitTests` | In-process tests of Host | MSTest, HTTP tests through the in-memory test host. |
| `tests/AiSandBox.UI.Web.UnitTests` | Unit tests of the UI | MSTest; the logic with a fake clock and a fake API, the behavior of components with bUnit. No browser. |

All brains live in `Decision/Domain`, also the one that plays with a trained model: Decision makes the input of the model and draws the action, `Integrations.AI` only evaluates the model.

## Dependencies
```mermaid
flowchart LR
    Web["AiSandBox.UI.Web"] -- "HTTP" --> Host["AiSandBox.Host"]
    Web --> ApiC["AiSandBox.Api.Dtos"]
    Host --> ApiC
    Host -- "static files only" --> Web
    Host --> Sim["AiSandBox.Simulation"]
    Host --> Dec["AiSandBox.Decision"]
    Host --> Stat["AiSandBox.Statistics"]
    Host --> AI["AiSandBox.Integrations.AI"]
    Dec -- "Contracts only" --> Sim
    Stat -- "Contracts only" --> Sim
    AI -- "Contracts only" --> Sim
    AI -- "Contracts only" --> Dec
    Sim --> SK["AiSandBox.SharedKernel"]
    Host --> SK
    Dec --> SK
    Stat --> SK
    AI --> SK
    ApiC --> SK
```
`engineering/check-references.ps1` is the authoritative allowlist of project references: this section explains it, the script enforces it. A new project or reference is added to both.

SharedKernel references no project; Simulation and Api.Dtos reference only SharedKernel. Web sees SharedKernel only through Api.Dtos and uses only its `ErrorCodes`, `EnemyAmount` and `EnemyWay`. `AiSandBox.Migrations` (not shown) references the contexts and reaches their internal `DbContext`s through `InternalsVisibleTo`; no project references it.

## Local database
PostgreSQL runs in Docker Compose (`compose.yaml`, container `aisandbox-postgres`, `127.0.0.1:15450`). From the repository root:
1. `pwsh engineering/setup-local-db.ps1`: once per computer or clone; creates the credentials (`.env` for Compose, user secrets for Host and the runner).
2. `docker compose up -d --wait`
3. `dotnet run --project src/AiSandBox.Migrations`: applies the pending migrations. Host never changes the schema.

Host starts without a database; `GET /api/health/database` tells whether it is reachable. The series API answers 503 until the database is reachable and migrated; no restart is needed then. An environment variable `ConnectionStrings__AiSandBox` overrides the user secrets.

## The trainer
Only needed to train a model; everything else, also playing with a trained model, works without it. It is the service `trainer` of `compose.yaml` (container `aisandbox-trainer`, `127.0.0.1:15451`; Host: setting `Trainer:Address`). `docker compose up -d --wait` starts it and builds its image only when there is none, which takes some minutes. **It does not rebuild an existing image.** After a change in `ml/` or `contracts/`:
1. `docker compose build trainer`
2. `docker compose up -d --wait`: replaces the container; a running training becomes `Failed`.

Its tests, in the image: `docker compose run --rm trainer python -m unittest discover -s tests`. `GET /api/health/trainer` tells whether Host reaches it. Its log is the output of the container.

## Logs
Host logs to the console and to `logs/host-<date>.log` in its working directory (`src/AiSandBox.Host/logs/` with `dotnet run`; git-ignored, at most 10 files of 100 MB). Our `Debug` messages go only to the file. They are switched on without a restart: `Serilog:MinimumLevel:Override:AiSandBox` in `src/AiSandBox.Host/appsettings.json`; the committed value stays `Information`. The skill `debug-logs` describes how the agent uses it; what is logged at which level: `.claude/rules/shared.md`.

## Flow: run an episode
Exists since feature 0004. A series calls it for each of its episodes, a live run for its only one.

```mermaid
sequenceDiagram
    participant C as Caller
    participant S as Simulation (IEpisodeRunner)
    participant D as Decision
    C->>S: RunAsync(setup, listener, token)
    S->>S: check the setup, build the world (generated from the seed, or a ready state)
    S->>D: StartEpisode(seed, per actor: id, side, speed, vision radius, brain, model)
    D-->>S: IEpisodeDecisions session
    S->>C: listener: initial state
    loop each step, until the exit, a catch, the turn limit, a cancellation or an exception
        S->>D: session.DecideAsync(observations)
        Note over S,D: the hero makes all steps of its turn, then every enemy its own
        D-->>S: the action of the actor whose step it is
        S->>S: apply the action
        S->>C: listener: step (number, turn, action, result, changes)
    end
    S-->>C: EpisodeResult
```

An observation has only the cells that the actor sees: those within its vision radius that no block hides, or the whole map with radius -1. They are calculated when the brain reads them, so a brain that does not look costs nothing.

The initial state plus the changes of the steps gives the state after every step. The same setup, seed and code version give the same episode when the brain is deterministic (ADR 0003, Randomness and reruns).

## Flow: run a series
Exists since feature 0007, recordings, ready maps and statistics since 0008, the UI since 0005. The UI reads the progress every 5 seconds.

A series never runs inside an HTTP request. The request saves it as `Queued` and returns its id; the worker, started by Host, runs one series at a time in the order of the queue, its episodes in parallel. Results are saved in batches together with the counters. The API reads the progress from the database.

All episodes run on generated maps, each on its own, or all on one ready map: a step of a recording or a map given as JSON, of which the series keeps its own copy. A series can record the episodes that match its filter: their steps are kept in memory until the episode ends and are saved with its result. The saved JSON has a format version, now 4 for recordings and 2 for ready maps; all earlier ones are still read. Since version 4 a step can have the move probabilities of a trained model, when the series was set to record them.

```mermaid
sequenceDiagram
    participant C as API client
    participant H as Host API
    participant S as Simulation (commands, worker)
    participant E as IEpisodeRunner and Decision
    participant DB as PostgreSQL (schema simulation)
    C->>H: POST /api/series, with a request key
    H->>S: IStartSeries
    S->>DB: save as Queued
    H-->>C: 201, id and seed
    S->>DB: the first Queued becomes Running, if nothing is Interrupted
    par episodes in parallel, seed from series seed and number
        S->>E: RunAsync(setup, token)
        E-->>S: result, or an exception (failed episode)
    and one save at a time
        S->>DB: batch of results, recordings and counters
    end
    S->>DB: last batch and the new state, one transaction
    C->>H: GET /api/series/{id}
    H->>DB: IGetSeries (through Simulation)
    H-->>C: progress
```

```mermaid
stateDiagram-v2
    [*] --> Queued: start
    Queued --> Running: worker
    Queued --> Stopped: stop
    Queued --> Failed: its ready map cannot be read
    Running --> Stopped: stop
    Running --> Interrupted: Host or database went down
    Running --> Completed
    Running --> Failed: limit of failed episodes, no valid result, worker fault
    Stopped --> Queued: resume, end of the queue
    Interrupted --> Queued: resume, first place kept
    Interrupted --> Stopped: stop
```

Cancel is possible in every state and deletes the series with its results and recordings. The recordings alone can be deleted unless the series is running. An `Interrupted` series holds the queue, also for the trainings behind it, until the user decides. Commands and the worker's choice of the next series or training take effect one after another. While the database is lost, commands get 503 and the worker tries again every 5 seconds. Decisions and reasons: ADR 0003, "Background worker and recovery"; details: `specs/0007-series/spec.md`.

## Flow: train a model
Exists since feature 0013, with enemies since 0014, experiments since 0022. Decisions and reasons: ADR 0006; details: `specs/0013-model-training/spec.md`, `specs/0014-enemies/spec.md`, `specs/0022-experiments/spec.md`.

The hero learns, or the enemies (one model for all of them), or both in one training: in turns or at once. A side that does not learn plays with a brain that the user has chosen. A model belongs to one side and learns with PPO in stages. The user makes the list of 1 to 10 stages, each with its own map size of 2x1 to 150x100, in any order; Host proposes one for a map from 10x10 on, without smaller stages (`ProposedStages`, the one calculation for the form, the defaults and `GET /api/trainings/proposed-stages`, spec 0015). The enemies are set once for all stages, by one of four ways (glossary, *Setting of the enemies*); every stage has the number for its own map size, unless the user has typed one for it (`TrainingSettings.GetEnemyCount` decides). A stage has several games at the same time. They play until the trainer has a rollout of a side, then wait while it learns from it. A training in which one side learns ends early after two stages one after another that have not reached the threshold of its success (found exits or catches); a joint training always plays all stages.

```mermaid
sequenceDiagram
    participant H as Host API
    participant S as Simulation (worker, run of the training)
    participant E as IEpisodeRunner, one per game
    participant T as Trainer (container)
    participant DB as PostgreSQL (schema simulation)
    H->>S: IStartTraining or IStartExperiment (503 when the trainer is off)
    S->>DB: save as Queued, in the queue of the series (all variants of an experiment in one transaction)
    S->>DB: its turn: Running
    S->>T: open the stream (gRPC): seed, the sides that learn, sizes of their inputs
    loop each stage
        S->>T: number of games, inputs of the actors that decide first
        loop until the stage has its episodes
            loop until a side has its rollout
                T-->>S: one action for each of these actors
                S->>E: every game goes on until an actor that learns has to decide
                S->>T: rewards of the decisions that are complete, inputs of the next actors
            end
            T->>T: the side learns from its rollout
            T-->>S: with the next actions: figures of this learning
            S->>S: a point, when enough episodes have ended
            S->>DB: progress and the points that wait
        end
        T-->>S: model of each side that learns (ONNX)
        S->>DB: result, models and the last point, one transaction
    end
    S->>DB: Completed or Failed
```

The input of the model is made by Decision (`IModelInputs`), the same code as in play. The model can then be chosen as a brain: a series or a live run loads it once at its start, and Host evaluates it itself. A training is never resumed; one that was `Running` when Host or the database went down becomes `Failed` and keeps the model or the pair of models of its last finished stage.

Actors that do not learn are answered by Decision inside Host, so only the actors of the learning sides cost messages. A decision is complete when its actor decides again or the episode ends: what happens in between, also in the turns of others, belongs to its reward. Simulation calculates the reward (`Domain/TrainingReward.cs`): a part of the penalty for the steps, a price for a hit into a wall, and what the end of the episode gives; the trainer gets only the sum.

**Experiments** (feature 0022): `POST /api/experiments` has the common settings and stages, and for each setting that varies one value per variant. Host makes the settings of every variant from it, and Simulation saves the experiment and its 2 to 10 trainings together or not at all, one behind the other in the queue, with one start seed and one list of stages. From then on each is an ordinary training; the run knows nothing of the experiment. The table `experiments` has the name, the number of variants and which settings vary, but not their values: these are read from the trainings, which have the id of the experiment and their number in it. `GET /api/experiments/{id}` gives the experiment with all its trainings from one moment, its state, counts and time left. *Stop* deletes the variants that wait or run, *Delete* all of them unless the model of one is in use: first those that do not run, in one transaction, then the running one, and nothing else starts in between. An experiment is deleted with its last training.

**Room for the enemies** (feature 0023): `EnemyAmount.GetLimit` says how many enemies can be asked for on a generated map. Simulation checks it only for new work: the start of a live run, a series, a training or an experiment, and the saving of a preset. Starts of series, trainings and experiments are first looked up by their request key, so a repeated one is not refused for it. What was saved before is not checked again, and `EpisodeSetupValidator.Validate`, which runs for every episode, does not ask for it. Host checks it itself only in the query for proposed stages; the forms show the same limit. A map can still get fewer enemies than set; a training counts these games for every stage.

**Points** (feature 0019) keep what has happened over the time of a training, at most about 100 per stage: `Domain/PointRecorder.cs` adds up the ended episodes, their rewards and the figures of the learnings (*randomness*, *prediction*), the blocked steps and the collisions with and between enemies, and makes a point after a learning when at least 1/100 of the episodes of the stage have ended since the point before, and at the end of a stage from the rest, also without a learning. Points are only added, never changed or joined; a crash or a failure costs at most the last one. `GET /api/trainings/{id}/points?after=n` gives them as counts and sums; the UI calculates shares and averages.

## Flow: watch an episode
Exists since feature 0005. Decisions and reasons: ADR 0005; details: `specs/0005-ui/spec.md`.

A live run is one episode that Host plays at full speed in its memory; at most one exists. It is not a series, does not wait for one and needs no database. The UI follows at its own pace, so playing, stepping back and jumping never reach the engine. A live run that has ended is forgotten 10 minutes after the last read, or at once with *Cancel* (`DELETE /api/live-runs/{id}`), which also ends a running one. A recording is watched in the same way: Host reads it once, keeps it in memory while it is being viewed, and answers the same two questions.

```mermaid
sequenceDiagram
    participant U as UI (player)
    participant H as Host API
    participant S as Simulation (live run in memory)
    participant E as IEpisodeRunner and Decision
    U->>H: POST /api/live-runs
    H->>S: IStartLiveRun
    H-->>U: 201, id and seed
    S->>E: RunAsync(setup, listener, token)
    E-->>S: initial state, steps
    loop every 5 seconds, until the end
        U->>H: GET /api/live-runs/{id}: state, steps played
    end
    U->>H: GET .../state?step=n: map after a step, visible cells
    U->>H: GET .../steps?from=n: at most 100 steps, of all actors or of one, visible cells after each
    opt save, when it is completed
        U->>H: POST /api/live-runs/{id}/save
        H->>S: a series of one episode with the same seed (one series, however often it is sent)
    end
```

The UI builds the map after every step itself from a map and the changes of the steps, and keeps only what is near the shown step. What the hero and the enemies see comes from Host with the map and with every step, and the UI only draws it. It is not stored: Simulation calculates it for each answer from the state and the vision radius of the live run or the series, with the same code as for the brain. The explored cells (seen up to a step) come the same way: the map has all of them, a step those that were seen for the first time in it. For them Simulation goes through the steps before the asked one, once per kept episode and only when somebody reads; a live run does not wait for it. The endpoints of a recording are `GET /api/series/{id}/recordings/{number}/steps` and `.../state`.

The player shows all actors or one chosen actor. Every map answer has the list of the actors and whether each plays with a trained model. Steps can be asked for one actor (`actor=hero` or its id), forwards and backwards: `Domain/ViewedEpisode.cs` keeps the numbers of the steps of each, so the journal and the next move of an actor need no steps of the others. A step of a trained model has its move probabilities: in a live run always, in a recording when they were recorded.

The forms read `GET /api/options` (limits, defaults and brains, from the code that validates; works without a database; the number of enemies on a map and the room for them are calculated by `EnemyAmount` in the backend and in the UI), `/api/presets` (list, save, delete) and `GET /api/models` (the trained models that can be chosen, each for its side).

## Flow: read the figures
Exists since feature 0008. Decisions and reasons: ADR 0003, "Results, statistics and recordings".

```mermaid
sequenceDiagram
    participant C as API client
    participant H as Host API
    participant T as Statistics (ICompareSeries)
    participant S as Simulation (IGetSeriesResults)
    participant DB as PostgreSQL (schema simulation)
    C->>H: GET /api/statistics?seriesId=1&seriesId=2
    H->>T: ids
    loop each series
        T->>S: id
        S->>DB: series, ready map, totals per outcome, in one snapshot
        S-->>T: SeriesResults
    end
    T->>T: rates, averages, same conditions
    T-->>H: SeriesComparison
    H-->>C: figures in the order asked for
```

This request serves the comparison. The table of the UI reads `GET /api/statistics/series?skip=&take=`: the completed series in pages, with the same figures.

The page *Charts* (feature 0019) draws both kinds and stores nothing: up to 10 trainings, for example all variants of an experiment, from their points, read every 5 seconds only as far as they are new, until the training has ended; runs from the comparison above, one bar per series.

## Invariants (checked by the reviewer)
- A context never references another context's internals, only its `Contracts/`.
- `Domain/` does not depend on `Infrastructure/` or on external libraries (`AiSandBox.SharedKernel` is allowed).
- In `Domain/` and `Application/`: randomness only from the episode-seeded RNG, time only from an injected `TimeProvider` (no `Random.Shared`, `new Random()`, `Guid.NewGuid()`, `DateTime.Now`/`UtcNow`).
- No shared mutable state between episodes: each has its own world, RNG and decision session.

## First iteration
Grid, one actor with the Random brain looking for the exit; a series of N episodes; statistics: success rate and steps. No AI. Feature order: `specs/queue.md`.

## Open decisions
The single list is "Still open" in ADR 0003 (e2e test setup, the event bus). The worker mechanism and the cleanup are implementation details, not ADRs.

## ADR index
Active decisions only. A superseded ADR is marked `Superseded by NNNN` in its own file and removed from this list.

| ADR | Decision |
|---|---|
| [0001](../adr/0001-agentic-development-workflow.md) | Agentic development workflow: architect skill, subagents, hooks, specs. |
| [0002](../adr/0002-modular-monolith.md) | Backend as a modular monolith of bounded contexts; series run in a background worker, episodes in parallel. |
| [0003](../adr/0003-stack-and-runtime.md) | .NET 11, Blazor WebAssembly, MVC controllers, plain handlers, FluentValidation, typed errors, Serilog + OpenTelemetry, episode-level recovery, statistics on request without a copy, recordings in `jsonb` with a format version, PostgreSQL with a schema per context. |
| [0004](../adr/0004-lightweight-cqrs.md) | Lightweight CQRS: application use cases are commands (through the domain) or queries (read ports straight to DTOs, bypassing the domain); same database, no read store. |
| [0005](../adr/0005-ui-architecture.md) | UI: MudBlazor, folders by feature, one typed API client, polling instead of SignalR; the live run in the memory of Host, steps read in pieces; presets in the database, limits in code. |
| [0006](../adr/0006-training-and-trained-models.md) | Training with PPO of Stable-Baselines3 in a container, gRPC with one stream opened by Host; trained models run in Host with ONNX; trainings, their queue and the models belong to Simulation; the text of an error of the trainer is saved. |
