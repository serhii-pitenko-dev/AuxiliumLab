# Plan: 0004-simulation-engine

Spec: `spec.md` (approved 2026-12-21). Branch: `feature/0004-simulation-engine` from `main`, merged dependencies: `feature/0003-debug-logging`.

## Decisions
- D-1 **Public contract** (`AiSandBox.Simulation.Contracts`, one file per type). All types are immutable records without behavior; enums start at 1, so a forgotten value is not a valid one. "Action" is called `ActorAction` in code, because `System.Action` is imported everywhere.

  | Type | Content |
  |---|---|
  | `ActorId` | `readonly record struct (int Value)` |
  | `GridObjectKind`, `BrainKind`, `ActorAction`, `StepResult`, `EpisodeOutcome` | enums: `Block`, `Exit`, `Actor`; `Random`; `Up`, `Down`, `Left`, `Right`, `Stay`; `Moved`, `Blocked`, `Stayed`; `ExitReached`, `TurnLimitReached` |
  | `WorldState` | `int Width, int Height, IReadOnlyList<GridObjectState> Objects`; `GridObjectState`: `readonly record struct (GridObjectKind Kind, int Id, Position Position)` |
  | `EpisodeSetup` | what the caller gives: `required long Seed`; `MapSettings? Map` or `WorldState? InitialState` (exactly one); `int MaxTurns = 200`; `int ActorSpeed = 3`; `BrainKind ActorBrain = Random` |
  | `MapSettings` | `int Width = 10`, `int Height = 10`, `int BlockSharePercent = 20` |
  | `EpisodeStep` | `int Number, int Turn, ActorId ActorId, ActorAction Action, StepResult Result, IReadOnlyList<ObjectMove> Changes`; `ObjectMove`: `readonly record struct (int ObjectId, Position Position)` with the new position (the only kind of change in this feature) |
  | `EpisodeResult` | `EpisodeOutcome Outcome, int Turns, int Steps, int BlockedSteps, long Seed` |
  | `IEpisodeRunner` | `Task<EpisodeResult> RunAsync(EpisodeSetup setup, IEpisodeListener listener, CancellationToken cancellationToken)`: the one public operation |
  | `IEpisodeListener` | `ValueTask OnStartedAsync(WorldState initialState)`, `ValueTask OnStepAsync(EpisodeStep step)`. No token: the caller has its own, and a finished episode must not look cancelled to it |
  | `IDecisionService`, `IEpisodeDecisions` | `IEpisodeDecisions StartEpisode(DecisionSetup setup)`; `ValueTask<IReadOnlyList<ActorDecision>> DecideAsync(IReadOnlyList<Observation> observations, CancellationToken cancellationToken)` |
  | `DecisionSetup` | `long Seed, IReadOnlyList<ActorSetup> Actors`; `ActorSetup`: `ActorId Id, BrainKind Brain` |
  | `ActorDecision` | `readonly record struct (ActorId ActorId, ActorAction Action)` |
  | `Observation` | `ActorId ActorId, Position Position, int StepsLeftInTurn, StepResult? PreviousResult, int GridWidth, int GridHeight, IReadOnlyList<VisibleCell> VisibleCells`. The order of the cells is not promised |
  | `VisibleCell`, `VisibleObject` | `readonly record struct (Position Position, IReadOnlyList<VisibleObject> Objects)`; `readonly record struct (GridObjectKind Kind, bool Transparent, bool Passable)` |
  | `InvalidEpisodeSetupException` | `AppException`, code `ErrorCodes.InvalidEpisodeSetup`, `string Setting`: the property name (`Width`, `Height`, `BlockSharePercent`, `MaxTurns`, `ActorSpeed`, `ActorBrain`; `InitialState` for every invalid ready state; `Map` when both sources or none are given). The message names the setting, the value and the limits or the problem |
  | `InvalidDecisionException` | `AppException`, code `ErrorCodes.InvalidDecision` |

