# Test report 0005-ui, round 1

Commit `58bb01f` plus uncommitted changes under `tests/`. No blocker and no major defect. All acceptance criteria with the method `test` pass, OC-1 passes. Three minor defects in production code (below).

## Coverage
Test classes: S = Simulation.UnitTests, H = Host.UnitTests, W = UI.Web.UnitTests, I = IntegrationTests (real PostgreSQL). **Bold** = new in this round.

| AC | Method | Tests or check | Result |
|---|---|---|---|
| AC-1 | one-off | OC-2: open the root address and every item of the menu; expected: the pages of the spec | for the Architect |
| AC-2 | test | W `PollerTests`; W `ExecutionsPageTests` (`StopIsSentAtOnceAndTheListReadAgain`, `LeavingThePageEndsItsReads`, **`AnswerFromBeforeACommandIsDropped`**, **`AnswerForAPageThatWasLeftIsDropped`**); **W `RecordingsPageTests.AnswerForASeriesThatWasLeftIsDropped`**; **W `SeriesFiguresPageTests.FiguresOfAPageThatWasLeftAreDropped`**; **W `RunPageTests.PlayerDoesNotMoveThePolling`** | pass |
| AC-3 | test | W `ApiReaderTests`, `MainLayoutTests.BarIsShownWhileTheServerIsUnavailable` | pass |
| AC-4 | test | **W `CommandErrorsTests`** (every code of `ErrorCodes`, an unknown code, a lost connection: from the HTTP answer through the real client to the page; one request, new read, TraceId, nothing of title, detail or exception); W `ErrorTextsTests`, `CommandSenderTests`, `PollerTests.FailureIsReportedOnceUntilASuccess` | pass |
| AC-5 | test | **W `MainLayoutTests.HistoryKeepsTheLastHundredWithoutSuccessesUntilItIsCleared`**, W `NotificationHistoryTests` | pass |
| AC-6 | test | S `LiveRunTests.PlaysTheEpisodeOfTheDerivedSeed`; H `LiveRunsApiTests.LiveRunIsStartedReadAndReplaced` | pass |
| AC-7 | test | S `LiveRunTests.OnlyAnEndedOneIsReplaced`, `StartsAtTheSameTimeCreateOne`; H `LiveRunsApiTests.RunningOneRefusesAnotherAndIsStopped`, **`RestartOfHostEndsTheLiveRunAndItsIdIsNotUsedAgain`**; W `RunPageTests.StartWithoutAnAnswerIsNotSentAgainAndTheKeptOneIsShown`, **`StartWithoutAnAnswerDoesNotLeaveTheOldOneInPlace`** | pass, see D-1 |
| AC-8 | test | S `LiveRunTests.KeptForTenMinutesAfterTheLastRead`, `TimeCountsFromTheEnd` | pass |
| AC-9 | test | S `LiveRunTests.FailureKeepsTheStepsBeforeIt`, `FailureBeforeTheInitialStateHasNoMap`; H `LiveRunsApiTests.FailureHasTheTraceIdOfTheLogAndNoText`, **`BrainThatFailsAtTheSetUpLeavesNoMap`**; W `EpisodePlayerTests.FailureBeforeTheMapIsShownWithoutAMap`, **`RunPageTests.FailureBeforeTheMapIsShownWithoutAMap`** | pass |
| AC-10 | test | **I `LiveRunTests.LiveRunEndsWhileASeriesIsHeldBackAndDoesNotChangeIt`** | pass |
| AC-11 | test | **I `LiveRunTests`**: `SavedLiveRunIsOneSeriesWhoseRecordingHasTheSameSteps` (real Random brain, more than 200 steps, all pieces and states equal; 8 saves at once give one 201 and seven 200; after a cancel again), `SeriesWithTheIdOfTheLiveRunAsItsKeyIsNeverTheAnswer`, `SaveBeforeTheWorkerIsReadyCreatesNothingAndWorksLater`; S `LiveRunTests.OnlyACompletedOneIsSaved`, `NewLiveRunDuringASaveChangesNothingInIt` | pass |
| AC-12 | test | S `LiveRunTests.StopKeepsThePlayedSteps`, `StopAfterTheLastStepIsRefusedWhenTheEpisodeHasEnded`, `StopWhileTheMapIsMadeLeavesNoMap`, `ShutdownWaitsForTheEndAndAllowsNoOtherOne`; H **`LiveRunsApiTests.LiveRunIsStoppedWhileItsMapIsMade`**, **`RestartOfHostEndsTheLiveRunAndItsIdIsNotUsedAgain`** (shutdown during a live run, no error in the log) | pass |
| AC-13 | test | S `ViewedEpisodeTests`; H **`LiveRunsApiTests.StepsOfALongLiveRunFitTogether`**, `RequestThatIsNotValidIsRejected` (also in `ResultsApiTests`); **I `RecordingViewingTests.StepsAndStatesOfALongRecordingAreThoseOfTheWalk`** | pass |
| AC-14 | test | **I `RecordingViewingTests.StepsAndStatesOfALongRecordingAreThoseOfTheWalk`** (600 steps; 0, 1, 300, 600 and others; 601 is 404); S `LiveRunTests.PlaysTheEpisodeOfTheDerivedSeed` | pass |
| AC-15 | test | S `RecordingKeeperTests` (with **`DropDuringTheEndOfALoadIsNeverLost`**, 200 rounds), `RecordingViewTests`; **I `RecordingViewingTests`**: `RecordingIsReadOnceAndNotAfterADeletionOrACancel`, `DeletionWhileTheRecordingIsReadIsNotForgotten`, `DeletionWinsAgainstManyReaders` (20 rounds), `RecordingInMemoryIsReadableWithoutTheDatabase` (container stopped) | pass |
| AC-16 | test | W `JournalTextsTests`, `JournalTests.NewestLineIsTheShownStep`, `RunPageTests.FailureIsShownAfterTheLastAppliedStep` | pass |
| AC-17 | test | **W `EpisodePlayerRandomTests.EveryWayShowsTheSameAndKeepsFewSteps`** (12 seeds, 5,000 steps, a recording and a growing live run, answers late and in any order; map, trail and journal against a calculation of the test, limits checked at every change); W `EpisodePlayerTests`, `JournalTests.NeverMoreThanAThousandLinesAreKept` | pass, see D-2 |
| AC-18 | test | W `TrailTests`, `EpisodePlayerRandomTests` (stay is a dot) | pass |
| AC-19 | test | W `EpisodePlayerTests.PlayingAsksForTheNextStepsWhenFewAreLeftAndOnlyOnce`, `WaitsForALiveRunAndPlaysItToTheEnd`, `AnswersForAPlaceThatWasLeftAreDropped`; **`EpisodePlayerRandomTests.AnswerForTheStepsBeforeAJumpIsDropped`** (the numbers of the criterion) | pass |
| AC-20 | test | W `MapViewTests.ThingsAreAtTheirCellsWithTheOriginAtTheBottomLeft`, **`LayersAreInTheOrderOfTheSpec`** | pass |
| AC-21 | one-off | OC-3: live run 30x30, 5 steps per second; pause, back, forward, *Go to step*, click in the journal, hover over cells, end, *Save*, link | for the Architect |
| AC-22 | one-off | OC-5: the measurement, as in the plan | for the Architect |
| AC-23 | manual | see below | for the user |
| AC-24 | test | W `RecordingsPageTests` | pass |
| AC-25 | test | W `StartSeriesPageTests`, `CommandSenderTests` | pass |
| AC-26 | test | **I `SeriesRequestKeyTests`**: same key, 10 rounds of 6 requests at once, 101 characters and colon, late commit and late rollback of another connection (no loss of the database, the running series goes on), a client that gives up; S `SeriesRequestKeyTests`; H `SeriesApiTests.KeyThatIsNotValidIsRejected` | pass |
| AC-27 | test | **I `PresetStorageTests`**: *Default*, list, refusals, two requests at once at 99 presets, at one name, at 2 presets (5 rounds each, both waiting for the lock), an insert of another connection, odd names; S `PresetTests`, `PresetListTests`; H `PresetsApiTests` | pass |
| AC-28 | test | W `StartSeriesPageTests` (preset, limits, no database, seeds), **`RunPageTests.WholeSeedIsSent`** | pass |
| AC-29 | test | H `OptionsApiTests`; I `SeriesRequestTests.EveryLimitIsAcceptedAndNothingOutsideIsSaved` (the validators accept the same limits) | pass |
| AC-30 | test | I `SeriesRequestTests.ListHasTheNewestFirstInPages`, `SeriesRecordingsTests.ListHasPagesWithoutBodies`, **`RecordingViewingTests.ItemsAndTotalAreFromTheSameMoment`**; W `PagingTests`, `PageThatIsGoneIsReplacedByTheLastOne` in `ExecutionsPageTests`, **`RecordingsPageTests`** and **`SeriesFiguresPageTests`** | pass |
| AC-31 | test | W `ExecutionsPageTests` | pass |
| AC-32 | test | W `SeriesFiguresPageTests` | pass |
| AC-33 | test | W `ApiClientTests`, `ExecutionsPageTests.ErrorOfTheServerIsShownUnderTheThreads` | pass |
| AC-34 | one-off | OC-4: Executions open, stop the container, wait for the bar, start it again; the bar appears and goes away without a reload | for the Architect |
| AC-35 | test | **I `LiveRunTests.EveryLineOfALiveRunHasItsId`** (`Debug` on, through Serilog, with the save); S `LiveRunTests.EveryLineHasTheIdOfItsLiveRun`, **`LinesOfAFailedAndOfAStoppedOneHaveTheirId`** | pass |
| AC-36 | one-off | OC-1 below; also permanent (TT-4): **I `OldSeriesTests.SeriesOfFeature0008KeepTheirRecordingsAndHaveNoKey`** with the fixture `schema-0008.sql` | pass |

