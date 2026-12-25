# Test round 1: 0009-actor-vision

Result: every `test` criterion passes, no defects found. The measurement OC-2 (AC-7) passes. AC-15 is for the user.

## Coverage
| AC | Method | Tests or check | Result |
|---|---|---|---|
| AC-1 | test | `FieldOfViewTests` (58 cases in 8 variants), `VisionTests.ObservationOfEveryReadyMapHasTheCellsOfThePicture`, `ActorMovesIntoADiagonalCellThatItDoesNotSee` | pass |
| AC-2 | test | `FieldOfViewTests`: `LinesOfSightGiveThePictures`, `EveryLayoutOfASmallGridIsSeenAsByLinesOfSight` (4x3, 12x1), `RandomMapsAreSeenAsByLinesOfSight` (200 maps 12x12); independent method in `LinesOfSight.cs` | pass |
| AC-3 | test | `VisionTests.ExitBehindABlockIsFoundInNoWayUntilItIsVisible` | pass |
| AC-4 | test | `VisionTests`: `ActorThatSeesOnlyItsCellStillKnowsTheResultOfItsStep`, `FirstReadAfterTheEpisodeHasGoneOnHasTheCellsAndObjectsOfItsStep` | pass |
| AC-5 | test | `VisionTests`: `RadiusLimitsWhatIsSeen`, `WholeMapHasAlsoTheCellsBehindBlocks`; `EpisodeSetupTests`; refusals in `LiveRunsApiTests`, `SeriesApiTests`, `PresetsApiTests`; `VisionApiTests.RadiusIsTakenByEveryStart` | pass |
| AC-6 | test | `EpisodeTests.EpisodeIsTheSameWithEveryVisionRadius` (20 seeds, radii -1, 0, 1, 5, 100) | pass |
| AC-7 | one-off, OC-2 | Measurement, see below | pass |
| AC-8 | test | `CompareSeriesTests.GeneratedMapsAreTheSameWithEqualSettingsAndSeeds` (new radius cases) | pass |
| AC-9 | test | `LiveRunTests` (long run with radius 7, saved as a series), integration `VisionTests`: `RadiusZeroIsZeroWhenItIsReadAgain`, `SeriesFromARecordingHasTheRadiusOfItsOwnRequest`; `PresetStorageTests`; `EpisodeLoggingTests` (now with 7, not the default); `OptionsApiTests`. That options and validators use the same constants (`EpisodeLimits`) was read in the code | pass |
| AC-10 | test | `VisionApiTests`: `LiveRunHasWhatTheBrainGetsNext`, `RunsOfEveryCaseAreThoseOfThePicture`, `VisibleCellsInTheMapOfARequestChangeNothing`; integration `VisionTests.RecordingHasWhatTheBrainGotNext` | pass |
| AC-11 | test | `MapViewTests` (`CellsOfEveryCaseAreDrawnAsInThePicture`, `TooltipNamesACellThatIsNotVisible`), `VisionPagesTests` (6 tests: every way, first steps no longer kept, late answer, live run played further, switch, whole map) | pass |
| AC-12 | test | `RunPageTests.VisionRadiusOfThePresetIsSentAndAWrongOneIsNot`; `StartSeriesPageTests`: `VisionRadiusOfTheRowIsSent`, `VisionRadiusIsCheckedAgainstTheOptions`, `VisionRadiusOfThePresetFillsItsField`; `ExecutionsPageTests.CardHasTheVisionRadiusInWords`, `SeriesFiguresPageTests.PanelHasTheVisionRadiusInWords` | pass |
| AC-13 | test | `OldSeriesTests.SeriesBeforeTheVisionRadiusSawTheWholeMapAndPresetsGetTheDefault` (`schema-0011.sql`; the stopped series is also resumed) | pass |
| AC-14 | one-off, OC-1 | Live run 30x30 with defaults: play, step back, *Go to step*; then 8 or more valid cases as recordings, tinted cells read by a script at step 0 | for the Architect (`state.md` records it as passed; not checked by me) |
| AC-15 | manual | See below | for the user |
| AC-16 | test | Integration `VisionTests.EachRecordingIsViewedWithTheRadiusOfItsSeriesAlsoWithoutTheDatabase`; `RecordingViewTests`: `RecordingIsViewedWithTheVisionOfItsSeries` (also after 10 minutes, with a test clock), `DeletedRecordingIsGoneAtOnce`, `RecordingDeletedWhileItIsReadIsGone` | pass |

**Do the tests find errors?** In a scratch copy, 9 single errors were planted one at a time and restored. All 9 made tests fail: in `FieldOfView` the comparison, the sign of a slope, the circle, the rounding of negative values and the joining of runs; in the viewing the position after a step and the radius of the series; in the UI the Y flip and the step of the tint. This was done before the last changes to `EpisodeLoggingTests` and `VisionPagesTests`.

**Repeated:** `VisionTests` and `RecordingViewTests` of the engine 5 times, `VisionPagesTests` 3 times, always green.

## Full test run
Commit ab34eed plus the changed test files below. One build of `AiSandBox.slnx` (Debug, 0 warnings, 0 errors), then for each project `dotnet test --project tests/<project> --no-build`, no filter; the integration tests alone.

