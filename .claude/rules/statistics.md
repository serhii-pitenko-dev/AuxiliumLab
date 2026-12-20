---
paths:
  - "src/AiSandBox.Statistics/**"
---
# Statistics context

- References only `AiSandBox.Simulation` `Contracts/` and `AiSandBox.SharedKernel`.
- Gets data only from Simulation events (`StepCompleted`, `EpisodeCompleted`) over the in-process event bus: its handlers implement `IEventHandler<TEvent>` and are registered by its DI module. Never calls Simulation.
- Event handlers and aggregates are thread-safe: events from parallel episodes arrive concurrently.
- `Domain/` aggregates success rate, steps and brain comparison; `Application/` has event handlers and queries.
- The event bus is our own simple in-process implementation in Host and is thread-safe.
- Storage: own PostgreSQL schema. Statistics views or materialized views (in `AiSandBox.Migrations`) read only this schema.
