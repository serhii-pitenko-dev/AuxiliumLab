# Implement 5: T-9 and T-10

Both tasks are done, and the fix of T-7. Nothing of T-11, nothing committed.

## What was built
- **Player** (`Features/Sandbox/Player/`): one component for a live run and a recording. `EpisodePlayer` has the logic, `IEpisodeSource` reads (`LiveRunSource`, `RecordingSource`).
- **Map:** SVG in layers (floor, blocks and exit, trail, actor, labels, pointer). A layer is drawn again only when its data changed. No JavaScript of our own. `MapGeometry` is the only place that flips Y.
- **Pages** Run and Recordings.
- **Fix of T-7:** a start of a series that is not confirmed has its own message (`ErrorTexts.UnconfirmedStart`): *Try again* is safe. The other commands keep the common text.

## Bar on the Run page without a database
A read now says whether it needs the database (`needsDatabase`, true by default). After a read that needs it has failed, only such a read removes the bar. Reads of the options, the live run and the player say nothing about the database.

Requirement 4 says that the bar goes away when a read succeeds. **I read this as: a read that can show that the database is back.** Please confirm. Two tests fail without this rule.

## Files
- New: `Features/Sandbox/Player/`; `Run/{LiveRunSource,LiveRunTexts,ShownLiveRun}.cs`; `Recordings/{RecordingSource,RecordingTexts}.cs`; `Api/{LiveRunStates,StepActions,StepResults,MapObjectKinds}.cs`
- Changed: `RunPage.razor`, `RecordingsPage.razor`, `StartSeriesPage.razor`, `EpisodeFormPage.cs`, `Api/ApiReader.cs`, `Shell/{ErrorTexts,Notifications,PollingComponent,ServerAvailability}.cs`, `app.css`
- Tests: new `Features/Sandbox/`; changed `FakeApi`, `ApiReaderTests`, `StartSeriesPageTests`, `MainLayoutTests`

## Checks
| Check | Result |
|---|---|
| `dotnet build AiSandBox.slnx --no-incremental` | 0 warnings, 0 errors |
| `check-references.ps1` | no violations |
| Unit tests | 1,032 passed (968 before): Simulation 549, Decision 5, Statistics 11, Host 261, UI.Web 206 |
| UI.Web tests, repeated | the last 15 runs in a row passed |
| Integration tests | not run: no backend code changed |

**In a headless Edge**, with my own Host (Debug build) and a throwaway PostgreSQL, all removed. No errors in the console.

| Looked at | Seen |
|---|---|
| 7x6, steps 0 to 15 and back | the drawn map was equal at all 15 steps; also after *Go to step* and a click in the journal |
| 100x100, 45,190 steps | *Go to step* about 0.65 s, with the typing of the script; four jumps in a row end at the last one; journal scrolled to step 1, no piece read twice |
| Position of the mouse | right in 5 combinations of window size and zoom |
| 2x1, 2x100, 100x2 | fit, the page does not scroll sideways |
| Save, link, recording | the recording shows the same step 9 as the live run |
| Reload, Host restarted, leaving while playing | kept run shown again; *The live run is gone*; no more reads |
| Database stopped | bar on in all 60 looks over 18 s, a live run works; the bar went away after the database was back |
| Recordings | 45 in three pages; no recording; series gone; recording damaged by SQL; delete while one is open |

**Not seen in the browser, only in unit tests:** *Stop* (Host is ready too quickly), a start refused because another one runs, a failed live run, *Delete* disabled while a series runs.

### Speed (100x100, Debug build, one run each, no measurement for the spec)
| Setting | Steps per second |
|---|---|
| 50 | 50.0 |
| As fast as possible | 90 |
| The same with the journal taken out | 142 |

The journal costs about a third at the highest speed. I left it: the spec has no limit, and it keeps up. If OC-5 looks bad, refreshing it less often at that speed is the first thing to try.

