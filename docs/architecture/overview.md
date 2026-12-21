# Architecture overview

The entry point to the architecture: keep it under 300 lines; details go to ADRs. Terms: `glossary.md`.

## Purpose
The repository AuxiliumLab builds one product, AiSandBox (projects `AiSandBox.*`). AiSandBox runs actors in a grid world. Each actor's actions are chosen by a brain (Random, A*, Scripted, later AI). Series of episodes are run to compare brains by statistics. Long-term direction: `docs/product-vision.md`.

## Principles
- Backend is a modular monolith. Each bounded context is one project with its own onion as folders: `Contracts/` (public), `Domain/`, `Application/`, `Infrastructure/` (internal), plus one public DI module class that Host and the migration runner call (ADR 0003).
- Contexts use each other only through `Contracts/` and in-process events (bus interfaces in SharedKernel, implementation in Host; ADR 0003).
- API DTOs are validated with FluentValidation in Host; contexts never see API DTOs (ADR 0003).
- Application use cases are commands or queries (lightweight CQRS): commands change state through the domain; queries read through read ports straight into DTOs, bypassing the domain. Folders `Application/Commands/<Name>/` and `Application/Queries/<Name>/`; one database, no separate read store. The simulation loop is not split (ADR 0004).
- `AiSandBox.Host` is the only external door. The UI talks only to the Host API.
- UI and integrations have a simplified structure, no onion.
- Episodes of a series run in parallel and independently, with a configurable degree of parallelism (ADR 0002).
- A series runs in a background worker hosted by Host, never inside an HTTP request; it can be cancelled (ADR 0002).
- Each context that stores data owns its PostgreSQL schema and its `DbContext`; it never reads or writes another context's schema. No business logic in the database (ADR 0003).
- Errors are typed exceptions handled at one point each in Host and in the worker; expected game outcomes are results, never exceptions (ADR 0003).

