# Test report 0005-ui, round 3

Code as of commit `616f2fc` (HEAD `ee71221` changes only `state.md`), plus uncommitted changes under `tests/`. **Passed.** AC-3, AC-24, AC-28, AC-30 to AC-32 and AC-37 to AC-39 pass, RV-3 is fixed, OC-1 passes. No defect found. All 1,333 tests are green.

## Coverage
S = Simulation.UnitTests, H = Host.UnitTests, St = Statistics.UnitTests, W = UI.Web.UnitTests, I = IntegrationTests (real PostgreSQL). **Bold** = new or extended by me in this round.

| AC | Method | Tests or check | Result |
|---|---|---|---|
| AC-3 | test | W `ApiReaderTests` (four failures, entries of the history, a read without the database leaves the bar; **`OnlyTheDatabaseRemovesTheBarWhenBothKindsOfReadsHaveFailed`**), `MainLayoutTests.BarIsShownWhileTheServerIsUnavailable`, and on the pages `ExecutionsPageTests.ResumeDialogDoesNotRemoveTheBarOfTheDatabase`, `RecordingsPageTests.RecordingInTheMemoryOfHostDoesNotRemoveTheBarOfTheDatabase`, `RunPageTests.WithoutADatabaseTheBarStaysAndALiveRunWorks` | pass |
| AC-24 | test | W `RecordingsPageTests`: numbers, click, line, neighbours, ends, *Back to recordings* at the same page (**`NeighboursAreOpenedOverThePagesAndTheListStaysAtTheLastOne`**, now also: both buttons are active in the middle of the list), address, deletion, *no recording* | pass |
| AC-28 | test | W `StartSeriesPageTests` (`SeedFieldsSayWhatIsPossible`, `ChosenPresetFillsTheFieldsAndIsSavedUnderANewName`, `WrongFieldShowsItsErrorAndNothingIsSent`, `WithoutADatabaseTheFormStartsWithTheDefaults`, `SeedsKeepAllTheirBits`), `RunPageTests` (`SeedFieldSaysWhatIsPossible`, `WholeSeedIsSent`) | pass |
| AC-30 | test | **I `SeriesRequestTests.FiltersOfTheListHaveTheirItemsAndTotalOnEveryPage`**, I `SeriesRequestTests.ListHasTheNewestFirstInPages`, **I `OldSeriesTests.SeriesOfFeature0008KeepTheirRecordingsAndHaveNoKey`**, H `ResultsApiTests` (unknown values are 400; **an empty value counts as left out**), S `SeriesListTests`, W `PageThatIsGoneIsReplacedByTheLastOne` of the three pages with lists | pass |
| AC-31 | test | W `ExecutionsPageTests` (buttons, dialogs, switch, mark in every state, *Compare with...* only for `Completed`); which series is in which list: the integration tests of AC-30 | pass |
| AC-32 | test | W `SeriesFiguresPageTests`, `FigureTextsTests` | pass |
| AC-37 | test | S `LiveRunCancelTests`, **S `LiveRunCancelRaceTests`**, **I `LiveRunTests.CancelDuringASaveLeavesAWholeSeriesOrNone`**, H `LiveRunsApiTests.CancelledOneIsGone`, `UnknownLiveRunIsNotFound`, W `RunPageTests` (all with *Cancel*, `StopReadsTheStateAgain`, `KeptLiveRunIsShownWhenThePageOpens`) | pass |
| AC-38 | test | W `EpisodePlayerTests` (`TurnsBeginAfterThePause` for a recording and a live run, `ChangeOfThePauseCountsForTheWaitThatIsRunning`, `ChangeOfTheSpeedCountsForTheWaitThatIsRunning`, `WaitingForHostAddsNothingToThePause`), `PlayerControlsTests` | pass |
| AC-39 | test | **I `SeriesFiguresTests.PageOfFiguresHasTheCompletedSeriesWithTheFiguresOfTheComparison`**, St `ListSeriesFiguresTests`, H `ResultsApiTests` | pass |
| AC-36 | one-off | OC-1 below | pass |
| AC-1, AC-21, AC-22, AC-34 | one-off | OC-2 to OC-5 | for the Architect |
| AC-23 | manual | see below | for the user |

