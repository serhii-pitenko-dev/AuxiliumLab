---
paths:
  - "src/AiSandBox.Statistics/**"
---
# Statistics context

- References only `AiSandBox.Simulation` `Contracts/`.
- Gets data only from Simulation events (`StepCompleted`, `EpisodeCompleted`) over the in-process event bus. Never calls Simulation.
- Event handlers and aggregates are thread-safe: events from parallel episodes arrive concurrently.
- `Domain/` aggregates success rate, steps and brain comparison; `Application/` has event handlers and queries.
- The event bus is our own simple in-process implementation and is thread-safe.
- Storage: own PostgreSQL schema. Statistics views or materialized views (in `AiSandBox.Migrations`) read only this schema.
