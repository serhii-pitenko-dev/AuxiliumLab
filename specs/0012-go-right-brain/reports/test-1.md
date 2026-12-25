# Test round 1: 0012-go-right-brain

Result: every criterion with the method `test` passes (AC-1 to AC-10, AC-13). No defects. AC-11 is for the Architect, AC-12 for the user. One note for a decision: the test of AC-13 takes 78 s of the unit tests (see Notes).

## Coverage
| Criterion | Method | Tests or check | Result |
|---|---|---|---|
| AC-1 | test | `GoRightCasesTests.StepsOfEveryCaseAreThoseOfTheList` (speed 1 and 3; by the implementer, read and kept) | pass |
| AC-2 | test | `GoRightMapsTests.ExitIsReachedOnEveryLayoutOfASmallGrid` (5 grids), `.ExitIsReachedOnEveryGeneratedMap` | pass |
| AC-3 | test | `GoRightMapsTests.WholeMapVisionGivesTheShortestPath` | pass |
| AC-4 | test | `GoRightEpisodeTests.DecisionsAreEqualWhileTheObservationsAre` (radius 0, 1, 2, 5), `.ExitThatIsNotVisibleDoesNotChangeTheFirstAction` | pass |
| AC-5 | test | `GoRightEpisodeTests.SeedGivesTheSide` (4,952 of 10,000), `.SameSetupGivesTheSameEpisodeAlsoNextToOthers` | pass |
| AC-6 | test | `SessionWithSeveralBrainsTests.EveryActorDecidesAsItWouldAlone`; `GoRightDecisionTests` (implementer) | pass |
| AC-7 | test | `EpisodeTests.EpisodeOfAnOldSeedHasNotChanged`, file unchanged since the base commit | pass |
| AC-8 | test | Live run: `LiveRunsApiTests.ChosenBrainPlays`. Series, resume, preset: `GoRightTests.RecordingsOfASeriesHaveTheStepsOfTheCase`, `.EpisodesAfterAResumeHaveTheSameStepsAsWithoutTheStop`, `.PresetKeepsTheBrain`. Options: `OptionsApiTests`. Unknown name: existing tests with `Clever` for live run, series and preset | pass |
| AC-9 | test | `RunPageTests.ChosenBrainIsSent`, `StartSeriesPageTests.ChosenBrainOfEveryRowIsSent` (the list is opened and clicked) | pass |
| AC-10 | test | `GoRightTests.SeriesOfBothBrainsHaveTheSameConditions`, `CompareSeriesTests.GeneratedMapsAreTheSameWithEqualSettingsAndSeeds` | pass |
| AC-11 | one-off | OC-1 | for the Architect |
| AC-12 | manual | see below | for the user |
| AC-13 | test | `GoRightEpisodeTests.LongestWayNeedsMoreThanTheTurnLimit` | pass |

AC-2 is complete, with the full engine and nothing left out: 314,594 small maps with 4 radii and 2 sides are 2,516,752 runs, the number of the spec; the test checks the number of maps. The whole class (AC-2 and AC-3) takes 7.8 s in Debug, in parallel on 24 logical processors.

Check of the tests themselves, on a scratch copy that is deleted again. Each fault made tests fail:
| Deliberate fault | Failed tests |
|---|---|
| The session does not restore the order of the decisions | AC-6, the new test only |
| The previous move is shared between actors | AC-6, both classes |
| The target is not kept | AC-1 only; AC-2 stays green |
| A blocked result is ignored | AC-1, AC-2 |

## Full test run
Commit 0b7260c with the uncommitted test files below. One Debug build of the solution (0 warnings), then per project `dotnet test --project tests/<project> --no-build`, no filter; the unit test projects at the same time, the integration tests alone.