All other criteria count from rounds 1 and 2; their tests are green in the full run.

- **D-27 as corrected** (the longer of the pause and the time of a step): `TurnsBeginAfterThePause` with a pause of 50 ms at 10 steps per second gives 100 ms between turns.
- **Do the tests of the implementers prove their criteria?** I put 20 faults into a clone, one at a time.
  - 18 were caught. 14 of them by tests of the implementers; the one where only the last failed read decides about the bar (AC-3) only by my new test. For the 3 faults in the filters and the list of figures I ran only the integration tests, where the new tests caught them.
  - One did not compile, so it proves nothing.
  - One changed nothing that PostgreSQL shows: leaving out the check for a missing key in the filter `origin=Series`. The tests have series without a key and they still came back, so the result is the same with and without that check.

## Cancel at the same time as something else
`LiveRunCancelRaceTests`: two threads that begin together, 20 rounds each, with different small delays so that either can be first.

| With | What is checked |
|---|---|
| Stop | The cancel succeeds. The stop succeeds or finds nothing (404), never 409. One line about the end |
| Natural end | The cancel succeeds. One end, completed or stopped |
| New start | The new one is held back while it runs and completes afterwards, so it was never cancelled. The cancel succeeds or is 404. Repeated with the old one expiring at the same moment |
| Expiry | The cancel succeeds or is 404 |
| Save | Either a series that runs and has its recording, or 404 and no series. The same through HTTP on PostgreSQL |

After every round: nothing is kept, no timer is left, and a new start is accepted. Not checked like this: with *New start* the new live run holds the place, and with *Save* the timers are not looked at.

- One-off: the final version ran 30 times (600 rounds for each row and for the variant with expiry) without a failure or a hang. Both orders were met in each: the rarer one in 59 (stop), 154 (end), 128 (start), 84 (start with expiry), 135 (expiry) and 260 (save) of 600 rounds.
- The HTTP variant ran 5 more times: 60 saves refused, 40 whole.

## Lists and figures on PostgreSQL
- **Filters:** 36 series, each of the 6 states with 6 kinds of key: none, `live:<id>`, and four that only look similar (`live-3`, `LIVE:3`, `3live:`, `live3`). `origin` and `unfinished` alone and together, 7 pages each, always with the right `total`.
- **Series of 0008:** a database with the schema of 0008, migrated by the real runner. Its series are in *Series runs*, not in *Live runs*, and their figures are in the new list.
- **Figures:** 35 completed series, every fifth a saved live run, and one in each other state between them. The JSON of every row is identical to the one of `GET /api/statistics` for the same id. `take` of 0, -1, 101 and `x` and `skip` of -1 are 400. After a cancel the series is gone from the page and from `total`.

## Open findings from earlier rounds
| Finding | Check | Result |
|---|---|---|
| RV-3 | Fix taken out in a clone: only `JournalTests.LinesThatTheBrowserHasKeepTheirTextAfterARefusedRead` fails. Put back: all 9 tests of the class pass | fixed |

RV-4 is documentation and was not part of this round.

## OC-1
In a disposable clone with a PostgreSQL container of its own; both removed.

| Command | Result |
|---|---|
| `dotnet build AiSandBox.slnx --no-incremental` | 0 warnings, 0 errors |
| `pwsh -NoProfile -File engineering/check-references.ps1` | exit 0, no violations |
| `dotnet ef migrations has-pending-model-changes`, `SimulationDbContext` and `StatisticsDbContext` | no changes, exit 0 |
| Runner on an empty database | Simulation 4, Statistics 1 applied; *Default* exists |
| Runner on a database of 0008 (2 series, 2 recordings) | Simulation 1, Statistics 1 applied; *Default* exists; no series has a key; checksum of the recordings unchanged; 2 more series without a key inserted |
| Runner a second time on both | 0 applied |

## Full test run
`dotnet test --solution AiSandBox.slnx`, no filter, on the final code and tests: exit code 0, 3 min 55 s.

