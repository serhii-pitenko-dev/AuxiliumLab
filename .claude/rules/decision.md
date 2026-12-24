---
paths:
  - "src/AiSandBox.Decision/**"
---
# Decision context

- References only `AiSandBox.Simulation` `Contracts/` and `AiSandBox.SharedKernel`.
- The single entry point for decisions: implements `IDecisionService`. No other project chooses brains.
- All brains live in `Decision/Domain` and implement the internal `IDecisionMaker`, defined in `Decision/Domain` (Domain must not depend on Application). Also the one of a trained model: `TrainedModelDecisionMaker` makes the input and draws the action; only the evaluation of the network is outside, behind `IModelEvaluator` in `Decision/Contracts`, implemented by `Integrations.AI` (ADR 0006).
- The input of a model (`Domain/ModelInput.cs`) is the same code in training (`IModelInputs`) and in play, and uses only the observation, the memory and the settings of the actor. Whoever changes it raises its version. It has its own memory, not the `CellMemory` of GoRight.
- A loaded model is shared by the episodes of a run; input, memory and random numbers never are. Whoever loads a model (the run of a series, a live run) disposes it after its last episode.
- `StartEpisode(setup)` returns a new `IEpisodeDecisions` session; the service keeps no per-episode state, because episodes run in parallel.
- `DecisionSetup` holds only actor ids, brains, the seed, the vision radius, the speed and the loaded model of the brain `TrainedModel`; never the map. The service creates one decision maker for each brain that occurs. With one brain the session passes the batch of observations on; with several it calls each brain once per step with the observations of its actors and returns the decisions in the order of the observations. A batch can hold only a part of the actors.
- Brains today: `RandomDecisionMaker` does not read what the actor sees; `GoRightDecisionMaker` (spec 0012) has one `GoRightActor` per actor with its memory of the cells (`CellMemory`), target, previous move and side. It has its own path search, because the one of Simulation is internal.
