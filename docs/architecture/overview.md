# Architecture overview

Decision record: `docs/adr/0002-modular-monolith.md`. Terms: `glossary.md`.

## Purpose
AiSandBox runs actors in a grid world. Each actor's actions are chosen by a brain (Random, A*, Scripted, later AI). Series of episodes are run to compare brains by statistics.

## Principles
- Backend is a modular monolith. Each bounded context is one project with its own onion as folders: `Contracts/` (public), `Domain/`, `Application/`, `Infrastructure/` (internal).
- Contexts use each other only through `Contracts/` and in-process events.
- `AiSandBox.Host` is the only external door. The UI talks only to the Host API.
- UI and integrations have a simplified structure, no onion.

## Projects
| Project | Responsibility | Contents |
|---|---|---|
| `src/AiSandBox.Simulation` | World and episode loop | `Contracts/`: Observation, Action, ActorId, EpisodeSetup, IDecisionService, events StepCompleted, EpisodeCompleted. `Domain/`: Grid, Cell, Actor, Exit, Enemy, rules, Episode, end conditions, IEnvironment, world builder from SimulationSettings (one model). `Application/`: run an episode or a series; episode save rule. `Infrastructure/`: save matching episodes with all steps and the seed. |
| `src/AiSandBox.Decision` | Single entry point for decisions | Implements `IDecisionService`. `Domain/`: RandomDecisionMaker, AStarDecisionMaker, Scripted. `Application/`: DecisionService assigns a brain per actor from EpisodeSetup, groups actors per brain, batches AI calls; internal `IDecisionMaker`. |
| `src/AiSandBox.Statistics` | Results and comparison | Subscribes to Simulation events. `Domain/`: success rate, steps, brain comparison. `Application/`: event handlers and queries. `Infrastructure/`: storage. |
| `src/AiSandBox.Integrations.AI` | AI brain | Implements `IDecisionMaker`; calls a model over gRPC (Docker, later). How it plugs into Decision: TBD (ADR). |
| `src/AiSandBox.Api.Contracts` | UI-facing contracts | DTOs and SignalR event models. Referenced by Host and Web. |
| `src/AiSandBox.Host` | External door, composition root | Controllers or minimal API (TBD), SignalR hubs, DI composition. |
| `src/AiSandBox.Web` | UI | Blazor; hosting model and UI architecture TBD (ADR). |
| `contracts/` | Cross-process contracts | `.proto` files (later). |
| `tests/AiSandBox.<Context>.UnitTests` | Unit tests per context | MSTest. |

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
```mermaid
sequenceDiagram
    participant UI as Web
    participant H as Host
    participant S as Simulation.Application
    participant D as Decision (IDecisionService)
    participant St as Statistics
    UI->>H: start series (N episodes, setup)
    H->>S: run series
    loop each episode
        S->>S: build world from settings and seed
        S->>D: StartEpisode(setup)
        loop each step until an end condition
            S->>D: DecideAsync(observations)
            D-->>S: actions
            S->>S: world.Step(actions)
            S-)H: StepCompleted (Host relays to UI via SignalR)
        end
        S-)St: EpisodeCompleted
        S->>S: save all steps and seed if the save rule matches
    end
    UI->>H: query statistics
    H->>St: query
```

## Invariants (checked by the reviewer)
- A context never references another context's internals, only its `Contracts/`.
- `Domain/` does not depend on `Infrastructure/` or on external libraries.
- All randomness in logic comes from the episode-seeded RNG: no `Random.Shared`, `Guid.NewGuid()` or `DateTime.Now` in logic.

## First iteration
Grid, one actor with the Random brain looking for the exit; a series of N episodes; statistics: success rate and steps. No AI, Docker or database.

## Open decisions
See "Open" in ADR 0002: Integrations.AI plug-in, UI hosting and architecture, database, .NET version, ML inference (in-process ONNX vs Docker). Episode save format and cleanup are implementation details, not ADRs.
