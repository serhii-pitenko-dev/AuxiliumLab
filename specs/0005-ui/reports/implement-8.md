# Implement 8: T-13 (part D, Run, player, seed fields, RV-3)

T-13 is done, with RV-3. One question for the Architect about short pauses, at the end. Nothing committed. No package or project reference added; Host is not changed.

## Checks
- Build of the solution: 0 warnings, 0 errors. Reference check (`pwsh`): passed.
- Unit tests, all passed: UI.Web 300 (265 before; run 5 more times without a failure), Simulation 564, Host 288, Statistics 14, Decision 5. No integration tests: only the UI changed.
- The test of RV-3 fails with the old `Journal.cs` and passes with the new one.
- Looked at in a headless browser at 1280 x 720, with a Host of my own on another port and without a database (both ended, their files deleted). Run, the pause, an invalid pause, Cancel and the seed fields are as asked; no horizontal scrolling. With a pause of 1.5 s, turns began about 1.5 s after the last step of the turn before.
- Not seen in the browser: *Stop simulation*, because Host finishes too fast; bUnit tests cover it.

## What changed
- **Cancel** (`RunPage.razor`, `ShownLiveRun.cs`; `CancelLiveRunAsync` in the API client): as in the task. A live run that is already gone is cleared without a request.
  - Outcome unknown: the page asks `current`. If Host still keeps the live run, it stays, and *Cancel* can be pressed again. If Host drops it later, the page becomes empty without the text *gone*.
  - Refused in another way (for example 500): an error message, the live run stays.
- **Stop simulation** and *Host has played 496 steps, ...*: `RunPage.razor`, `LiveRunTexts.cs`.
- **Pause between turns** (`EpisodePlayer.cs`, `PlayerControls.razor`):
  - The playing loop no longer ticks while there is nothing to show. It waits until the next step is due, and waits again when the next step, the speed or the pause changes. The wait counts from its begin.
  - The limit of the catch-up is still 0.25 s. A step that came late from Host, or whose wait was shortened, is shown at once, and the steps after it are not hurried.
  - A jump while playing begins a new wait. There is no pause before step 1.
- **Seed fields**: new `SeedField.razor`, used in all three places. The common seed says *empty: drawn at the first Run*, because the page draws it.
- **RV-3** (`Journal.cs`): after a refused read, lines are filled from the steps that the journal or the player still has.
- **Tests**: new `PlayerControlsTests`; more cases in `EpisodePlayerTests` (AC-38), `RunPageTests` (AC-37), `JournalTests`, `StartSeriesPageTests`, `ApiClientTests`. `EpisodePlayerRandomTests` also changes the pause.

## Choices to know about
- *Cancel* is visible but disabled while a start waits for its answer, so the two cannot cross.
- The pause field is disabled with *as fast as possible*, like the speed.
- The buttons can go below 0 or above 10; the field then shows the error, as the speed field does. `Min` and `Max` of MudBlazor would change a typed value silently.
- After *Cancel* the player is gone from the page, so the next live run begins with the default speed and pause. Both are kept when *Run* replaces a shown live run.
- At 1280 px *Go to step* is on a second line of the controls. At 720 px height, with the yellow bar on, the map has 272 px while the pause field shows an error.
- The check *at most N decimals* moved from `RecordingFields` to `LimitTexts`, because the pause needs it too.
- MudBlazor 9.17.0: `Step`, `Culture` and the behavior of `Min`/`Max` were checked in its documentation and source. No workaround was needed.

## Open question
**A pause shorter than the time of a step.** I followed D-27 literally: the wait between turns is the pause, and 0 plays as without one (AC-38). So at 1 step per second a pause of 0.5 s makes turns follow each other faster (0.5 s) than no pause does (1 s). If that is not wanted, the wait should be the longer of the two: a change of one line in `EpisodePlayer.GetWait`.
