# Implementation round 2: T-6 to T-8

Result: T-6, T-7 and T-8 done. The solution builds without warnings, all unit tests are green (1783: Simulation 1089, Host 292, UI 383, Statistics 14, Decision 5), `check-references.ps1` passes. No integration test was run, Host and a browser were not started, no speed was measured. Nothing is committed. No conflict with the spec.

## Done
- **T-6** Field *Vision radius* after *Actor speed*, with the hint `-1 to 100, -1: the whole map`; filled from the options and the preset, sent by *Run*, by the rows of *Start series* and by *Save as preset*. Texts of D-13 in one place, `SeriesTexts.GetVision`; used by `SeriesTexts.GetSettings` (card of a series and panel of the figures, label *Vision radius*) and by `LiveRunTexts.GetSettings` (`vision 5 cells`).
- **T-7**
  - Both `state` calls of `ApiClient` and `IEpisodeSource.ReadMapAsync` give `ViewedMapDto`.
  - `EpisodeMap.Visible` holds the runs (`null`: whole map). `EpisodeMap.Move` takes all moves up to a step together with the runs of that step, so there is no map with the vision of another step.
  - `EpisodePlayer` keeps the map of the initial state once it was read. When a jump has overtaken the first read, going to step 0 reads it, although the steps are kept.
  - `MapVision.razor`, order floor, things, vision, actors, trail, labels. CSS variable `--map-actor-color` of `.map` for the actor and the tint (`fill-opacity: 0.22`).
  - `PlayerView.cs` with `IsVisionShown`, owned by *Run* and *Recordings* like `PlayerPace`. The switch is in `PlayerControls`.
  - Tooltip of D-12.
- **T-8** `overview.md`, `.claude/rules/simulation.md`. The glossary was already right and is unchanged.

Files: under `src/AiSandBox.UI.Web`: `Api/`, `Features/EpisodeForms`, `Features/Sandbox/{Player,Run,Recordings}`, `Features/Series`, `wwwroot/css/app.css`; under `tests/AiSandBox.UI.Web.UnitTests`: the tests below; the two documents.

## Deviations and notes
- D-9 says that the runs of the initial state are kept. The player keeps its whole `EpisodeMap`: the same rule with one object less to combine.
- `ShownLiveRun` needed no change (done in round 1).
- `EpisodePlayerView`, `PlayerMap` and `PlayerControls` have a new required parameter `View`; `PlayerControls` also `VisionSwitched`, because the map is another component that has to be drawn again.
- While no map has been read, the switch is enabled: the radius is taken from the map. It is disabled once a map with `Visible` = `null` is shown, and keeps its value.
- The look of the tint (opacity 0.22) was not seen by anybody yet: AC-15.
- The switch is a `MudSwitch`, used as in the other places of the UI; no research was needed. No workaround.

## For the tester
- **Layer**: `path.map-vision`, at most one in the map; there is none with `Visible` = `null` or with the switch off. Its `d` has one part per run, without spaces between the parts: `M{from} {row}h{length}v1h-{length}z`, `row = height - 1 - y`, `length = to - from + 1`. Example, height 3, runs (y 0, 0 to 2) and (y 2, 1 to 1): `M0 2h3v1h-3zM1 0h1v1h-1z`. An empty list of runs would give an empty `d`.
- Other classes: `.map-floor`, `.map-block`, `.map-exit`, `.map-actor`, `.map-trail`, `.map-label`, `.map-tooltip`; the mouse is `onpointermove` on `.map-pointer` (see `MapViewTests.FixedSizeObserverFactory`).
- **Switch** in bUnit: `page.FindAll("label").Single(label => label.TextContent.Trim() == "Show vision").QuerySelector("input")`, then `ChangeAsync(false)` and `IsDisabled()`. It comes after *As fast as possible* in the page, so `Find("input[type=checkbox]")` still finds that one.
- `MapView` alone has the parameter `IsVisionShown` (true by default); `EpisodeMap.From(new ViewedMapDto(width, height, objects, visible))` makes its map.
- **`TestEpisode`**: every step and map has `Visible` now. It is not a real field of view: `TestEpisode.GetVisible(step)` is one cell that is another one after each step, also after a blocked one, so that the cells of a wrong step are noticed. `AssertShows` of `EpisodePlayerTests` and `Check` of `EpisodePlayerRandomTests` compare it, so all existing ways (playing, back over the border of the kept steps, late answers, live runs) check the vision too. An episode with real blocks and the cases of `vision-cases.md` are still to be written (AC-11); the UI test project does not link the file yet (`AiSandBox.Simulation.UnitTests.csproj` shows how).
- New tests: `EpisodePlayerTests.InitialStateIsReadWhenAJumpHasOvertakenItsFirstRead` (the case of TT-5) and `WholeMapIsVisibleAtEveryStepWhenHostSaysSo`; `MapViewTests.EveryRunOfVisibleCellsIsOneRectangle` and `TooltipNamesACellThatIsNotVisible`; `RunPageTests.VisionRadiusOfTheFormIsSentAndShown`, `SwitchTakesTheTintAwayAlsoForTheNextLiveRun` and `SwitchIsDisabledWhenTheActorSeesTheWholeMap`; `SeriesTextsTests.VisionRadiusIsInWords`.
- Changed tests: `StartSeriesPageTests` expects the radius in a saved preset; `MapViewTests` has the layer in the order; `RunPageTests` gives the sent radius back; `MapViewTests`, `TrailDrawingTests` and the fakes use `ViewedMapDto`.
- Not tested by me: the radius that *Start series* sends and a preset with another radius than the default, the texts on the card and in the panel as components (only their source, `SeriesTexts`), the switch on the page *Recordings*.

## Open questions and blockers
- None. No command was denied. Python is not installed on this computer; the edits were made with Node.
- One run of the UI tests hung because of a mistake in a new test of mine (it waited for an answer that it had not given). I ended that test process; the test is corrected.
