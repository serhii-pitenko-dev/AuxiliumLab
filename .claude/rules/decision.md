---
paths:
  - "src/AiSandBox.Decision/**"
---
# Decision context

- References only `AiSandBox.Simulation` `Contracts/` and `AiSandBox.SharedKernel`.
- The single entry point for decisions: implements `IDecisionService`. No other project chooses brains.
- Non-AI brains (random, pathfinding, scripted, any algorithm written in C#) live in `Decision/Domain`. AI brains that call an external model live in `Integrations.AI`. Both implement `IDecisionMaker`, defined in `Decision/Domain` (Domain must not depend on Application). How Integrations.AI reaches it: TBD (ADR).
- `StartEpisode(setup)` returns a new `IEpisodeDecisions` session; the service keeps no per-episode state, because episodes run in parallel.
- The session assigns a brain per actor from `EpisodeSetup`, groups actors by brain and calls each brain once per step with its batch.
