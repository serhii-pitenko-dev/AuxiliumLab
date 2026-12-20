# Architecture overview

The entry point to the architecture: keep it under 300 lines; details go to ADRs. Terms: `glossary.md`.

## Purpose
AiSandBox runs actors in a grid world. Each actor's actions are chosen by a brain (Random, A*, Scripted, later AI). Series of episodes are run to compare brains by statistics.

## Principles
- Backend is a modular monolith. Each bounded context is one project with its own onion as folders: `Contracts/` (public), `Domain/`, `Application/`, `Infrastructure/` (internal).
- Contexts use each other only through `Contracts/` and in-process events.
- `AiSandBox.Host` is the only external door. The UI talks only to the Host API.
- UI and integrations have a simplified structure, no onion.
- Episodes of a series run in parallel and independently, with a configurable degree of parallelism (ADR 0002).
- A series runs in a background worker hosted by Host, never inside an HTTP request; it can be cancelled (ADR 0002).

## Projects
| Project | Responsibility | Contents |
|---|---|---|
| `src/AiSandBox.Simulation` | World and episode loop | `Contracts/`: Observation, Action, ActorId, EpisodeSetup, IDecisionService, IEpisodeDecisions (per-episode decision session), events StepCompleted, EpisodeCompleted. `Domain/`: Grid, Cell, Actor, Exit, Enemy, rules, Episode, end conditions, IEnvironment, world builder from SimulationSettings (one model). `Application/`: run an episode or a series; episode save rule. `Infrastructure/`: save matching episodes with all steps and the seed. |
| `src/AiSandBox.Decision` | Single entry point for decisions | Implements `IDecisionService`; `StartEpisode` returns an `IEpisodeDecisions` session per episode, the service keeps no per-episode state. `Domain/`: RandomDecisionMaker, AStarDecisionMaker, Scripted. `Application/`: the episode session assigns a brain per actor from EpisodeSetup, groups actors per brain, batches AI calls; internal `IDecisionMaker`. |
| `src/AiSandBox.Statistics` | Results and comparison | Subscribes to Simulation events. `Domain/`: success rate, steps, brain comparison; thread-safe, events arrive concurrently. `Application/`: event handlers and queries. `Infrastructure/`: storage. |
| `src/AiSandBox.Integrations.AI` | AI brain | Implements `IDecisionMaker`; calls a model over gRPC (Docker, later). How it plugs into Decision: TBD (ADR). |
| `src/AiSandBox.Api.Contracts` | UI-facing contracts | DTOs and SignalR event models. Referenced by Host and Web. |
| `src/AiSandBox.Host` | External door, composition root | Controllers or minimal API (TBD), SignalR hubs, DI composition. Accepts series requests, hosts the background worker that runs them, relays progress. |
| `src/AiSandBox.Web` | UI | Blazor; hosting model and UI architecture TBD (ADR). |
| `contracts/` | Cross-process contracts | `.proto` files (later). |
| `tests/AiSandBox.<Context>.UnitTests` | Unit tests per context | MSTest. |

Non-AI brains (random, pathfinding, scripted, any algorithm written in C#) live in `Decision/Domain`. AI brains that call an external model live in `Integrations.AI`. Both implement `IDecisionMaker`.

## Dependencies
```mermaid
flowchart LR
    Web["AiSandBox.Web"] -- "HTTP + SignalR" --> Host["AiSandBox.Host"]
    Web --> ApiC["AiSandBox.Api.Contracts"]
    Host --> ApiC
    Host --> Sim["AiSandBox.Simulation"]
    Host --> Dec["AiSandBox.Decision"]
    Host --> Stat["AiSandBox.Statistics"]
    Host --> AI["AiSandBox.Integrations.AI"]
    Dec -- "Contracts only" --> Sim
    Stat -- "Contracts only" --> Sim
    AI -- "Contracts only" --> Sim
    AI -. "plug-in TBD" .-> Dec
```
Simulation and Api.Contracts reference no other project.

## Flow: run a series
A series never runs inside an HTTP request. The request queues it and returns a `seriesId` at once; a background worker in Host runs it; progress and results reach the UI over SignalR; the series can be cancelled.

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
- `Domain/` does not depend on `Infrastructure/` or on external libraries.
- All randomness in logic comes from the episode-seeded RNG: no `Random.Shared`, `new Random()`, `Guid.NewGuid()` or `DateTime.Now` in logic.
- No shared mutable state between episodes: each has its own world, RNG and decision session.

## First iteration
Grid, one actor with the Random brain looking for the exit; a series of N episodes; statistics: success rate and steps. No AI, Docker or database.

## Open decisions
See "Open" in ADR 0002: Integrations.AI plug-in, UI hosting and architecture, database, .NET version, ML inference (in-process ONNX vs Docker), background worker mechanism. Episode save format and cleanup are implementation details, not ADRs.

## ADR index
Active decisions only. A superseded ADR is marked `Superseded by NNNN` in its own file and removed from this list.

| ADR | Decision |
|---|---|
| [0001](../adr/0001-agentic-development-workflow.md) | Agentic development workflow: architect skill, subagents, hooks, specs. |
| [0002](../adr/0002-modular-monolith.md) | Backend as a modular monolith of bounded contexts; series run in a background worker, episodes in parallel. |
