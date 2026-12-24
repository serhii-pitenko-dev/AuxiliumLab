---
paths:
  - "src/AiSandBox.Decision/**"
---
# Decision context

- References only `AiSandBox.Simulation` `Contracts/` and `AiSandBox.SharedKernel`.
- The single entry point for decisions: implements `IDecisionService`. No other project chooses brains.
- Non-AI brains (random, pathfinding, scripted, any algorithm written in C#) live in `Decision/Domain` and implement the internal `IDecisionMaker`, defined in `Decision/Domain` (Domain must not depend on Application). AI brains that call an external model are planned in `Integrations.AI`; how they plug into Decision: TBD (ADR, "Still open" in ADR 0003).
- `StartEpisode(setup)` returns a new `IEpisodeDecisions` session; the service keeps no per-episode state, because episodes run in parallel.
- `DecisionSetup` holds only actor ids, brains and the seed, never the map. The service creates one decision maker for each brain that occurs. With one brain the session passes the batch of observations on; with several it calls each brain once per step with the observations of its actors and returns the decisions in the order of the observations. A batch can hold only a part of the actors.
- Brains today: `RandomDecisionMaker` does not read what the actor sees; `GoRightDecisionMaker` (spec 0012) has one `GoRightActor` per actor with its memory of the cells (`CellMemory`), target, previous move and side. It has its own path search, because the one of Simulation is internal.
