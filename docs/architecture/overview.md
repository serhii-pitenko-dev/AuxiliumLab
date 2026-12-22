# Architecture overview

The entry point to the architecture: keep it under 300 lines; details go to ADRs. Terms: `glossary.md`.

## Purpose
The repository AuxiliumLab builds one product, AiSandBox (projects `AiSandBox.*`). AiSandBox runs actors in a grid world. Each actor's actions are chosen by a brain (Random, A*, Scripted, later AI). Series of episodes are run to compare brains by statistics. Long-term direction: `docs/product-vision.md`.

## Principles
- Backend is a modular monolith. Each bounded context is one project with its own onion as folders: `Contracts/` (public), `Domain/`, `Application/`, `Infrastructure/` (internal), plus one public DI module class that Host and the migration runner call (ADR 0003).
- Contexts use each other only through `Contracts/`. In-process events are planned for the first feature that needs them (ADR 0003).
- API DTOs are validated with FluentValidation in Host; contexts never see API DTOs (ADR 0003).
- Application use cases are commands or queries (lightweight CQRS): commands change state through the domain; queries read through read ports straight into DTOs, bypassing the domain. Folders `Application/Commands/<Name>/` and `Application/Queries/<Name>/`; one database, no separate read store. The simulation loop is not split (ADR 0004).
- `AiSandBox.Host` is the only external door. The UI talks only to the Host API.
- UI and integrations have a simplified structure, no onion.
- Episodes of a series run in parallel and independently, with a configurable degree of parallelism (ADR 0002).
- A series runs in a background worker hosted by Host, never inside an HTTP request; it can be stopped, resumed and cancelled (ADR 0002, 0003).
- Each context that stores data owns its PostgreSQL schema and its `DbContext`; it never reads or writes another context's schema. No business logic in the database (ADR 0003).
- Errors are typed exceptions handled at one point each in Host and in the worker; expected game outcomes are results, never exceptions (ADR 0003).

