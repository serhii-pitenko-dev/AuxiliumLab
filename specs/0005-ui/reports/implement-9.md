# Implement 9: T-14 and T-15 (part D: Recordings, Executions, Series figures), corrections of T-13

T-14, T-15 and both corrections of T-13 are done. Nothing committed. No package or project reference added; only the UI and its tests are changed. One finding outside the task, at the end.

## Checks
- Build of the solution: 0 warnings, 0 errors. Reference check (`pwsh`): passed.
- Unit tests, all passed: UI.Web 338 (300 before; run 5 times), Simulation 564, Host 288, Statistics 14, Decision 5. No integration tests: only the UI changed.
- Looked at the three pages in headless Edge at 1280, 1700 and 2560 px, with a Host and a PostgreSQL container of my own (both removed, with their files): no horizontal scrolling, no errors in the console.
- Tried in the browser:
  - Recordings: *Previous* and *Next* over two pages, Back and Forward of the browser, reload, an episode without a recording, a deletion while the recording is shown, speed and pause kept.
  - Executions: the mark and its tooltip, the text of *Stop all*.
  - Series figures: *Compare with...*, the comparison, *Refresh*, no second read within 7 seconds.
- Not tried in the browser: *Run* after *Cancel* with the kept speed, and the pages without a database. bUnit tests cover both.

## What changed
- **D-27** (`EpisodePlayer.GetWait`): the wait at a new turn is the longer of the pause and the time of a step. New case in `TurnsBeginAfterThePause`.
- **Speed and pause** (`PlayerPace.cs`): a small object that Run and Recordings each own; also for *as fast as possible*. After a time without a player the last right value counts, not a wrong one that was still in the field.
- **Recordings** (`RecordingsPage.razor`, new `RecordingPages.cs`):
  - The line of the recording is in the row of the page title, so the map loses no height. At 1280 x 720 the map of 60 x 40 has 642 x 430 px.
  - The list has no request for one recording, so the page of an episode in the address is found by halving: at most 7 reads for 1,000 recordings.
  - While the player is shown, the series and the page of the list are still polled, for the neighbours and to notice a deletion. The newest 20 series are not read then.
- **Executions**: `MudToggleGroup` with a `MudBadge` dot; one `SeriesTable` per list keeps its page and its open cards. New constants `SeriesOrigins`.
- **Series figures** (`FiguresTable.cs`, `FiguresRow.cs`): the ticks are ids, no longer rows, because the compared series can be on a page that was never shown. The reading by changed counters is gone.
- **API client**: `GetSeriesListAsync` takes a `SeriesFilterDto`; new `GetFiguresListAsync`.

## Deviations and choices
- *Previous* and *Next* are buttons, not links as in D-28: a link always adds an entry to the history of the browser. They use `NavigateTo(..., replace: true)`. *Back to recordings* is a link and adds an entry, so Back of the browser after it goes to the player.
- Every *Previous* or *Next* also reads the series and the page of the list again (two small requests), so that an answer for the recording before is never used.
- A recording that is not found in the list while its series is `Running` is not reported as deleted: Host refuses the deletion then, and new recordings can move it to another page during the search.
- `/statistics?compare=16` reads series 16 once and ticks it after the answer. When it is not `Completed`: *Series 16 is not completed, so it cannot be selected here.*
- *Refresh* is busy until a read succeeds, also while a failed one is repeated.
- With more than 10 ticked series the text ends with *at most 10 can be compared*.
- The shown list never has the mark. After a switch the mark of the other list comes with the next answer.
- The empty text of *Live runs* links to Run: *There are no saved live runs yet. Run and save one*.
- MudBlazor 9.17.0: toggle group and badge were checked in its examples and source. The dot is inside the button (`Origin.CenterRight`), because the group cuts off what is over its edge.

## Found, not changed
On a map of 20 x 15 the labels of the rows from 10 on are cut off on the left: 14 is shown as 4. The code of the labels is older than this task. Likely cause (calculated, not tried): the text inherits `letter-spacing` from the page, and inside the SVG a pixel counts as a cell, so the letters stand far apart on small maps. `letter-spacing: 0` for `.map-label` in `app.css` should be enough. **Should I fix it?**
