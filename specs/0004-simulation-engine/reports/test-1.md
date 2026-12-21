# Test 1: 0004-simulation-engine

Tested on `6a4582b` plus the new tests (not committed). All criteria pass. No defects found.

Unit tests: 158 cases, all green in 5 of 5 final runs, 9 to 16 s per run. No regression: the 26 tests of the baseline are green.

| Project | Before | Now | Time |
|---|---|---|---|
| Simulation.UnitTests | 4 | 123 | 1.3 to 1.8 s |
| Decision.UnitTests | 1 | 5 | 0.5 to 1.0 s |
| Host.UnitTests | 26 | 30 | 9 to 12 s |

## Coverage

| Criterion | Method | Test or check | Result |
|---|---|---|---|
| AC-1 | test | `Pcg32Tests` (from T-6, checked against the spec) | pass |
| AC-2 | test | `MapGenerationTests.ActorIsInFirstColumnAndExitInLastWithPathBetween` (7 sizes, 3 shares; 100 seeds each, 5 for 100x100; own path search) | pass |
| AC-3 | test | `MapGenerationTests`: `DefaultMapHasExactly19Blocks`, `PathThatNeedsAllCellsGetsNoBlocks`, `FewerBlocksThanTheTargetOnlyWhenNoOtherBlockKeepsThePath` | pass |
| AC-4 | test | `MapGenerationTests.RowsAndBlocksAreSpreadOverTheWholeGrid` (stricter: over the 100 seeds every row and every cell occurs) | pass |
| AC-5 | test | `EpisodeRulesTests.ActionInFreeAreaChangesThePosition` | pass |
| AC-6 | test | `EpisodeRulesTests.MoveIntoBlockOrEdgeLeavesTheActorAndUsesAStep` (4 blocks, 4 edges) | pass |
| AC-7 | test | `EpisodeRulesTests`: `TurnHasAsManyStepsAsTheSpeed`, `WithSpeedOneEveryStepIsATurn` | pass |
| AC-8 | test | `EpisodeRulesTests.StayEndsTheTurnAndItsUnusedStepsAreNotCounted` | pass |
| AC-9 | test | `EpisodeRulesTests.EnteringTheExitEndsTheEpisodeAtOnce` (also the very last allowed step) | pass |
| AC-10 | test | `EpisodeSetupTests`: `MapSettingOutsideItsLimitsIsRejected`, `EpisodeSettingOutsideItsLimitsIsRejectedForBothSources`, `BothSourcesOrNoneAreRejected`, `LimitsOfTheMapAreAccepted`, `LimitsOfTurnsAndSpeedAreAccepted`; also `DefaultsAreThoseOfTheSpec` | pass |
| AC-11 | test | `EpisodeSetupTests`: `InvalidReadyStateIsRejected` (25 cases), `ValidReadyStateIsPlayedWithItsLayout`, `ReadyStateOfTheLargestSizeIsAccepted` | pass |
| AC-12 | test | `EpisodeStateTests.InitialStateAndChangesGiveTheStateAfterEveryStep` (with JSON); `EpisodeRunnerTests` (from T-6) | pass |
| AC-13 | test | `EpisodeStateTests.EpisodeFromAStateInTheMiddleOfATurnStartsFresh` | pass |
| AC-14 | test | Host `EpisodeTests`: `SameSetupGivesTheSameEpisodeAlsoNextToOthers`, `DifferentSeedsGiveDifferentActions`, `SmallestGridsAlwaysEndWithAnOutcome` | pass |
| AC-15 | test | `EpisodeStateTests.GeneratedMapDoesNotDependOnTheBrain` | pass |
| AC-16 | test | Host `EpisodeTests.EpisodeOfAnOldSeedHasNotChanged` | pass |
| AC-17 | test | Decision `DecisionServiceTests.RandomBrainChoosesEveryActionWithEqualProbability`; TT-7 extras: `SameSetupGivesTheSameActionsAndAnotherSeedOthers`, `EveryActorHasItsOwnSequence`, `RandomBrainDoesNotLookAtTheMap` | pass |
| AC-18 | test | `EpisodeFailureTests` (7 kinds of wrong decision; exceptions of session start, brain and listener: the same instance) | pass |
| AC-19 | test | `EpisodeCancellationTests` (also a brain that ignores the token, and one that answers after the cancellation) | pass |
| AC-20 | test | `EpisodeStateTests`: `WhatWasGivenAtTheFirstStepDoesNotChangeLater`, `TwoEpisodesFromOneReadyStateDoNotInfluenceEachOther`, `EpisodeDoesNotSeeLaterChangesOfTheCallersList` | pass |
| AC-21 | test | `EpisodeStateTests`: `SessionGetsOnlyActorsBrainsAndSeed`, `ObservationListsEveryCellWithItsObjects` | pass |
| AC-22 | test | `EpisodeLoggingTests` (8 tests, own logger for the category of `EpisodeRunner`) | pass |
| AC-23 | one-off | OC-1 | pass |
| AC-24 | one-off | OC-2 | pass |