| Project | Passed | Failed | Skipped |
|---|---|---|---|
| Simulation.UnitTests | 570 | 0 | 0 |
| Decision.UnitTests | 5 | 0 | 0 |
| Statistics.UnitTests | 14 | 0 | 0 |
| Host.UnitTests | 289 | 0 | 0 |
| UI.Web.UnitTests | 340 | 0 | 0 |
| IntegrationTests | 115 | 0 | 0 |
| Total | 1,333 | 0 | 0 |

Changed test files (12 more tests than before): `LiveRunCancelRaceTests.cs` (new), `ResultsApiTests.cs`, `ApiReaderTests.cs`, `RecordingsPageTests.cs`, `LiveRunTests.cs` (integration), `OldSeriesTests.cs`, `SeriesFiguresTests.cs`, `SeriesRequestTests.cs`. `git diff -- src` is empty.

## New defects
None.

## Environment problems
None.

## Manual checks for the user
| Criterion | Steps | Expected |
|---|---|---|
| AC-23 | Start a live run (for example 30x30, 5 steps per second), watch it, step back, click in the journal. Then open a recording and do the same. New on this build: the pause between turns, *Cancel*, Recordings, *Compare with...* | Map, trail and journal are easy to follow |

## One-off checks of the Architect

Built-in browser, Release build of `616f2fc`, throwaway PostgreSQL, 1700 x 950 and (Recordings) 2560 x 1270. The pane was hidden and drew no frames, so CSS transitions did not run: how smooth it looks is left to AC-23.

| Check | Observed | Result |
|---|---|---|
| OC-2 | Executions (root and `/executions`), Run, Recordings and Series figures open; no errors in the console | pass |
| OC-3 | Live run 100 x 100, 10,000 turns, 45,211 steps: *Stop simulation* is shown for 0.17 s, while Host plays, then goes; *Host has played 45,211 steps, turn limit reached*. Pause, one step back and forward, click in the journal (59), *Go to step* 45,210, end, *Save* with the link to series 14. The tooltip equals the cell calculated from the mouse position at 2 places | pass |
| OC-3, *Cancel* | Page as at the beginning, settings open with their values (20 x 15, seed 12345), `GET /api/live-runs/current` answers 204 | pass |
| OC-3, pause | Recording, 10 steps per second, pause 1.5 s: turns begin 1.50 s after the last step, steps in a turn about 0.1 s apart. Changed to 0 while it plays: about 0.1 s between all steps | pass |
| OC-4 | Executions open, container stopped for 25 s: the bar appears, and goes 12 s later without a reload; the rows stay | pass |
| Recordings | List over the full width; player with one line on top; *Next* keeps the speed and the pause; Back of the browser goes to the list | pass |
| Executions | *Series runs* without the saved live run, *Live runs* only with it; *Compare with...* in the card of a completed series | pass |
| Series figures | `compare=9` ticked, comparison of 9 and 6 opens; `compare=5` (stopped): the page says that it cannot be selected | pass |
| Labels of the map | 20 x 15: rows 10 to 14 are complete (they were cut off before `616f2fc`) | pass |

### Measurement OC-5 (round 3)
Release build of `616f2fc`, headless Edge, 24 logical processors, load before it 5.4% (one minute). Recording of 100,000 steps on 100 x 100. One run, 95 s; the other values are of round 2 (`083c2af`).

| Number | Round 3 | Round 2 |
|---|---|---|
| Playing as fast as possible, 60 s | 6,424 steps, 107.1 per second | 87.9 per second |
| *Go to step* 100,000, 5 times | 141 to 152 ms | 187 to 341 ms |
| Journal, 100 places from top to bottom | 7.0 s, slowest 92 ms, no line missing | 7.6 s, no line missing |
| WebAssembly memory, before opening / at the end | 95.8 / 115.0 MB | 100.2 / 120.3 MB |
| JavaScript heap, before opening / at the end | 3.3 / 4.0 MB | - |
| Host, before opening / at the end | 265 / 333 MB | 307 / 333 MB |

The changes of the player have not made it slower. The spec sets no limit. The difference to round 2 is not explained; the load of the computer can be a part of it.