| Project | Passed | Failed | Skipped | Exit code |
|---|---|---|---|---|
| Simulation.UnitTests | 1106 | 0 | 0 | 0 |
| Host.UnitTests | 308 | 0 | 0 | 0 |
| UI.Web.UnitTests | 406 | 0 | 0 | 0 |
| Statistics.UnitTests | 14 | 0 | 0 | 0 |
| Decision.UnitTests | 5 | 0 | 0 | 0 |
| IntegrationTests | 126 | 0 | 0 | 0 |

1839 unit tests (1783 before this round) and 126 integration tests.

Changed under `tests/`:
- `Shared/VisionCases.cs`
- Host.UnitTests: project file, `EpisodeTests`, `PresetsApiTests`, new `VisionApiTests`
- IntegrationTests: `LiveRunTests`, `OldSeriesTests`, new `VisionTests`, new `Fixtures/schema-0011.sql`
- Simulation.UnitTests: `EpisodeLoggingTests`, `FieldOfViewTests`, `RecordingViewTests`, new `LinesOfSight`, new `VisionTests`
- Statistics.UnitTests: `CompareSeriesTests`
- UI.Web.UnitTests: project file, `MapViewTests`, `RunPageTests`, `ExecutionsPageTests`, `StartSeriesPageTests`, `SeriesFiguresPageTests`, new `DrawnVision`, `RingEpisode`, `VisionPagesTests`

`VisionPagesTests` takes about 16 s alone: AC-11 needs an episode longer than the 1000 steps that the browser keeps.

## Open findings from earlier rounds
None.

## New defects
None. The failures during the work were errors in the new tests and are corrected.

## Environment problems
None. No command was denied.

## Manual checks for the user
| AC | Steps | Expected |
|---|---|---|
| AC-15 | Start Host, open *Run*, 30x30 with the default radius, play and watch | The tint is easy to see and light enough: blocks, exit, trail and actor can be told apart in it |

## Measurement OC-2 (AC-7)
Result: **pass**. Run once on 2026-12-24, Release build, production code of ab34eed (`src/` unchanged since), exit code 0. Processor load over the minute before the start: 5.4% on average, 9.4% at most (measured by the Architect).

| Limit of AC-7 | Measured | Result |
|---|---|---|
| A step of the Random brain below 2 µs with each radius | medians 0.136 µs (-1), 0.136 µs (5), 0.121 µs (100) | pass |
| Equal allocated memory per step | 322.27 bytes with each radius | pass |
| Opening the last 100 of 100,000 steps at most 1 s longer with radius 100 than with -1 | 283.3 ms against 279.7 ms, difference of the medians 3.7 ms | pass |
| No visible cells of other steps are kept | 23,459,752 bytes kept with both radii, difference 0 (the cells of 1,000 steps need 1,223,800); code read | pass |

**Part 1**, 138,379 steps in each round, µs per step:

| Radius | Round 1 | 2 | 3 | 4 | 5 | Median |
|---|---|---|---|---|---|---|
| -1 | 0.173 | 0.112 | 0.136 | 0.160 | 0.109 | 0.136 |
| 5 | 0.134 | 0.141 | 0.134 | 0.144 | 0.136 | 0.136 |
| 100 | 0.121 | 0.123 | 0.149 | 0.116 | 0.106 | 0.121 |

**Part 2**, 100,000 steps in 10,000 turns, saved body 10,727,975 bytes, ms per opening:

| Radius | Round 1 | 2 | 3 | 4 | 5 | Median |
|---|---|---|---|---|---|---|
| 100 | 566.4 | 244.4 | 283.3 | 318.6 | 263.7 | 283.3 |
| -1 | 285.7 | 265.3 | 295.7 | 247.1 | 279.7 | 279.7 |

**Part 3**, a brain that reads all its cells, 100,000 steps in each round, no limit:

| Radius | Median per step | Allocated per step | Rounds, µs |
|---|---|---|---|
| 5 | 3.808 µs | 10,739 bytes | 4.280, 3.641, 3.808, 4.546, 3.753 |
| 20 | 12.013 µs | 15,329 bytes | 12.581, 12.013, 11.325, 11.999, 12.913 |
| 100 | 58.327 µs | 50,408 bytes | 59.733, 57.633, 58.327, 57.282, 58.902 |

Method:
- Program outside the repository, in the scratch folder of the tester. Warm-up before the rounds, the radii in turn, the same seeds for each radius.
- Part 2 opens the saved body from memory through the real keeper, without the database and HTTP, which are the same for both radii.
- Code read: `ViewedEpisode` stores its steps with `Visible: null` and calculates the runs only for the page or the map that is asked for.

## OC-2 repeated by the Architect
Another program (a short Codex session) may have run on the computer at the start of the first measurement, so that run does not count and this one does: the same program, 2026-12-24 13:46 to 13:47 UTC, processor load over the minute before 7.4% on average, 14.6% at most. Exit code 0.

| Limit of AC-7 | Measured | Result |
|---|---|---|
| Random brain below 2 µs per step | medians 0.102 µs (radius -1), 0.107 µs (5), 0.105 µs (100) | pass |
| Equal allocated memory per step | 322.27 bytes with each radius | pass |
| Opening at most 1 s longer with radius 100 than with -1 | 219.6 ms against 200.3 ms, difference 19.4 ms | pass |
| No visible cells of other steps kept | 23,459,752 bytes with both radii, difference 0 | pass |

A brain that reads all its cells (no limit), median time and memory per step: radius 5: 3.080 µs, 10,739 bytes; radius 20: 8.680 µs, 15,329 bytes; radius 100: 45.542 µs, 50,408 bytes.