## OC-1
In a disposable clone of `58bb01f` with a PostgreSQL container of its own, removed afterwards.

| Command | Result |
|---|---|
| `dotnet build AiSandBox.slnx --no-incremental` | 0 warnings, 0 errors |
| `pwsh -NoProfile -File engineering/check-references.ps1` | no violations, exit 0 |
| `dotnet ef migrations has-pending-model-changes`, `SimulationDbContext` and `StatisticsDbContext` | no changes, exit 0 |
| Runner on an empty database | Simulation 4, Statistics 1 applied; *Default* exists |
| Runner on a database of 0008 (made with `dotnet ef migrations script 0 Results`, 2 series, 2 recordings) | Simulation 1, Statistics 1 applied; *Default* exists; no series has a key; the checksum of the recordings is unchanged; more series without a key can be inserted |
| Runner a second time on both | 0 applied |

## Full test run
`dotnet test --solution AiSandBox.slnx`, no filter, on `58bb01f` with the final tests: exit code 0. The build before it (`--no-incremental`) had 0 warnings.

| Project | Passed | Failed | Skipped |
|---|---|---|---|
| Simulation.UnitTests | 551 | 0 | 0 |
| Decision.UnitTests | 5 | 0 | 0 |
| Statistics.UnitTests | 11 | 0 | 0 |
| Host.UnitTests | 265 | 0 | 0 |
| UI.Web.UnitTests | 259 | 0 | 0 |
| IntegrationTests | 112 | 0 | 0 |
| Total | 1,203 | 0 | 0 |

