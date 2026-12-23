# Test report 0005-ui, round 4

Code as of commit `e1177a6` (HEAD), plus one new test file. **Passed.** RV-5, RV-6 and RV-7 are fixed, AC-24 passes, all 1,340 tests are green. One new minor defect, TD-4: it needs a series with at least 42 threads, so it cannot happen on this computer (24 logical processors) or with the default of 12 threads.

## Coverage
| AC | Method | Tests or check | Result |
|---|---|---|---|
| AC-24 | test | UI.Web.UnitTests: `RecordingsPageTests` (as in round 3, plus the 4 new tests of the fixes), new `RecordingPagesTests.NeighbourIsTheRightOneWhileRecordingsAreAdded` | pass |
| AC-23 | manual | see below | for the user |

All other criteria count from rounds 1 to 3; their tests are green in the full run.

## Open findings from earlier rounds
Each fix was taken out alone in a disposable clone (the file as of `b1ddd84`), then all UI tests were run. With all fixes they pass.

| Finding | Fails without the fix | Result |
|---|---|---|
| RV-5 | `PreviousOneIsFoundWhenARecordingWasSavedSinceTheLastPoll`, `...WhenARecordingIsSavedDuringTheSearch`, `...WhenTheOpenedOneIsNoLongerInTheList`; with only the comparison of the totals taken out, the second one | fixed, see TD-4 |
| RV-6 | `AnswerAfterTheSeriesWasLeftForTheEmptyPageIsDropped` (`NullReferenceException`) | fixed |
| RV-7 | `EveryCauseOfALiveRunThatIsGoneIsNamed` | fixed |

## RV-5 with a list that changes between reads
One-off: `RecordingPages` with random lists, recordings added at random before the search and before each of its reads. The opened one is at the edge of a page, so the neighbour is on another page. Later episodes are added without a limit, earlier ones up to a limit.

Earlier ones have a limit in practice: episodes start in the order of their numbers and are saved in the order they end. So when an episode is in the list, at most *threads - 1* earlier ones can still come (by reading `SeriesRun`).

| Earlier ones that can still come | Searches | Result |
|---|---|---|
| 11 (12 threads, the default), both directions | 100,000 each | always the true neighbour |
| 23 (24 threads, the most on this computer), both directions | 100,000 each | always the true neighbour |
| 40, *Previous* | 1,000,000 | always the true neighbour |
| 40, *Next* | 1,000,000 | 774 times no neighbour found, never a wrong one |
| 41, *Previous* | 1,000,000 | 8,093 times a wrong one: TD-4 |

- Every search ended. The most reads in one search were 148, with additions before nearly every read, far more often than the real saves (about one a second).
- **New permanent test** `NeighbourIsTheRightOneWhileRecordingsAreAdded`: 1,000 fixed seeds for each direction, up to 23 earlier ones. The existing tests know only one addition and only *Previous*. It fails without the fix of RV-5, and it alone catches two other faults that I tried: the totals are compared only once, or only for *Previous*.

## OC-1 to OC-5
They count from round 3 and were not repeated. In `src`, only `RecordingPages.ReadNeighbourAsync`, `RecordingsPage.ReadChosenAsync` and one text of `ErrorTexts` have changed since then.
- **OC-1**: no project file, reference, entity or migration has changed. The implementer ran the build and the reference check again (`implement-10.md`): 0 warnings, exit 0.
- **OC-2, OC-3, OC-4**: no markup, layout, map, player or handling of the bar has changed. What has changed on Recordings is which page of the list is read; the tests above cover it.
- **OC-5**: player and journal are unchanged.

## Full test run
`dotnet test --solution AiSandBox.slnx`, no filter, alone, on the final code and tests: exit code 0, 4 min 5 s.

| Project | Passed | Failed | Skipped |
|---|---|---|---|
| Simulation.UnitTests | 570 | 0 | 0 |
| Decision.UnitTests | 5 | 0 | 0 |
| Statistics.UnitTests | 14 | 0 | 0 |
| Host.UnitTests | 289 | 0 | 0 |
| UI.Web.UnitTests | 347 | 0 | 0 |
| IntegrationTests | 115 | 0 | 0 |
| Total | 1,340 | 0 | 0 |

Changed test files: `tests/AiSandBox.UI.Web.UnitTests/Features/Sandbox/Recordings/RecordingPagesTests.cs` (new, 2 cases). `git diff -- src` is empty.

## New defects
**TD-4, minor, production code: *Previous* can still skip recordings when at least 41 earlier ones are saved around the click.**
- Location: `RecordingPages.ReadPageOfAsync`, used by `ReadNeighbourAsync`. Requirement 13 (AC-24).
- Cause: the search for the page halves the list. When the episode moves behind a page that the search has already excluded, it ends one or more pages too early. `ReadNeighbourAsync` finds an earlier recording there and takes it, without noticing that the opened one is not on that page and that the total has changed.
- Steps (temporary test on the page, in the clone): recordings 60 to 139, 80 opened. 40 to 59 are saved, *Previous* is pressed, and 19 to 39 are saved after the second read of the search.
- Expected: 79. Actual: 78.
- When it can happen: at least 20 of the 41 since the last poll (5 seconds), and the rest partly during the search. That needs at least 42 threads. *Next* is never wrong, but from 40 earlier ones (41 threads) its click can have no effect.

## Environment problems
None.

## Manual checks for the user
| Criterion | Steps | Expected |
|---|---|---|
| AC-23 | Start a live run (for example 30x30, 5 steps per second), watch it, step back, click in the journal. Then open a recording and do the same. Also the pause between turns, *Cancel*, Recordings, *Compare with...* | Map, trail and journal are easy to follow |
