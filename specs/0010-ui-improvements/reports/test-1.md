# Test report 1: 0010-ui-improvements

Result: every criterion with the method `test` passes, and so does OC-1. No new defects. Open for the tester: nothing. Not checked here: OC-2 to OC-5 (Architect), AC-14 (user).

## Coverage
| Criterion | Method | Tests or check | Result |
|---|---|---|---|
| AC-1 | one-off | OC-2 | pass (Architect, below) |
| AC-2 | one-off | OC-3 | pass (Architect, below) |
| AC-3 | test | `CompactFieldsTests` (new: every field of Run and Start series, range, own error, error of the server, no database, locked pace, names of all fields and buttons); `ModelChoiceTests`, `StartSeriesPageTests` | pass |
| AC-4 | test | `RunPageTests`: `PaceOfTheSettingsCountsFromTheFirstStep`, `PaceIsTheSameInTheSettingsAndAtThePlayer`, `WrongPaceStaysInItsFieldAndHindersNoRun`, `ErrorsOutsideTheSettingsDoNotHinderANewPreset`; new: `FirstTurnsOfANewLiveRunHaveTheSpeedAndThePauseOfTheSettings`, `NumbersOfBeforeAreBackAfterAsFastAsPossible`, `PaceOutsideItsLimitsChangesNeitherPlace` | pass |
| AC-5 | one-off | OC-4 | pass (Architect, below) |
| AC-6 | test | `SeriesFiguresPageTests.ComparedSeriesAreFromTheEarliestToTheLatest` (extended: each column has its own figures, also after *Refresh*); API: `CompareSeriesTests.AnswerHasTheOrderOfTheRequest` | pass |
| AC-7 | test | `ExploredCellsTests` (new); `ViewedEpisodeTests`; `VisionApiTests` (explored cells of the initial state added) | pass |
| AC-8 | test | `ExploredPagesTests` (new, 3,000 steps); `VisionPagesTests`, `EpisodePlayerTests`, `EpisodePlayerRandomTests`, `MapViewTests`; database: `RecordingViewingTests.ExploredCellsOfAnOldRecordingAreAnsweredAndItsBodyIsUnchanged` (new, versions 1 and 2) | pass |
| AC-9 | one-off | OC-1: slowest of 10 answers 187 ms | pass |
| AC-10 | test | `StartTrainingPageTests`: `EpisodesPerStageAreAppliedWhenTheFieldIsLeftOrWithEnter`, `StartAppliesTheEpisodesPerStageOrRefusesThem`; new: `EpisodesPerStageReachHiddenStagesAndTheTableIsSent`, `WrongEpisodesPerStageChangeNoStage`; `TrainingFormTests` | pass |
| AC-11 | test | `StartTrainingPageTests`: `NameFollowsTheSettingsUntilItIsChanged`, `TypedNameThatMatchesLaterIsSent`, `TakenNameIsAnErrorOfItsField`; new: `UnchangedNameFollowsEverySettingAndIsNotSent`, `ChangedNameIsKeptWhateverIsSetAndSentAsTyped`, `DefaultNameThatIsTypedBackFollowsAgainAndIsNotSent`, `ErrorOfTheServerAboutTheNameIsShownAtItsField`; `TrainingFormTests` | pass |
| AC-12 | test | `StartTrainingPageTests.RemarkSaysThatTheEpisodesAreAMinimum`, `TrainingPageTests` | pass |
| AC-13 | one-off | OC-5 | pass (Architect, below) |
| AC-14 | manual | see below | for the user |

How AC-7 is independent: in the hand-written episode the way of the actor is written by hand, the view from a cell comes from `LinesOfSight` (straight lines, no code of the engine), and the union is made in the test. In the test with a real live run, the way is read from the states that Host answers.

## Full test run
- Commit `fbd9039` plus these uncommitted files in `tests/`:
  - new: `AiSandBox.Simulation.UnitTests/ExploredCellsTests.cs`; in `AiSandBox.UI.Web.UnitTests/Features/`: `EpisodeForms/CompactFieldsTests.cs`, `Sandbox/ExploredPagesTests.cs`, `Sandbox/LongWayEpisode.cs`
  - changed: `VisionApiTests.cs`, `RecordingViewingTests.cs`, `SeriesTestHost.cs` (one method, for the counter of the views), `RunPageTests.cs`, `SeriesFiguresPageTests.cs`, `StartTrainingPageTests.cs`
- Command: `dotnet test --solution AiSandBox.slnx`, no filter. Exit code 0, 6 min 38 s.

| Project | Passed | Failed | Skipped |
|---|---|---|---|
| Simulation.UnitTests | 1237 | 0 | 0 |
| UI.Web.UnitTests | 611 | 0 | 0 |
| Host.UnitTests | 385 | 0 | 0 |
| Integrations.AI.UnitTests | 44 | 0 | 0 |
| Decision.UnitTests | 40 | 0 | 0 |
| Statistics.UnitTests | 15 | 0 | 0 |
| IntegrationTests | 159 | 0 | 0 |
| Total | 2491 | 0 | 0 |

Unit tests: 2332, baseline 2203. No regression.

- Repeated because of threads or clocks: `ExploredCellsTests` 10 times; `ExploredPagesTests`, `CompactFieldsTests`, `RunPageTests` and `StartTrainingPageTests` 3 times. All passed.
- Do the tests notice faults? Seven faults were put into a scratch copy (deleted since). Six were noticed: views calculated again, wrong direction when going back, hidden stages left out, series not sorted, pace given to the player neither by its controls nor by `RunPage`, *Show vision* ignored for the grey cells. The seventh was not: without only `pace.ApplyTo` in `RunPage.Show` all tests of Run still pass, because `PlayerControls` applies the pace too when it is first drawn.