New tests with threads or timing, 5 times each: Simulation, Host and Integration without a failure. In UI.Web one case of the new `EpisodePlayerRandomTests` failed in 3 of 5 runs. The cause was the test, not the UI: a wait that is shared by several others went on in the thread pool, while the browser has one thread. The test now runs on one thread; after that all tests of UI.Web ran 14 times without a failure.

Changed test files (under `tests/`):
- New: `AiSandBox.IntegrationTests/` `LiveRunTests.cs`, `SeriesRequestKeyTests.cs`, `PresetStorageTests.cs`, `RecordingViewingTests.cs`, `TestTransaction.cs`, `Fixtures/schema-0008.sql`; `AiSandBox.UI.Web.UnitTests/` `Features/Sandbox/Player/EpisodePlayerRandomTests.cs`, `Shell/CommandErrorsTests.cs`.
- Extended: `AiSandBox.IntegrationTests/` `OldSeriesTests.cs`, `SeriesScenario.cs`; `AiSandBox.Host.UnitTests/LiveRunsApiTests.cs`; `AiSandBox.Simulation.UnitTests/` `LiveRunTests.cs`, `RecordingKeeperTests.cs`; `AiSandBox.UI.Web.UnitTests/` `MapViewTests.cs`, `RecordingsPageTests.cs`, `RunPageTests.cs`, `ExecutionsPageTests.cs`, `SeriesFiguresPageTests.cs`, `MainLayoutTests.cs`.

## Open findings from earlier rounds
None.

## New defects
All three are in production code. Each was reproduced with a temporary test that is not in the repository; no permanent test is red for them.

**D-1, minor, requirement 7 (AC-7).** After a lost answer to a live start the Run page keeps showing a live run that Host no longer has.
- Steps: the page shows a completed live run; *Run* is pressed; the start gets no answer and `GET /api/live-runs/current` then answers 204 (for example because Host was restarted).
- Expected: the page says that there is none.
- Actual: for up to 5 seconds nothing changes, *40 steps played, exit reached* stays and *Save* is active. Only the next poll, which reads the old id, says that it is gone. No second start is sent.
- Place: `RunPage.razor`, `ShowCurrent(null)` does nothing with the `live` that is shown.

