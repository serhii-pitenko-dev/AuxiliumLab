# Implementation round 1: T-1 to T-3

Result: T-1 to T-3 done. The solution builds with 0 warnings, all unit tests are green (1845: Simulation 1106, Host 310, UI 406, Statistics 14, Decision 9), `check-references.ps1` passes. The code gives the steps of all 26 cases for both sides, with speed 1 and 3; no list was found wrong. Integration tests were not run, no speed was measured, nothing is committed.

## Done
- **T-1** `BrainKind.GoRight = 2`. `DecisionService` creates one decision maker per brain that occurs. `EpisodeDecisions` passes the batch on when there is one brain; otherwise it calls each brain once with its observations and restores the order. An unknown brain is refused as before (`ArgumentOutOfRangeException`).
- **T-2** In `src/AiSandBox.Decision/Domain/`: `GoRightDecisionMaker.cs` (state per actor, draw of the side), `GoRightActor.cs` (the rules), `CellMemory.cs` (memory, open cells, search), `Distances.cs`. The comment of `IDecisionMaker.Decide` now promises the order of the observations, which the session relies on.
- **T-2, tests** `tests/Shared/BrainCases.cs` reads the file of the spec, linked to `Fixtures/brain-cases.md`. New `GoRightCasesTests` (Host) and `GoRightDecisionTests` (Decision).
- **T-3** `docs/architecture/overview.md`, `.claude/rules/decision.md`. The glossary was right and is unchanged.

## Deviations and notes
- One file more than in the plan: `Distances.cs`, the result of a search.
- D-4 says that a cell is a block when one of its objects is not passable. The actor itself is not passable, so its own cell is always set to free (requirement 2). Another actor would count as a block; there is none yet.
- "Still open, and no open cell has a greater X" (rule 2) is one check: the target is among the open cells with the greatest X.
- A decision for an actor that is already on the exit gives *stay*. The engine never asks for it; only observations made by hand do.

## For the tester
- Changed existing test: `OptionsApiTests` expects `"brains":["Random","GoRight"]`. `TestData.Options` of the UI tests still has only `Random`; AC-9 needs both.
- `BrainCases.All` has the 26 cases. A `BrainCase` has `Name`, `Radius`, `ShortestPath`, `Rows`, `Up`, `Down` (each `Actions` and `Blocked`), and `State`, the ready map with actor id 1, exit 2, blocks from 3. `BrainCase.SeedOfUp` is 2, `SeedOfDown` is 1. The reader fails when a case is missed, a map is damaged or a list does not have its stated number of steps. It needs `Simulation.Contracts`; another test project has to link `BrainCases.cs` and the file of the spec, as `AiSandBox.Host.UnitTests.csproj` does.
- `GoRightCasesTests` compares steps, blocked steps, shortest path and outcome for both sides and speeds: this is AC-1.
- `GoRightDecisionTests` is only a small part of AC-6: one fixed sequence of calls with two GoRight actors and one Random, a blocked try with another actor in between, *stay* without an open cell, an unknown brain. Changing orders over many steps and a new session after an earlier one are missing.
- Not covered by new tests: AC-2 to AC-5, AC-8 to AC-10, AC-13. For AC-7 the existing `EpisodeTests.EpisodeOfAnOldSeedHasNotChanged` is the reference episode of spec 0011 (its AC-5); it is green and unchanged.
- Every decision makes up to two searches over the known cells, so AC-13 (100x100, 19,796 steps) and AC-2 (about 2.5 million episodes) can take noticeable time.

## Open questions and blockers
- None. No command was denied.
