# Test round 1: 0009-actor-vision

Result: every `test` criterion passes, no defects found. AC-7 is open: the measurement OC-2 is prepared, not run. AC-15 is for the user.

## Coverage
| AC | Method | Tests or check | Result |
|---|---|---|---|
| AC-1 | test | `FieldOfViewTests` (58 cases in 8 variants), `VisionTests.ObservationOfEveryReadyMapHasTheCellsOfThePicture`, `ActorMovesIntoADiagonalCellThatItDoesNotSee` | pass |
| AC-2 | test | `FieldOfViewTests`: `LinesOfSightGiveThePictures`, `EveryLayoutOfASmallGridIsSeenAsByLinesOfSight` (4x3, 12x1), `RandomMapsAreSeenAsByLinesOfSight` (200 maps 12x12); independent method in `LinesOfSight.cs` | pass |
| AC-3 | test | `VisionTests.ExitBehindABlockIsFoundInNoWayUntilItIsVisible` | pass |
| AC-4 | test | `VisionTests`: `ActorThatSeesOnlyItsCellStillKnowsTheResultOfItsStep`, `FirstReadAfterTheEpisodeHasGoneOnHasTheCellsAndObjectsOfItsStep` | pass |
| AC-5 | test | `VisionTests`: `RadiusLimitsWhatIsSeen`, `WholeMapHasAlsoTheCellsBehindBlocks`; `EpisodeSetupTests`; refusals in `LiveRunsApiTests`, `SeriesApiTests`, `PresetsApiTests`; `VisionApiTests.RadiusIsTakenByEveryStart` | pass |
| AC-6 | test | `EpisodeTests.EpisodeIsTheSameWithEveryVisionRadius` (20 seeds, radii -1, 0, 1, 5, 100) | pass |
| AC-7 | one-off, OC-2 | Program prepared, see below | not run |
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
- Program: `C:\Users\Serhii\AppData\Local\Temp\claude\s\793686117465\scratchpad\copy\measure`, Release, built with the production code of ab34eed. It does parts 1 to 3 of the plan and prints pass or fail for the limits.
- Start: `bin\Release\net11.0\AiSandBox.Simulation.UnitTests.exe` in that folder, without arguments. The name gives it access to the internal types. The processor load is not checked by the program: it has to be below 10% over one minute before the start.
- A short run (`short`, fewer steps, load not checked) ended with exit code 0. Its numbers are not a result.
- Opening is measured from the saved body in memory through the real keeper, without the database and HTTP, which are the same for both radii.
- Part 3 uses 20,000 steps or more per round; the plan gives no number for it.
- Code read for "no cells of other steps are kept": `ViewedEpisode` stores its steps with `Visible: null` and calculates the runs only for the page or the map that is asked for.

measurement prepared
