---
paths:
  - "src/AiSandBox.Simulation/**"
---
# Simulation context

- References only `AiSandBox.SharedKernel`.
- `Contracts/`: Observation, Action, ActorId, EpisodeSetup, IDecisionService, IEpisodeDecisions, events StepCompleted and EpisodeCompleted. Other contexts depend on these; change them only when the plan says so.
- `Domain/` is one model (Grid, Cell, Actor, Exit, Enemy, rules, Episode, end conditions, IEnvironment, world builder). Do not split it into separate world and episode models.
- Actors only execute actions. Decisions come only from `IDecisionService`: `StartEpisode(setup)` returns an `IEpisodeDecisions` session; per step call `DecideAsync(observations)` on that session for all actors at once.
- A series runs its episodes in parallel with a configurable degree of parallelism; each episode owns its world, seeded RNG and decision session.
- `Application/` orchestrates a series (parallel episodes, seeds, decision sessions, events, saving) and honors the `CancellationToken`; `Domain/` holds the rules (world building, step, end conditions).
- After each step publish `StepCompleted`; at the end publish `EpisodeCompleted` (through `IEventPublisher`).
- Each episode's seed is derived from the series seed and the episode number, so an unfinished episode reruns identically after a restart.
- Series state (settings, seed, completed episodes and results) is persisted after each completed episode. No per-step database writes: steps are buffered in memory and saved only when the episode matches the save rule.
- Game outcomes (hitting a wall, losing an episode) are results. Throw only for real failures.
