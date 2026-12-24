# Implementation round 1: T-1 to T-5

Result: T-1 to T-5 done. The solution builds without warnings, all unit tests are green (1768: Simulation 1089, Host 292, UI 368, Statistics 14, Decision 5), `check-references.ps1` passes. No integration test was run and no migration was applied to a database; both are for the tester. Nothing is committed. No conflict with the spec: the code gives all 58 pictures in 8 variants.

## Done
- **T-1** `Domain/FieldOfView.cs`: `FindOpaqueCells`, `FindVisibleCells`, `ToRuns`. Whole numbers only, at most 100 calls inside each other. `tests/Shared/VisionCases.cs` reads the file of the spec, which the test project links to `Fixtures/vision-cases.md`; it fails when a case cannot be read. New `FieldOfViewTests`.
- **T-2** `VisionRadius` in `EpisodeSetup`, `SeriesSettings`, `LiveRunSettings`, `PresetSettings`; limits and `WholeMapVision` in `EpisodeLimits`; the validator; `World` with the opaque cells; `VisibleCells` calculates at the first read; both log lines of the start (`vision radius {VisionRadius}`).
- **T-3** `vision_radius` in both mappings, migration `20261224125707_Vision` (nullable, set to -1 or 5, then `NOT NULL`, no default). Checked only as the generated SQL script, and EF Core sees no pending model change.
- **T-4** `CellRun`, `ViewedState`, `ViewedStep.Visible`, `Recording.VisionRadius`, `FoundRecording.VisionRadius`. `ViewedEpisode` calculates the runs only for the answer, outside of its lock.
- **T-5** DTOs, `GET /api/options`, validator, mappings, both `state` endpoints.

## Notes and deviations
- `RunPage.razor` and `ShownLiveRun.cs` (T-6 files) have one line each, because the build needs `LiveRunDto.VisionRadius`. Until T-6 *Run* sends the default of the options.
- `ViewedStepDto.Visible` has the default `null`, so that the tests of the UI that build steps by hand stay as they are. `null` means the whole map, which is what these tests had.
- D-6 says the radius is read in the same query as the recording. It is in the statement that already read the seed of the series, in the same database snapshot; no additional read.
- `FieldOfView` leaves out cells beside the circle or the grid instead of scanning them as opaque: they can only hide cells that are outside too.
- `ViewedEpisode` takes the opaque cells from the initial state once, because only actors move and they are transparent. A later kind of block that moves has to change this.

## For the tester
- Existing tests changed because the spec changes their rule:
  - They read every cell, so they use radius -1: `EpisodeStateTests`, `EpisodeSetupTests.ValidReadyStateIsPlayedWithItsLayout`, `ShortestPathTests` (generated maps), `SeriesRecordingsTests.ChangesGiveTheStateAfterEveryStep`.
  - New setting or field in the expected value: `OptionsApiTests`, `PresetsApiTests`, `LiveRunsApiTests`, `SeriesApiTests`, `ResultsApiTests`, `SeriesTests`, `PresetListTests`, `EpisodeSetupTests`, `EpisodeLoggingTests`, `PresetStorageTests`, `RunPageTests`, `TestData` of the UI.
  - `state` answers `ViewedState`: `SeriesTestHost`, `LiveRunTests`, `RecordingViewTests`, `ViewedEpisodeTests`. New constructor parameter: `RecordingKeeperTests`, `InMemorySeriesStore`.
- Integration tests that were changed but **not run**: the SQL inserts in `SavedRows`, `RecordingViewingTests`, `SeriesRequestKeyTests`, `PresetStorageTests` have `vision_radius`; `MigrationRunnerTests` expects 6 migrations; `OldSeriesTests` expects one more migration each, and compares the presets without `vision_radius` and `xmin`, because the migration writes these rows, and checks that every preset has 5.
- New tests: `FieldOfViewTests`, `EpisodeStateTests.ObservationListsOnlyWhatWasVisibleAtItsStepAlsoWhenItIsReadLater`, `ViewedEpisodeTests.StepsAndStatesHaveWhatTheActorSeesAfterThem`. They are not all of TT-1 to TT-4: the independent check of AC-2, reading by several threads, equal episodes for every radius (AC-6), the fixture of the version with 0011 and the database tests are missing.
- `VisionCases.Drawn` has the 58 cases, `VisionCases.All` the 464 variants. A `VisionCase` has `Name`, `Radius`, `Rows`, `Width`, `Height`, `Actor`, `Blocks`, `Targets`, `Visible` (by Y, then X). Whether a case is a valid ready map is not in it. The type uses only `SharedKernel`; the Host and UI test projects still have to link `VisionCases.cs` and the file of the spec, as `AiSandBox.Simulation.UnitTests.csproj` does.
- No speed was measured.

## For the next implementer round (T-6 to T-8)
- Requests: `IEpisodeSettingsDto.VisionRadius` (`int?`), in `StartLiveRunDto`, `StartSeriesDto`, `SavePresetDto`. Answers: `VisionRadius` (`int`) in `LiveRunDto`, `SeriesDto`, `PresetDto`. JSON and field name in errors: `visionRadius`.
- Options: `OptionsDto.VisionRadius` (`LimitsDto` with -1, 100, 5).
- Replace `form.Options.VisionRadius.Default` in `RunPage.razor` by the value of the form. `BatchRow` and `EpisodeForm` do not send the radius yet, so Host uses 5 for series and presets.
- Vision: `CellRunDto(int Y, int From, int To)`, a struct, both ends included; `ViewedStepDto.Visible` and `ViewedMapDto.Visible` (`IReadOnlyList<CellRunDto>?`, null: whole map).
- Both `state` endpoints answer `ViewedMapDto(int Width, int Height, IReadOnlyList<MapObjectDto> Objects, IReadOnlyList<CellRunDto>? Visible)`. `ApiClient` still reads it as `MapDto` and drops `visible`; `MapDto` has not changed.

## Open questions and blockers
- None. No command was denied.