## OC-1
AC-9: **pass**. All 10 answers took less than 1 second; the slowest took 187 ms.

- Method: temporary test class in `AiSandBox.Simulation.UnitTests`, Release, deleted afterwards. The time runs from `FindStateAfter(last)`, the first read of a fresh `ViewedEpisode` with all its steps, to the finished JSON.
- Episodes: generated map 100x100 with 1,999 blocks (20%), played by the real `EpisodeRunner`; the actor goes through all cells that it can reach except the exit. Viewed with the radius 100.
- Computer: Intel Core i7-14650HX. Processor load before the start: 4.6% on average over one minute.
- Command: `dotnet test --project tests/AiSandBox.Simulation.UnitTests -c Release --no-build --filter "ClassName~TempOc1Tests"`, exit code 0.

| Steps | Different cells | Calculated views | Read, ms (runs 1 to 5) | Read, mapping and JSON, ms (runs 1 to 5) |
|---|---|---|---|---|
| 10,000 | 6,966 | 6,966 | 165.7, 110.9, 111.3, 103.4, 100.8 | 187.1, 111.7, 112.8, 104.1, 101.4 |
| 100,000 | 7,985 | 7,985 | 101.1, 95.7, 85.2, 104.9, 87.3 | 103.1, 98.0, 85.4, 105.1, 87.6 |

- The first run also has the start of the program code (JIT) in it. Before every read the counter of the views was 0.
- Deviation: the mapping of Host and its DTOs cannot be reached from this project, so the class had an equivalent mapping of its own with the same fields, and `JsonSerializerOptions.Web`. An answer had about 85 KB. HTTP and loading the recording from the database are not in the numbers.

## Open findings from earlier rounds
None.

## New defects
None.

## Limits of the tests
- That a live run never waits for a reader is not proven by a test. The tests show right answers while steps are added; that `Append` does not take the lock of `ExploredCells` was only read in the code (review focus of the plan).
- bUnit has no CSS. "Shown only with the focus" and "always shown" are checked by the classes to which the CSS of MudBlazor 9.17 gives that meaning. What is really seen is part of OC-2 and OC-3.
- Observation, not a defect by the spec: a seed that is no number shows its error, but the field has no `aria-describedby` to it, so a screen reader learns only that the value is invalid. The other number fields that were looked at have the connection.

## Environment problems
None.

## For the Architect
- OC-2 (AC-1): Run at 1700 x 950, preset and model with names of 50 characters; positions of all fields before, with focus, with an error. Expected: two lines, nothing moves.
- OC-3 (AC-2): Start series at 1700 x 950, four rows as in the criterion; then 1000 px. Expected: one line per row, no scrolling, everything has a tooltip when cut.
- OC-4 (AC-5): player at 1700 and 2560 px. Expected: journal 23% to 27%, a cut line has its whole text as the tooltip.
- OC-5 (AC-13): every page, computed colours of all elements, also hover and focus; contrast calculated. Expected: nothing violet, *Delete* and *Cancel* red, at least 4.5 to 1.

## Manual checks for the user
- AC-14. Steps: Run, preset or 30x30, radius 5, brain GoRight; watch the episode, switch *Show explored* and *Show vision*; look at Run, Start series and New training. Expected: explored, visible and unknown cells can be told apart at a glance; the pages look good.

## One-off checks of the Architect (UI, built-in browser)
Host of the commit fbd9039 (Debug, Compose database), page 1700 x 950 unless said otherwise. The names of 50 characters came from a changed answer of the API in the browser, not from the database. Positions were read from the page (`getBoundingClientRect`), colours with `getComputedStyle`.

| Id | Covers | Steps | Observed | Result |
|---|---|---|---|---|
| OC-2 | AC-1 | Run, a preset and a model with names of 50 characters; every field focused; a wrong value in every number field that is not locked | two lines (the tops of the fields are only at y = 137 and y = 224); the range is under the focused field, errors under all fields with a wrong value; no position or width changed; no scrolling; cut names whole in the tooltip; the reason of the locked radius is there | pass |
| OC-3 | AC-2 | Start series, four rows, names of 50 characters, largest numbers (100, 100, 50, 10,000, 10, 1,000,000, 24); once with a common seed, once with -9223372036854775808 in each row; then 1000 px wide | every row has all fields at one y; right end 1381 and 1625 of 1700 px; nothing overlaps; only the long names are cut, with their tooltip; *Add a row* ends at 806 and 775 of 950 px, no scrolling. At 1000 px the fields take two lines, no horizontal scrolling, nothing overlaps | pass |
| OC-4 | AC-5 | live run 30x30, GoRight, seed 7, at 1700 and 2560 px | the journal has 25.0% of the player at both widths. At 1200 px 27 of 35 lines are cut, each has its whole text as the tooltip | pass |
| OC-5 | AC-13 | Run with and without the player, Recordings, Start series, Executions, Trainings, training 10, New training, Series figures, Not found | no element has a violet colour (hue 225 to 325 degrees). Hover and focus: no colour of the theme (`--mud-palette-*`) is violet; the violet literals of the MudBlazor style sheet belong to classes that no page uses. Every enabled *Cancel* and *Delete* is rgb(244, 67, 54). White on #0078D4: 4.53 to 1 | pass |

Remark: the icon of the browser tab (`favicon.png`, the logo of Blazor) is violet. It is not on a page, so it is not part of AC-13.
