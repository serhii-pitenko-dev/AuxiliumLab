---
paths:
  - "src/AiSandBox.Simulation/**"
---
# Simulation context

- References no other project.
- `Contracts/`: Observation, Action, ActorId, EpisodeSetup, IDecisionService, events StepCompleted and EpisodeCompleted. Other contexts depend on these; change them only when the plan says so.
- `Domain/` is one model (Grid, Cell, Actor, Exit, Enemy, rules, Episode, end conditions, IEnvironment, world builder). Do not split it into separate world and episode models.
- Actors only execute actions. Decisions come only from `IDecisionService`: `StartEpisode(setup)`, then per step `DecideAsync(observations)` for all actors at once.
- After each step publish `StepCompleted`; at the end publish `EpisodeCompleted`.
- An episode that matches the save rule is saved with all steps and its seed.