| Project | Passed | Failed | Skipped | Time | Exit code |
|---|---|---|---|---|---|
| AiSandBox.Decision.UnitTests | 10 | 0 | 0 | 1 s | 0 |
| AiSandBox.Host.UnitTests | 326 | 0 | 0 | 107 s | 0 |
| AiSandBox.Simulation.UnitTests | 1106 | 0 | 0 | 10 s | 0 |
| AiSandBox.Statistics.UnitTests | 14 | 0 | 0 | 1 s | 0 |
| AiSandBox.UI.Web.UnitTests | 409 | 0 | 0 | 22 s | 0 |
| AiSandBox.IntegrationTests | 131 | 0 | 0 | 263 s | 0 |

Unit tests: 1865 (1845 after the implementation, 20 new). `engineering/check-references.ps1` passes.

Changed test files, all under `tests/`:
- New: `AiSandBox.Host.UnitTests/GoRightMapsTests.cs`, `GoRightEpisodeTests.cs`, `GridPaths.cs` (independent path search); `AiSandBox.Decision.UnitTests/SessionWithSeveralBrainsTests.cs`; `AiSandBox.IntegrationTests/GoRightTests.cs`.
- Changed: `LiveRunsApiTests.cs`, `RunPageTests.cs`, `StartSeriesPageTests.cs`, `UiTestContext.cs` (choice of a brain), `TestData.cs` (both brains in the options), `CompareSeriesTests.cs` (`GoRight` instead of the made-up brain 99), `AiSandBox.IntegrationTests.csproj` (links `BrainCases.cs` and `brain-cases.md`).

## Open findings from earlier rounds
None.

## New defects
None.

## Notes
- **AC-13 is slow.** The test took 78 s in Debug: 19,796 steps at about 4 ms each, because every step searches the 10,000 cells up to twice. Both speeds already run at the same time. The spec sets no speed limit, so this is no defect, but preflight and the `verify-build` hook run it every time. If that is too long, the test can move to a project outside the baseline.
- **AC-4.** A hidden free cell behind a corner can become visible when it gets a block. Such pairs differ in the first observation, so they say nothing and are skipped; 241 to 288 pairs per radius remain.

## Environment problems
None. No command was denied. `aisandbox-postgres` and the containers of other projects were not touched.

## For the Architect
OC-1 (AC-11): Release Host on the Compose database; two series of 10,000 episodes with the defaults and series seed 11, first `Random`, then `GoRight`, then both again; default threads, no recordings. Read won, lost, failed, the path figure and `ended - firstStarted` from the API. Expected for GoRight: 10,000 won, 0 lost, 0 failed, path figure 1.13 to 1.16; the times are only recorded.

## Manual checks for the user
| Criterion | Steps | Expected |
|---|---|---|
| AC-12 | *Run*, 20x20, 30% blocks, default radius, brain GoRight, seeds 1, 2 and 3; play each one | The way of the actor is easy to follow and looks sensible |

## Added by the Architect
**The slow test of AC-13** is now `GoRightLongWayTests` in `AiSandBox.IntegrationTests`, with the same map and the same checks: the unit tests run after every change, and it took most of their time. It passes there (59 s); `Host.UnitTests` has 325 tests, all green. The unit tests are now 1,864, the integration tests 132.

**OC-1 (AC-11): pass.** Release Host on the Compose database, 2026-12-24 14:21 UTC, processor load over the minute before 7.5% on average, 13.0% at most. 10,000 episodes each with the defaults, series seed 11, 12 threads, no recordings:

| Series | Won | Lost | Failed | Path figure | Average steps of the won ones | Time |
|---|---|---|---|---|---|---|
| Random, first | 6,384 | 3,616 | 0 | 27.537 | 250.3 | 943 ms |
| GoRight, first | 10,000 | 0 | 0 | 1.149 | 10.5 | 664 ms |
| Random, second | 6,384 | 3,616 | 0 | 27.537 | 250.3 | 697 ms |
| GoRight, second | 10,000 | 0 | 0 | 1.149 | 10.5 | 1,136 ms |

There is no limit for the time. The runs are so short that the times of one brain differ more than those of the two brains.