- D-2 **Callbacks, not `IAsyncEnumerable`.** The spec wants the initial state once, then steps, then one result: three kinds of output. With a listener the result is the return value, an exception of the caller passes through by itself and nothing is allocated per step for the stream. The engine awaits the listener before the next step.
- D-3 **Observation without copying the grid.** The world builds the list of all cells with everything except the actor once, together with the world (before `OnStartedAsync`); it never changes, because only the actor moves. An observation is a small read-only list over it that replaces one entry: the actor's cell (with the exit, if it is there). So a kept observation stays as it was, and a step costs the same on every grid size.
- D-4 **Cancellation.** The token goes to the brain. The engine also stops waiting for the decision itself (`Task.WaitAsync(token)` when the decision is not ready at once), so a brain that ignores the token cannot hold a cancelled episode; its late answer is dropped. After a decision the token is checked again before the action is applied. After an applied step: first the end conditions, then the token. The caller gets an `OperationCanceledException` whenever the token is cancelled and the wait or the brain ends with one; every other exception passes unchanged.
- D-5 **Order in `RunAsync`:** validate the setup (typed error, nothing logged, nothing run); start message; then, inside one try that writes exactly one end message: check the token, build the world, `StartEpisode`, `OnStartedAsync`, the loop. The step message is written right after the step is applied, before the listener gets it, so there is one per applied step also when the listener throws. End message: *finished* (with the result), *cancelled* (`OperationCanceledException` while the token is cancelled) or *failed* (type of the exception, not the exception itself). All in Simulation's `Application/`, category of the runner; Decision logs nothing.
- D-6 **The run is synchronous when the brain and the listener are** (the Random brain is): `RunAsync` then does all its work before it returns its task. Who wants parallel episodes starts them on its own threads (feature 0007). Written in the comment of `IEpisodeRunner`.
- D-7 **Map generation.** Draws from sequence 0 in this order: the actor's row, the exit's row, then a Fisher-Yates shuffle of the other cells. To keep it fast, one known path is kept: a cell outside it can take a block without a search; for a cell on it a new path is searched, and the cell is skipped when there is none. The result is the same as with a search for every cell. The order of draws is part of what a seed means: say so in a comment.
- D-8 **Random numbers.** `Pcg32(ulong state, ulong sequence)` in SharedKernel: `uint Next()`, `uint Next(uint bound)` (rejection method; bound 0 is an `ArgumentOutOfRangeException`). Simulation uses sequence 0 for the map, Decision the actor's id.
- D-9 **Decision.** `IDecisionMaker` (internal, `Domain/`) gets the batch of its actors; `RandomDecisionMaker` has one generator per actor. The session creates the decision maker from the setup and passes the batch on. Grouping by brain comes with the second brain: today it would be code that cannot run. An unknown brain is rejected by Simulation; Decision only guards itself with an `ArgumentOutOfRangeException`.
- D-10 **Not created, although `overview.md` or the rules name them for later:** `IEnvironment`, `Enemy`, `StepCompleted`, `EpisodeCompleted`, use-case folders (running an episode is the simulation loop, not a command or a query: ADR 0004), persistence.
- ADRs that apply: 0002, 0003, 0004. No new ADR.

## New packages, project references, migrations
- Packages: none (`Microsoft.Extensions.Logging.Abstractions` is part of `Microsoft.NETCore.App` in .NET 11).
- New projects, both already in the table of `engineering/check-references.ps1`: `tests/AiSandBox.Simulation.UnitTests` (references Simulation, SharedKernel), `tests/AiSandBox.Decision.UnitTests` (references Decision, SharedKernel). `InternalsVisibleTo` from each context to its test project.
- Migrations: none.

## Feasibility checks
| Check (from the spec) | How | Result |
|---|---|---|
| None | - | - |

## Integrations
| Integration | Protocol | Contract (.proto file / endpoint) |
|---|---|---|
| None | - | - |

## Implementation tasks (implementer)
| Id | Context / layer | Task | Files | Serves | Depends on |
|---|---|---|---|---|---|
| T-1 | SharedKernel | `Pcg32` (D-8), `Position` (`readonly record struct (int X, int Y)`), error codes `InvalidEpisodeSetup`, `InvalidDecision`. | `src/AiSandBox.SharedKernel/` | AC-1 | - |
| T-2 | Simulation / Contracts | Types of D-1. | `src/AiSandBox.Simulation/Contracts/` | all | T-1 |
| T-3 | Simulation / Domain | Grid objects with one base (id, position, abstract transparent and passable; `Block`, `Exit`, `Actor`); grid; path search (four directions); map generator (D-7); check of settings (limits as constants in one place) and of a ready state (requirement 10), which is copied, never kept; observation (D-3); episode: turns, steps, counters, end conditions (requirements 5 to 8). | `src/AiSandBox.Simulation/Domain/` | AC-2 to AC-13, AC-20 | T-2 |
| T-4 | Simulation / Application | `EpisodeRunner` (D-4 to D-6) with the check of the decisions (requirement 9), `Debug` messages with source-generated logging (requirement 13), registration as a singleton in `SimulationModule`. | `src/AiSandBox.Simulation/Application/`, `SimulationModule.cs` | AC-6 to AC-9, AC-12 to AC-15, AC-18 to AC-22 | T-3 |
| T-5 | Decision | `DecisionService`, session, `IDecisionMaker`, `RandomDecisionMaker` (D-9), registration as a singleton in `DecisionModule`. | `src/AiSandBox.Decision/` | AC-14, AC-17 | T-2 |
| T-6 | Tests | Both test projects, in `AiSandBox.slnx`, modelled on `AiSandBox.Host.UnitTests` (tests of these two may run in parallel). First tests: AC-1 in Simulation.UnitTests; one hand-written world played to the exit by a scripted decision service; one decision of the Random brain in Decision.UnitTests. The tester writes the rest. | `tests/`, `AiSandBox.slnx`, both context `.csproj` | AC-1, requirement 14 | T-4, T-5 |