**D-2, minor, requirement 11 (AC-17).** Lines of the journal can stay *not available* although the steps exist.
- Steps: play a recording of 5,000 steps until 1,000 steps are kept; pause while the read of the next steps is still running; scroll the journal down to the border of the kept steps, so that a part of the lines has to be read. The answer with the next steps comes before the one for the journal.
- Expected: all lines have their text.
- Actual (shown step 1581): *Step 606: not available* to *Step 601: not available*, the lines below are right. They stay until the user scrolls or the shown step changes, because the list is refreshed only then. Needs two answers at an unlucky moment, so it is rare.
- Place: `Journal.GetLinesAsync` looks for the kept steps before the wait; the player drops them during it.

**D-3, minor, requirements 6 and 11.** After a jump in a live run that is still running the shown step can be greater than the number of steps.
- Steps: Host has played 400 steps, the page knows of 354; *Go to step* 354; play at 50 steps per second.
- Expected: the number of steps that Host has played is at least the shown step.
- Actual: *Step 374 of 354 · waiting for Host...* while it is playing, and before *Play* the button *One step forward* is disabled although the next steps have been read. It ends with the next poll or read of steps. With the Random brain Host is ready in milliseconds, so it is hardly seen today; it matters with a slow brain.
- Place: `EpisodePlayer.JumpAsync` does not report the `total` of the steps that it reads, other than `ReadNextAsync`.

## Environment problems
None.

## Manual checks for the user
| Criterion | Steps | Expected |
|---|---|---|
| AC-23 | Start a live run (for example 30x30, 5 steps per second), watch it, step back, click in the journal. Then open a recording and do the same. | Map, trail and journal are easy to follow |

## Checks by the Architect
In a copy of `58bb01f` in the scratch folder, with its own Host (Release build) and PostgreSQL container, in the built-in browser. Pages were also looked at after each implementation part.

| Check | Steps and observed result | Result |
|---|---|---|
| OC-2 (AC-1) | Root address: Executions. The menus list Run/Recordings, Start series/Executions, Series figures; every item opened its page with its title. | pass |
| OC-3 (AC-21) | Live run 30x30, 5 steps per second: map, trail and journal followed. Pause at step 69; two steps back: 67; one forward: 68; click on a line of the journal: 55; hover over the exit: *(29,19) exit*; *Go to step* 495; played to step 504: *Turn limit reached after 200 turns, 504 steps*. *Save*: *Saved as series 12*; the link opened its recording of 504 steps. | pass |
| OC-4 (AC-34) | Executions open, container stopped: bar after 15 s. Container started again: bar gone after 5 s, without a reload; both are entries of the history. | pass |
| OC-5 (AC-22) | See below. | pass, no limit |

### Measurement OC-5
Commit `58bb01f` (production code), Release build, Edge 159 headless at 1500x950, i7-14650HX, 2026-12-23. Processor load in the minute before: 5.7% on average. One run. Recording: 100,000 steps on 100x100, 10.3 MB as JSON.

| What | Value |
|---|---|
| Open the recording (Host had it in memory from a trial) | 98 ms; in the trial, read from the database: 141 ms |
| One minute as fast as possible | 5,378 steps, 89.6 per second |
| *Go to step* 100,000 until the map is shown, 5 times | 217, 231, 233, 203, 194 ms; the slowest request of each 8 to 12 ms |
| Journal scrolled from step 100,000 to step 1, 100 places | 7.3 s with the 50 ms the script waits at each place; slowest place 104 ms; 199 reads, slowest 5 ms; no line left without text |

| Memory, MB | JavaScript heap | WebAssembly | Renderer processes, working set | Host, working set |
|---|---|---|---|---|
| Before opening | 3.3 | 98.9 | 579 | 303 (179 in the trial, before the recording was read) |
| After opening | 3.5 | 98.9 | 584 | 304 (293 in the trial) |
| After playing | 3.8 | 118.7 | 302 | 317 |
| At the end | 4.0 | 118.7 | 325 | 354 |

- The working set of the renderer processes is no measure of growth: the browser gives memory back when it likes. The WebAssembly memory only grows; it stayed below 120 MB with an episode of 100,000 steps.
- The recording costs Host about 115 MB while it is kept.
- Two starts of the script before it failed for a reason of the script (looking up the process), without numbers used here.