## Projects
| Project | Responsibility | Contents |
|---|---|---|
| `src/AiSandBox.Simulation` | World, episode loop, series | `Contracts/`: `IEpisodeRunner` (runs one episode from an `EpisodeSetup` and gives the caller's `IEpisodeListener` the initial state and every step), `IDecisionService` and `IEpisodeDecisions` (per-episode decision session), the commands and queries of a series, `ISeriesWorker`, the limits of all settings, their data types. `Domain/`: grid objects, grid, map generation, check of a ready state, turns, steps, end conditions, the shortest path, the states and counters of a series, the seed of an episode, the recording filter, a recorded episode and its state after any step. `Application/`: the episode loop with cancellation and `Debug` messages; the worker that runs series and records episodes, the commands and queries, the format of recordings and ready maps. `Infrastructure/`: tables `series`, `ready_maps`, `episode_results` and `recordings`; the totals that Statistics asks for. Later: enemies. |
| `src/AiSandBox.Decision` | Single entry point for decisions | Implements `IDecisionService`; `StartEpisode` returns an `IEpisodeDecisions` session per episode, the service keeps no per-episode state. `Domain/`: internal `IDecisionMaker`, `RandomDecisionMaker`. `Application/`: the service and its session. Later: A*, Scripted; the session groups actors per brain and batches AI calls. |
| `src/AiSandBox.Statistics` | Results and comparison | `Contracts/`: `ICompareSeries`, the figures of 1 to 10 series side by side and whether they have the *same conditions*. `Application/`: that query; it asks Simulation (`IGetSeriesResults`) and calculates rates and averages. Stores nothing: its schema is empty. |
| `src/AiSandBox.Integrations.AI` | AI brain (provisional) | Calls a trained model (gRPC to a model service proposed; in-process ONNX also open). How it plugs into Decision is TBD (ADR): `IDecisionMaker` is internal to Decision, so the project cannot implement it as described today. |
| `src/AiSandBox.SharedKernel` | Minimal shared kernel | `AppException` base, `ErrorCodes` constants, basic value objects such as `Position`, the random number generator `Pcg32`. No dependencies, no context-specific types. Referenced by the contexts, Integrations.AI, Api.Dtos and Host (ADR 0003). |
| `src/AiSandBox.Api.Dtos` | Data exchanged with the UI | DTOs (for example `PositionDto`) and SignalR event models; domain value objects are never exposed to the UI. Referenced by Host and Web. |
| `src/AiSandBox.Host` | External door, composition root | MVC controllers, FluentValidation of API DTOs, DI composition (calls each context's module), Serilog + OpenTelemetry, the `IExceptionHandler` that maps errors to ProblemDetails, the hosted service that runs `ISeriesWorker`. Later: SignalR hubs (0005), the in-process event bus (with its first user). References Web only to serve its static files. |
| `src/AiSandBox.UI.Web` | UI | Blazor WebAssembly; internal UI architecture TBD (ADR, before feature 0005, UI). |
| `src/AiSandBox.Migrations` | Database schema | EF Core migrations of all contexts (`MigrationsAssembly`), console runner, SQL scripts, seeds, statistics views. |
| `tests/AiSandBox.IntegrationTests` | Tests that need PostgreSQL | MSTest, Testcontainers: the runner as a process, Host through the in-memory test host. |
| `contracts/` | Cross-process contracts | `.proto` files (later). |
| `tests/AiSandBox.<Context>.UnitTests` | Unit tests per context | MSTest. |
| `tests/AiSandBox.Host.UnitTests` | In-process tests of Host | MSTest, HTTP tests through the in-memory test host. |

Non-AI brains (random, pathfinding, scripted, any algorithm written in C#) live in `Decision/Domain`. AI brains that call an external model are planned in `Integrations.AI`; how they plug into Decision is open ("Still open" in ADR 0003), because `IDecisionMaker` is internal to Decision.

## Dependencies
```mermaid
flowchart LR
    Web["AiSandBox.UI.Web"] -- "HTTP + SignalR" --> Host["AiSandBox.Host"]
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
    AI -. "plug-in TBD" .-> Dec
    Sim --> SK["AiSandBox.SharedKernel"]
    Host --> SK
    Dec --> SK
    Stat --> SK
    AI --> SK
    ApiC --> SK
```
`engineering/check-references.ps1` is the authoritative allowlist of project references: this section explains it, the script enforces it. A new project or reference is added to both.

SharedKernel references no project; Simulation and Api.Dtos reference only SharedKernel. Web sees SharedKernel only through Api.Dtos and uses only its `ErrorCodes`. `AiSandBox.Migrations` (not shown) references the contexts and reaches their internal `DbContext`s through `InternalsVisibleTo`; no project references it.

## Local database
PostgreSQL runs in Docker Compose (`compose.yaml`, container `aisandbox-postgres`, `127.0.0.1:15450`). From the repository root:
1. `pwsh engineering/setup-local-db.ps1`: once per computer or clone; creates the credentials (`.env` for Compose, user secrets for Host and the runner).
2. `docker compose up -d --wait`
3. `dotnet run --project src/AiSandBox.Migrations`: applies the pending migrations. Host never changes the schema.

Host starts without a database; `GET /api/health/database` tells whether it is reachable. The series API answers 503 until the database is reachable and migrated; no restart is needed then. An environment variable `ConnectionStrings__AiSandBox` overrides the user secrets.

## Logs
Host logs to the console and to `logs/host-<date>.log` in its working directory (`src/AiSandBox.Host/logs/` with `dotnet run`; git-ignored, at most 10 files of 100 MB). Our `Debug` messages go only to the file. They are switched on without a restart: `Serilog:MinimumLevel:Override:AiSandBox` in `src/AiSandBox.Host/appsettings.json`; the committed value stays `Information`. The skill `debug-logs` describes how the agent uses it; what is logged at which level: `.claude/rules/shared.md`.

## Flow: run an episode
Exists since feature 0004. A series calls it for each of its episodes; a single episode is a series of 1.

```mermaid
sequenceDiagram
    participant C as Caller
    participant S as Simulation (IEpisodeRunner)
    participant D as Decision
    C->>S: RunAsync(setup, listener, token)
    S->>S: check the setup, build the world (generated from the seed, or a ready state)
    S->>D: StartEpisode(actor ids, brains, seed)
    D-->>S: IEpisodeDecisions session
    S->>C: listener: initial state
    loop each step, until the exit, the turn limit, a cancellation or an exception
        S->>D: session.DecideAsync(observations)
        D-->>S: one action per actor
        S->>S: apply the action
        S->>C: listener: step (number, turn, action, result, changes)
    end
    S-->>C: EpisodeResult
```

The initial state plus the changes of the steps gives the state after every step. The same setup, seed and code version give the same episode when the brain is deterministic (ADR 0003, Randomness and reruns).

## Flow: run a series
Exists since feature 0007, recordings, ready maps and statistics since 0008. Progress over SignalR and the UI come with 0005.

A series never runs inside an HTTP request. The request saves it as `Queued` and returns its id; the worker, started by Host, runs one series at a time in the order of the queue, its episodes in parallel. Results are saved in batches together with the counters. The API reads the progress from the database.

All episodes run on generated maps, each on its own, or all on one ready map: a step of a recording or a map given as JSON, of which the series keeps its own copy. A series can record the episodes that match its filter: their steps are kept in memory until the episode ends and are saved with its result.

```mermaid
sequenceDiagram
    participant C as API client
    participant H as Host API
    participant S as Simulation (commands, worker)
    participant E as IEpisodeRunner and Decision
    participant DB as PostgreSQL (schema simulation)
    C->>H: POST /api/series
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

Cancel is possible in every state and deletes the series with its results and recordings. The recordings alone can be deleted unless the series is running. An `Interrupted` series holds the queue until the user decides. Commands and the worker's choice of the next series take effect one after another. While the database is lost, commands get 503 and the worker tries again every 5 seconds. Decisions and reasons: ADR 0003, "Background worker and recovery"; details: `specs/0007-series/spec.md`.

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

## Invariants (checked by the reviewer)
- A context never references another context's internals, only its `Contracts/`.
- `Domain/` does not depend on `Infrastructure/` or on external libraries (`AiSandBox.SharedKernel` is allowed).
- In `Domain/` and `Application/`: randomness only from the episode-seeded RNG, time only from an injected `TimeProvider` (no `Random.Shared`, `new Random()`, `Guid.NewGuid()`, `DateTime.Now`/`UtcNow`).
- No shared mutable state between episodes: each has its own world, RNG and decision session.

## First iteration
Grid, one actor with the Random brain looking for the exit; a series of N episodes; statistics: success rate and steps. No AI. Feature order: `specs/queue.md`.

## Open decisions
The single list is "Still open" in ADR 0003 (UI architecture, ML inference and training stack, Integrations.AI plug-in, integration protocol policy, e2e test setup, the live view of an episode, the event bus). The worker mechanism and the cleanup are implementation details, not ADRs.

## ADR index
Active decisions only. A superseded ADR is marked `Superseded by NNNN` in its own file and removed from this list.

| ADR | Decision |
|---|---|
| [0001](../adr/0001-agentic-development-workflow.md) | Agentic development workflow: architect skill, subagents, hooks, specs. |
| [0002](../adr/0002-modular-monolith.md) | Backend as a modular monolith of bounded contexts; series run in a background worker, episodes in parallel. |
| [0003](../adr/0003-stack-and-runtime.md) | .NET 11, Blazor WebAssembly, MVC controllers, plain handlers, FluentValidation, typed errors, Serilog + OpenTelemetry, episode-level recovery, statistics on request without a copy, recordings in `jsonb` with a format version, PostgreSQL with a schema per context. |
| [0004](../adr/0004-lightweight-cqrs.md) | Lightweight CQRS: application use cases are commands (through the domain) or queries (read ports straight to DTOs, bypassing the domain); same database, no read store. |