Remove a `.gitkeep` when its folder gets a file.

## Doc tasks (Architect)
| Id | Task | Files | Serves |
|---|---|---|---|
| T-7 | Requirement 15. The approved spec 0007 moved the event bus to 0008; so the open items on the bus, statistics consistency, step buffer and recordings name 0008, the others 0007, and `simulation.md` says that events do not come before 0007. | `docs/architecture/{glossary,overview}.md`, `docs/adr/0002*.md`, `docs/adr/0003*.md`, `.claude/rules/{shared-kernel,simulation,decision,frontend,host-api}.md` | requirement 15 |

## Test tasks (tester)
Test helpers (scripted decision service, recording listener, world written as text, applying changes to a state, comparing by content) live in the test projects. Host.UnitTests sees the contracts through its reference to Host.

| Id | Kind | Covers | Notes |
|---|---|---|---|
| TT-1 | unit, Simulation | AC-1 to AC-4 | AC-1 exists (T-6): check it. The path search and the check "no free cell left where a block would keep a path" are written in the test independently of the production code. A 100x100 map takes tens of milliseconds: few seeds for it, many for small grids. |
| TT-2 | unit, Simulation | AC-5 to AC-9 | Through `IEpisodeRunner` with a scripted decision service. |
| TT-3 | unit, Simulation | AC-10, AC-11 | `[DataRow]`; check `Setting` and that neither the listener nor the decision service was called. AC-10: every limit value itself is accepted. |
| TT-4 | unit, Simulation | AC-12, AC-13, AC-15, AC-20, AC-21 | JSON with `System.Text.Json` default options. |
| TT-5 | unit, Simulation | AC-18, AC-19 | Gate a decision with a `TaskCompletionSource`; one case where the brain ignores the token. No delays. "The original exception": the same instance. |
| TT-6 | unit, Simulation | AC-22 | Own `ILogger` that collects entries; also an invalid setup writes nothing. |
| TT-7 | unit, Decision | AC-17 | Also: two actors have different sequences; the same setup gives the same actions. |
| TT-8 | in-process, Host | AC-14, AC-16 | Real registration through `HostFactory` (rule in `.claude/rules/tests.md`); episodes at the same time with `Task.Run`. AC-16: the reference is a file or literal in the test project, made once from a run and checked by eye against the rules. |

Run the unit tests of all projects 5 times and report the green runs.

## One-off checks
In a disposable clone in the scratch folder, never in the working copy.

| Id | Covers | Run by | Command or steps | Expected |
|---|---|---|---|---|
| OC-1 | AC-23 | tester | A throwaway console program in the clone, Release, that registers Simulation, Decision and Serilog from Host's `appsettings.json` (log in the scratch folder). After a warm-up a fixed list of seeds, one thread; start measuring in `OnStartedAsync` (the map and the list of cells exist by then). Variants: committed levels and `AiSandBox` at `Debug`, each for a generated 10x10 map, a ready 10x10 and a ready 100x100 world. Few enough episodes that the `Debug` file stays under 100 MB. | table: steps, time per step, allocated bytes per step (`GC.GetAllocatedBytesForCurrentThread`); bytes per step do not grow with the grid |
| OC-2 | AC-24 | tester | `dotnet build AiSandBox.slnx --no-incremental`; `pwsh -NoProfile -File engineering/check-references.ps1`; search `Domain/` and `Application/` of the contexts and SharedKernel for `System.Random`, `Random.Shared`, `new Random(`; both projects in `AiSandBox.slnx` | 0 warnings, 0 errors, no violations, no matches |

## Manual checks (user)
| Covers | Steps | Expected |
|---|---|---|
| None | - | - |

## Review focus (reviewer)
- Boundaries: only `Contracts/` and the module public; Decision uses only Simulation's `Contracts/`; `Domain/` without external libraries (no logging there).
- Nothing given to the caller or a brain can change later or be cast to something that changes the world; the ready state is copied; no static or shared mutable state between episodes.
- A step copies nothing that grows with the grid.
- Cancellation and end of an episode (D-4, D-5): no step after a cancellation, the result is kept when the last step was applied, exceptions unchanged, exactly one end message.
- Randomness: `Pcg32` against the reference, unbiased bounds, nothing depends on hash codes or the order of a dictionary.
- Generation always ends, also on 2x1 and 100x100; the shortcut of D-7 gives the same maps as a search for every cell.
- T-7 (docs) against requirement 15.

## Risks
- Changing the order of random draws later changes what old seeds give; AC-16 makes that visible.
- The contract is used by 0007, 0008 and 0009; a type that is hard to store as JSON would be costly there (AC-12 checks the round trip).