## Deviations from the plan and choices
1. **The last line of the journal** (outcome, failure) is fixed above the list. The list needs lines of equal height, and a failure has a TraceId with a button.
2. **The journal takes lines from the player** and reads only the others itself, in pieces of 100. Player and journal keep at most 1,000 steps each.
3. **A jump reads from 30 steps before its target**, not 10, so that some steps back need no read.
4. **Pointer events instead of mouse events:** mouse events have whole pixels, and at zoom 1.5 on 100x100 2 of 12 positions named the wrong cell.
5. **All blocks are one SVG path**, not one element each.
6. **One step back or forward pauses.** A run started here plays at once; a kept run after a reload and a recording wait for *Play*.
7. **On a large map the actor is larger than its cell**, so that it can be seen.

Sources: MudBlazor v9.17.0 and ASP.NET Core v11.0.1 (source), Microsoft Learn (virtualization, rendering performance), MDN (pointer events).

## Please look at
- Run: the form pushes the map down. At 1500x950 the lower part of a 100x100 map is below the window.
- Recordings at 1500 px: list, map and journal side by side. The map is small there, and so are its labels.
- 100x100: is the actor easy to find, is the trail clear?
- Playing as fast as possible: how smooth it looks (AC-23).

## Left for OC-5
Everything in the plan's section: the recording of 100,000 steps by SQL, Release build, one minute at the highest speed, five times *Go to step* 100,000, scrolling the journal, memory of the tab and of Host. My longest episode had 45,190 steps, as a live run and not as a recording. I measured no memory.

## Open questions
Only the reading of requirement 4 above.

## Fix after the look of the Architect
Done: on Run the settings collapse, and the whole map is visible without scrolling. Not committed.

**Settings**
- `MudCollapse` around preset, settings and seed. Its source (v9.17.0) always renders the content and only hides it, so values, errors and `ValidateAsync()` stay. `MudExpansionPanel` can do this too, but has a header row of its own.
- The button *Settings* is next to *Run*. The block opens on a wrong field and on a 400 with field errors.
- Two cases that you did not name:
  - After a start without an answer, or one refused because another live run is running, the block collapses when the page finds the kept one.
  - When a live run of another tab appears later by polling, the block stays as it is, because the user can be typing.

**Height of the map**
- Map and journal column are as high as the window below the title. The map takes what is left under the texts and buttons (CSS size container, no JavaScript), so it also fits when they wrap or the bar *unavailable* is shown.
- The line with the state, *Stop* and *Save* moved into the left column (`EpisodePlayerView` has a `ChildContent`). The journal starts higher.
- The minimum height of the column is 24rem. In a window lower than about 520 px the page scrolls.

**Seen in the headless Edge** (own Host and PostgreSQL, removed). Each with 100x100 and 10x10, the longest seed, with and without a database:

| Window | Map 100x100 with labels, pixels | Visible without scrolling |
|---|---|---|
| 1500x950 | 652 x 646, with the bar 612 x 607 | whole |
| 1280x800 | 501 x 496, with the bar 460 x 456 | whole |
| 1920x1080 | 783 x 776 | whole |
| 1100x700 | 282 x 279 | whole |

Also seen: collapsed after a start and after a reload; a wrong width opens it; opened by hand it stays so over 11 s of polling; the Tab key does not go into the collapsed block. The 400 is only in a unit test.

**Recordings** uses the same player. At 1500x950 the 100x100 map is whole without scrolling (444 px wide, as before). At 1280x800 the player is under the list: after scrolling to it the map is whole.

**Files:** `RunPage.razor`, `EpisodePlayerView.razor`, `PlayerMap.razor`, `MapView.razor`, `MapGeometry.cs`, `app.css`; `RunPageTests.cs` (5 new tests).

| Check | Result |
|---|---|
| `dotnet build AiSandBox.slnx --no-incremental` | 0 warnings, 0 errors |
| `check-references.ps1` | no violations |
| UI.Web tests | 211 passed, 10 runs in a row |

**Please look at:** with the settings opened by hand while a live run is shown, the map is pushed down again and the page scrolls.
