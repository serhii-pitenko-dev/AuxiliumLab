# Implementation report 1: 0010-ui-improvements

## Done
- **T-1** (D-1 to D-4). `ExploredCells` belongs to `ViewedEpisode` and is null only with the radius -1. It has its own lock, which only readers take; `Append` never does. A page of steps takes one pass over the cells. `ViewedState.Explored`, `ViewedStep.NewlySeen`, the same in the DTOs, mapped in `StepMapping`.
- **T-2** (D-5 to D-7). New immutable `CellSet` (one bit per cell), used by `EpisodeMap.Explored`. `EpisodePlayer.MoveTo` adds or takes away `newlySeen` of the passed steps; step 0 uses the kept initial map with its own cells. New layer `MapExplored` between `MapFloor` and the new `MapGrid`. Switch *Show explored* next to *Show vision*, disabled with the radius -1.
- **T-3** (D-14). Flex only, in `app.css`.

## Files
- Simulation: `Domain/ExploredCells.cs` (new), `Domain/ViewedEpisode.cs`, `Contracts/ViewedState.cs`, `Contracts/ViewedStep.cs`
- Api.Dtos: `ViewedMapDto.cs`, `ViewedStepDto.cs`; Host: `Series/StepMapping.cs`
- UI, `Features/Sandbox/Player/`: new `CellSet.cs`, `MapExplored.razor`, `MapGrid.razor`; changed `EpisodeMap.cs`, `EpisodePlayer.cs`, `EpisodePlayerView.razor`, `MapFloor.razor`, `MapGeometry.cs`, `MapView.razor`, `MapVision.razor`, `PlayerControls.razor`, `PlayerMap.razor`, `PlayerView.cs`; `wwwroot/css/app.css`
- Tests: new `CellSetTests.cs`; new cases in `ViewedEpisodeTests`, `VisionPagesTests`, `MapViewTests`, `VisionApiTests`; the explored cells are also compared in `EpisodePlayerTests` and `EpisodePlayerRandomTests`; test data in `TestEpisode`, `RingEpisode`. `RunPageTests` and `TrailDrawingTests` only follow the new fields.

## Checks
- Build without errors or warnings. All unit test projects pass, the reference checker too.
- Integration tests: only `RecordingViewingTests` and `VisionTests`, 13 passed. The rest was not run.
- Journal, in headless Edge with the real `app.css` and a bare player element (not the running app): at 1652 and 2512 px, the width of the player in windows of 1700 and 2560 px without a scrollbar, the journal has 25.0%. Between 300 and 2600 px in steps of 0.37 px it breaks only below about 1148 px (18rem are a quarter of 1152 px).
- The colours were looked at in a drawing with the same layers, 30x30 and 100x100, not in the running app.
- Not measured: the time of AC-9 (OC-1).

## Deviations from the plan
- Grey is `#c8c8c8`, not `#d4d4d4`: the grid lines are `#dcdcdc` and must not change, and on `#d4d4d4` they differ by only 8 of 255. On `#c8c8c8` they can be seen.
- `ExploredCells` does not keep the cell of the actor at the last step (D-1): every step already has it.
- The 26rem of the map is not in the CSS: the journal reaches its 18rem first, when the map still has about 53rem.
- `VisionSwitched` of `PlayerControls` is now `ViewSwitched`, because both switches use it. The path of the runs moved from `MapVision` to `MapGeometry.GetRectangles`, for both layers.

## Existing tests with changed expectations
- `ResultsApiTests.StepsAndMapsOfARecordingAreReadInPieces` compares the whole JSON; `newlySeen` and `explored` were added, checked by hand.
- `VisionPagesTests.SwitchOfThePageOfRecordingsTakesOnlyTheTintAway` leaves the grey layer out of its comparison: without vision it also has the cells visible now, as requirement 7 says. The new test of both switches checks that layer.
- `MapViewTests.LayersAreInTheOrderOfTheSpec` has the floor, the grey and the grid as separate layers.

## For the architect
- No blockers, no open questions.
- `GetActorCellAfter` takes the actor of the step. That is right while an episode has one actor; with enemies (0014) `ExploredCells` has to follow the hero only.
