---
paths:
  - "src/AiSandBox.Simulation/**"
---
# Simulation context

- References only `AiSandBox.SharedKernel`.
- `Contracts/`: `IEpisodeRunner` with `EpisodeSetup`, `IEpisodeListener`, `WorldState`, `EpisodeStep` and `EpisodeResult`; `IDecisionService` and `IEpisodeDecisions` with `DecisionSetup`, `Observation` and `ActorDecision`. Everything in them is immutable and can be written to JSON. Other contexts depend on these; change them only when the plan says so.
- `Domain/` is one model (grid objects, grid, map generation, rules, episode, end conditions). Do not split it into separate world and episode models.
- A step is one decision and its action; a turn is up to *speed* steps of the actor, and *stay* ends it. The length of an episode is limited in turns. The brain gets a new observation before every step.
- An observation must not copy the grid: a step costs the same on every grid size.
- The visible cells are calculated only when somebody reads them: a brain its observation, or a request for viewing, and then only for the steps of its answer. Never in a step, never for a whole episode.
- What an actor sees is decided in one place, `Domain/FieldOfView.cs`, for the brain and for viewing alike. Not in Host, not in the UI.
- The order of random draws (map generation, a brain) is part of what a seed means: do not change it without a reason.
- Actors only execute actions. Decisions come only from `IDecisionService`: `StartEpisode(setup)` returns an `IEpisodeDecisions` session; per step call `DecideAsync(observations)` on that session for all actors at once.
- A series runs its episodes in parallel with a configurable degree of parallelism; each episode owns its world, seeded RNG and decision session.
- `Application/` orchestrates a series (worker, commands, parallel episodes, saving) and honors the `CancellationToken`; `Domain/` holds the rules (world building, step, end conditions, every state transition and the final state of a series).
- A live run is one episode in memory, at most one at a time, outside the queue and the lock of the series; it needs no database. Saving it starts a series of one episode with the same seed. Its steps and those of a recording are viewed through the same class, in pieces.
- Presets (episode settings of a generated map) are data and stored in this context. Limits and defaults are rules and stay in code.
- Commands and the worker's choice of the next series take effect one after another under one lock. A run never takes that lock, because a command holds it while it waits for the run to end.
- A series is resumed only by the user, never by the worker. No `Cancelled` state: cancel deletes the series.
- The caller of an episode gets the initial state, every step and the result directly (`IEpisodeListener`). There are no events: the event bus comes with the first feature that needs it (ADR 0003).
- Each episode's seed is derived from the series seed and the episode number, so an unfinished episode reruns identically after a resume.
- Results are saved in batches, in one transaction with the counters; the last batch together with the new state. No per-step database writes: the steps of an episode are kept in memory only while the series can still record, and are saved with its result as a recording.
- A recording takes its place when its result joins the results that wait to be saved, under the lock of the run: the only way to never exceed the maximum.
- Saved recordings and ready maps have a format version. Whoever changes the format raises it and keeps the reading of all earlier versions; a file of each version stays in the tests. The saved JSON has its own types, never those of `Contracts/`.
- Results stay in this context. Statistics gets them through `IGetSeriesResults`, calculated by the database and read in one snapshot.
- A failed episode, a lost database and a fault of the worker are three different things (spec 0007, requirements 7 and 8); do not merge their handling.
- Game outcomes (hitting a wall, losing an episode) are results. Throw only for real failures.
