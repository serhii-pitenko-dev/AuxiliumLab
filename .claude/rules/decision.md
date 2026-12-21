---
paths:
  - "src/AiSandBox.Decision/**"
---
# Decision context

- References only `AiSandBox.Simulation` `Contracts/` and `AiSandBox.SharedKernel`.
- The single entry point for decisions: implements `IDecisionService`. No other project chooses brains.
- Non-AI brains (random, pathfinding, scripted, any algorithm written in C#) live in `Decision/Domain` and implement the internal `IDecisionMaker`, defined in `Decision/Domain` (Domain must not depend on Application). AI brains that call an external model are planned in `Integrations.AI`; how they plug into Decision: TBD (ADR, "Still open" in ADR 0003).
- `StartEpisode(setup)` returns a new `IEpisodeDecisions` session; the service keeps no per-episode state, because episodes run in parallel.
- `DecisionSetup` holds only actor ids, brains and the seed, never the map. Today there is one brain: the service creates its decision maker and the session passes the batch of observations on. With the second brain the session groups actors by brain and calls each brain once per step with its batch.