**The reference of AC-16** (seed -398, 5x4, 40%, speed 3: 13 steps to the exit, a skipped cell, all five actions, all three step results) does not come only from a run of our code. I wrote a separate JavaScript port of the rules, the generator and the draw order of D-7, with a path search for every cell, and took the text from it. As a one-off I compared 252 whole episodes (6 setups up to 30x20, 42 seeds each including both ends of the range, 27,678 steps) between the port and the engine: no difference.

## Planted wrong behaviours
38 wrong changes in a disposable clone, one at a time, all projects run each time. **All 38 were caught.** Tests that failed (*reference* is `EpisodeOfAnOldSeedHasNotChanged`):

| Wrong behaviour | Caught by |
|---|---|
| Up and down swapped | 17 cases, first `ActionInFreeAreaChangesThePosition` |
| Blocked step not in the counter; blocked step uses no step of the turn | `MoveIntoBlockOrEdge...`, `StayEndsTheTurn...`, `WithSpeedOne...`, reference |
| *Stay* does not end the turn | 41 cases, among them `StayEndsTheTurn...` |
| Exit counts only at the end of a turn | `EnteringTheExit...` and 7 more tests |
| Turn limit wins over the exit | `EnteringTheExit...`, `SmallestGrids...` |
| Token not checked after a decision | only `DecisionGivenAfterTheCancellationIsDropped` |
| Token checked before the end condition | `CancellationWithTheLastStepKeepsTheResult` |
| Brain that ignores the token is waited for; token not passed to the brain | `CancellationDuringADecisionEndsTheEpisode` |
| Token not checked before the start | `CancelledCallRunsNothing` |
| Step logged after the listener; *cancelled* logged as *failed*; step at `Information` | `EpisodeLoggingTests` |
| Two decisions, another actor's decision, an unknown action accepted | `WrongDecisionIsATypedErrorAndIsNotApplied` |
| Observation shares the actor's cell | `WhatWasGivenAtTheFirstStep...`, `InitialStateAndChanges...` and 2 more |
| Ready state not copied | only `EpisodeDoesNotSeeLaterChangesOfTheCallersList` |
| Biased bounded number | only `BoundedNumbersSkipTheRejectedOnes` |
| Map uses the brain's sequence | only the reference |
| Exit's row one short; shuffle leaves some cells | `RowsAndBlocksAreSpread...`, reference |
| Path not protected; known path not updated; stop at the first skipped cell | `FewerBlocksThanTheTarget...`, reference, other map tests |
| Random brain biased | `RandomBrainChoosesEveryAction...`, reference |
| All actors on one sequence | only `EveryActorHasItsOwnSequence` |
| Brain keeps state between episodes | only `SameSetupGivesTheSameEpisodeAlsoNextToOthers` |
| Ready state: six checks removed, one at a time (id below 1, repeated id, two in a cell, no path, actor on the exit, size) | `InvalidReadyStateIsRejected`, the matching cases |
| Limits: speed 11 accepted; 10,000 turns rejected; both sources accepted | the matching tests of `EpisodeSetupTests` |

## One-off checks
**OC-1 (AC-23).** Throwaway console program in the clone, Release, one thread, Serilog from Host's `appsettings.json`; only the file path and, for the second half, the level of `AiSandBox` were changed. The same 60 seeds, 3 rounds after a warm-up, default turns and speed. Measured from `OnStartedAsync` to the returned result.

| Levels | World | Steps per round | Time per step | Allocated per step |
|---|---|---|---|---|
| Committed | generated 10x10 | 24,942 | 118 to 168 ns | 283 B |
| Committed | ready 10x10 | 25,368 | 108 to 115 ns | 283 B |
| Committed | ready 100x100 | 29,347 | 128 to 129 ns | 283 B |
| `Debug` in the file | generated 10x10 | 24,942 | 9.1 to 9.3 us | 2,246 B |
| `Debug` in the file | ready 10x10 | 25,368 | 9.2 to 9.4 us | 2,246 B |
| `Debug` in the file | ready 100x100 | 29,347 | 9.7 to 10.3 us | 2,246 B |

- A step does not copy the grid: the memory per step is the same on 10x10 and 100x100.
- For the design of 0007: `Debug` makes a step about 80 times slower and writes about 210 bytes per step to the file (67 MB for about 319,000 steps, warm-up included).

**OC-2 (AC-24).** `dotnet build AiSandBox.slnx --no-incremental`: 0 warnings, 0 errors. `check-references.ps1`: no violations. No `System.Random`, `Random.Shared` or `new Random(` in `Domain/` and `Application/` of the contexts or in SharedKernel. Both new test projects are in `AiSandBox.slnx`.

## Findings and problems
- Open findings from earlier rounds: none.
- New defects: none.
- Environment problems: none.
- For the Architect: no checks. Manual checks for the user: none.
- Not covered by an automated test: that Decision writes no messages. It has no logger; seen in the code.
- The scratch folder and the clone are deleted.