## Projects
| Project | Responsibility | Contents |
|---|---|---|
| `src/AiSandBox.Simulation` | World and episode loop | `Contracts/`: `IEpisodeRunner` (runs one episode from an `EpisodeSetup` and gives the caller's `IEpisodeListener` the initial state and every step), `IDecisionService` and `IEpisodeDecisions` (per-episode decision session), their data types. `Domain/`: grid objects, grid, map generation, check of a ready state, turns, steps, end conditions. `Application/`: the episode loop with cancellation and `Debug` messages. Later: series and saving results in `Application/` and `Infrastructure/` (0007), recordings and events (0008), enemies. |
| `src/AiSandBox.Decision` | Single entry point for decisions | Implements `IDecisionService`; `StartEpisode` returns an `IEpisodeDecisions` session per episode, the service keeps no per-episode state. `Domain/`: internal `IDecisionMaker`, `RandomDecisionMaker`. `Application/`: the service and its session. Later: A*, Scripted; the session groups actors per brain and batches AI calls. |
| `src/AiSandBox.Statistics` | Results and comparison | Handles Simulation events (`IEventHandler<TEvent>`). `Domain/`: success rate, steps, brain comparison; thread-safe, events arrive concurrently. `Application/`: event handlers and queries. `Infrastructure/`: storage. |
| `src/AiSandBox.Integrations.AI` | AI brain (provisional) | Calls a trained model (gRPC to a model service proposed; in-process ONNX also open). How it plugs into Decision is TBD (ADR): `IDecisionMaker` is internal to Decision, so the project cannot implement it as described today. |
| `src/AiSandBox.SharedKernel` | Minimal shared kernel | `AppException` base, `ErrorCodes` constants, event bus interfaces (`IEventPublisher`, `IEventHandler<TEvent>`), basic value objects such as `Position`, the random number generator `Pcg32`. No dependencies, no context-specific types. Referenced by the contexts, Integrations.AI, Api.Dtos and Host (ADR 0003). |
| `src/AiSandBox.Api.Dtos` | Data exchanged with the UI | DTOs (for example `PositionDto`) and SignalR event models; domain value objects are never exposed to the UI. Referenced by Host and Web. |
| `src/AiSandBox.Host` | External door, composition root | MVC controllers, FluentValidation of API DTOs, SignalR hubs, DI composition (calls each context's module), the in-process event bus, Serilog + OpenTelemetry, the `IExceptionHandler` that maps errors to ProblemDetails. Accepts series requests, hosts the background worker that runs them, relays progress. References Web only to serve its static files. |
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

Host starts without a database; `GET /api/health/database` tells whether it is reachable. An environment variable `ConnectionStrings__AiSandBox` overrides the user secrets.

## Logs
Host logs to the console and to `logs/host-<date>.log` in its working directory (`src/AiSandBox.Host/logs/` with `dotnet run`; git-ignored, at most 10 files of 100 MB). Our `Debug` messages go only to the file. They are switched on without a restart: `Serilog:MinimumLevel:Override:AiSandBox` in `src/AiSandBox.Host/appsettings.json`; the committed value stays `Information`. The skill `debug-logs` describes how the agent uses it; what is logged at which level: `.claude/rules/shared.md`.

## Flow: run an episode
Exists since feature 0004; no database, no API yet.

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
Planned for feature 0007, events and statistics for 0008; details can change there.

A series never runs inside an HTTP request. The request queues it and returns a `seriesId` at once; a background worker in Host runs it; progress and results reach the UI over SignalR; the series can be cancelled.

Series state (settings, seed, completed episodes and their results) is persisted after each completed episode; steps are buffered in memory, never written one by one. After a restart the worker reruns only unfinished episodes, each with a seed derived from the series seed and the episode number. A failure in the worker marks the series `Failed` with an error code, logs the full error to the log file and notifies the UI (ADR 0003).

```mermaid
sequenceDiagram
    participant UI as Web
    participant H as Host API
    participant W as Host worker
    participant S as Simulation.Application
    participant D as Decision
    participant St as Statistics
    UI->>H: start series (N episodes, setup)
    H->>W: queue series
    H-->>UI: seriesId
    W->>S: run series (CancellationToken)
    loop each episode (in parallel, independent)
        S->>S: build world from settings and seed (Domain)
        S->>D: StartEpisode(setup)
        D-->>S: IEpisodeDecisions session
        loop each step until an end condition or cancel
            S->>D: session.DecideAsync(observations)
            D-->>S: actions
            S->>S: world.Step(actions) (Domain)
            S-)H: StepCompleted
            H-)UI: progress (SignalR)
        end
        S-)St: EpisodeCompleted
        S->>S: save all steps and seed if the save rule matches
    end
    S-)H: series finished or cancelled
    H-)UI: series result (SignalR)
    UI->>H: cancel series (seriesId)
    H->>W: cancel token
    UI->>H: query statistics
    H->>St: query
```

## Invariants (checked by the reviewer)
- A context never references another context's internals, only its `Contracts/`.
- `Domain/` does not depend on `Infrastructure/` or on external libraries (`AiSandBox.SharedKernel` is allowed).
- In `Domain/` and `Application/`: randomness only from the episode-seeded RNG, time only from an injected `TimeProvider` (no `Random.Shared`, `new Random()`, `Guid.NewGuid()`, `DateTime.Now`/`UtcNow`).
- No shared mutable state between episodes: each has its own world, RNG and decision session.

## First iteration
Grid, one actor with the Random brain looking for the exit; a series of N episodes; statistics: success rate and steps. No AI. Feature order: `specs/queue.md`.

## Open decisions
The single list is "Still open" in ADR 0003 (UI architecture, ML inference and training stack, Integrations.AI plug-in, integration protocol policy, e2e test setup, and the series, results and event bus questions of features 0007 and 0008). Episode save format, cleanup and the worker mechanism are implementation details, not ADRs.

## ADR index
Active decisions only. A superseded ADR is marked `Superseded by NNNN` in its own file and removed from this list.

| ADR | Decision |
|---|---|
| [0001](../adr/0001-agentic-development-workflow.md) | Agentic development workflow: architect skill, subagents, hooks, specs. |
| [0002](../adr/0002-modular-monolith.md) | Backend as a modular monolith of bounded contexts; series run in a background worker, episodes in parallel. |
| [0003](../adr/0003-stack-and-runtime.md) | .NET 11, Blazor WebAssembly, MVC controllers, plain handlers, FluentValidation, typed errors, Serilog + OpenTelemetry, in-process event bus, episode-level recovery, PostgreSQL with a schema per context. |
| [0004](../adr/0004-lightweight-cqrs.md) | Lightweight CQRS: application use cases are commands (through the domain) or queries (read ports straight to DTOs, bypassing the domain); same database, no read store. |
