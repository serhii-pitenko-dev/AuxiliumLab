# Implement 1: T-1 to T-6

## Done
- **T-1**, `src/AiSandBox.SharedKernel/`: `Pcg32.cs`, `Position.cs`, two codes in `ErrorCodes.cs`.
- **T-2**, `src/AiSandBox.Simulation/Contracts/`: the types of D-1, one file per type.
- **T-3**, `src/AiSandBox.Simulation/Domain/`:
  - `GridObject` with `Block`, `Exit`, `Actor`; `GridSize`, `Movement` (what a move means), `PathSearch`.
  - `MapGenerator` (D-7); `EpisodeSetupValidator` (all limits, check and copy of a ready state).
  - `World` and `VisibleCells` (D-3); `Episode` (turns, steps, counters, end).
- **T-4**: `src/AiSandBox.Simulation/Application/EpisodeRunner.cs`, registration in `SimulationModule.cs`.
- **T-5**, `src/AiSandBox.Decision/`: `Domain/IDecisionMaker.cs`, `Domain/RandomDecisionMaker.cs`, `Application/DecisionService.cs`, `Application/EpisodeDecisions.cs`, registration in `DecisionModule.cs`.
- **T-6**: `tests/AiSandBox.Simulation.UnitTests` (AC-1, bound 0, one hand-written world played to the exit; helpers `ScriptedDecisionService`, `RecordingListener`) and `tests/AiSandBox.Decision.UnitTests` (one decision of the Random brain). Both are in `AiSandBox.slnx`; `InternalsVisibleTo` in both context projects. Tests of these two projects run in parallel.
- `.gitkeep` removed from Simulation `Contracts/` and `Domain/`, and from Decision `Domain/`.

## Checks
- Build: 0 warnings, 0 errors. `check-references.ps1`: no violations. Unit tests: Simulation 4 of 4, Decision 1 of 1, Host 26 of 26 (two runs).
- Throwaway program in the scratch folder (deleted), against the Debug build:

  | Checked | Result |
  |---|---|
  | 3603 generated maps, nine sizes from 2x1 to 100x100, shares 0, 20, 50, compared with a separate generator that searches a path for every cell | all equal, 454 of them with fewer blocks than the target |
  | Allocation per step with the Random brain, `Debug` off | 448 bytes on 10x10, 449 bytes on 100x100 |
  | Initial state, steps and observations kept by the caller or the brain, compared as JSON after the end | unchanged, also when the caller cleared its own object list after the start |
  | Lists in them cast to `T[]`, `List<T>` or written through `IList<T>` | not possible |
  | Cancelled before the start, during a decision (brain ignores the token; brain answers after the cancellation), from the listener | no further step, `OperationCanceledException`, end message *cancelled* |
  | Cancelled by the listener at the step into the exit | the result is returned, end message *finished* |
  | Listener throws; brain throws its own `OperationCanceledException` without a cancelled token | the exception reaches the caller, end message *failed* |
  | No, null, two, foreign and unknown decision | `InvalidDecisionException`, no step applied |

- Not checked here: limits of the settings and the invalid ready states (TT-3), the run through Host's registration (TT-8), Release numbers (OC-1).

## Deviations from the plan
- **D-1**: the parameter of `IEpisodeListener.OnStepAsync` is `episodeStep`, not `step`. Analyzer CA1716 rejects `step` in an interface (a keyword of Visual Basic) and warnings are errors. The alternative is to switch the rule off in `.editorconfig`; I did not change a rule of the repository for one name.
- **D-9**: `DecisionService.StartEpisode` creates the decision maker and gives it to the session, instead of the session creating it. With the field in the session, CA1859 demands the concrete type there. The behavior is the same.

## For the tester
- A cancellation while a decision is pending gives `TaskCanceledException` (from `Task.WaitAsync`), which derives from `OperationCanceledException`: use `Assert.Throws<OperationCanceledException>`, not `ThrowsExactly`.
- A null list of decisions is an `InvalidDecisionException`; a ready state without a list of objects is an `InvalidEpisodeSetupException` for `InitialState`.
- When several settings are wrong, the first one is reported: `MaxTurns`, `ActorSpeed`, `ActorBrain`, then the source of the world, then its own settings.

## Open questions, blockers
- None.
