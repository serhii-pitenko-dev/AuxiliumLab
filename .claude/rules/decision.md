---
paths:
  - "src/AiSandBox.Decision/**"
---
# Decision context

- References only `AiSandBox.Simulation` `Contracts/`.
- The single entry point for decisions: implements `IDecisionService`. No other project chooses brains.
- Each brain implements the internal `IDecisionMaker` (Random, A*, Scripted in `Domain/`).
- `StartEpisode(setup)` returns a new `IEpisodeDecisions` session; the service keeps no per-episode state, because episodes run in parallel.
- The session assigns a brain per actor from `EpisodeSetup`, groups actors by brain and calls each brain once per step with its batch.
