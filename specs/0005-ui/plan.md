# Plan: 0005-ui

Spec: `spec.md` (approved 2026-12-23). Branch: `feature/0005-ui` from `main`, merged dependencies: none (0008 is in `main`).

Three parts, one after another: **A** backend, **B** shell, series and statistics screens, **C** live run and player. One test stage and one review at the end, for all three.

## Decisions

### Backend
- D-1 **Live run.** Simulation, `Application/LiveRuns/`: one singleton (`LiveRunKeeper`) holds at most one live run under a lock that is only held for a moment. A start runs the episode with `IEpisodeRunner` in a task of its own; its listener appends to a `ViewedEpisode` (D-2). Not a use of `SeriesCoordinator`: a live run needs neither its lock nor the database.
  - The seed of the episode: `EpisodeSeed.Derive(given, 1)`. The start checks the settings with the rules of the domain before it answers.
  - The end is decided once, from how `RunAsync` ended: result -> `Completed`; cancelled by us -> `Stopped`; anything else -> `Failed` with the code of the `AppException` or `Unexpected`, the last applied step + 1, and the TraceId.
  - Stop: requests the cancellation, waits for that end, then answers: `Stopped` -> done, otherwise `LiveRunStateException` (409). `EpisodeRunner` already returns the result when the last step was applied, so nothing changes there.
  - TraceId: `Activity.Current?.TraceId` of the start request, which flows into the task (verified for the spec). The same one is in the `Error` line. Every line is inside a log scope with the live run id, like the scope of a series episode.
  - Shutdown: a hosted service of Host calls the public `ILiveRunShutdown`, which cancels and waits.
- D-2 **`ViewedEpisode`** (`Domain/`): initial state plus steps for viewing, one writer and many readers. For every appended step it notes the cell of the actor before it and the old position of every moved object, from positions it keeps itself. Gives `steps from..take`, the total and the state after step N. The live run and a recording use the same class; a recording is read by `RecordingFormat` (its checks stay) and then appended. The saved format does not change.
- D-3 **Id of a live run**: a GUID, created in `Infrastructure/` behind a small internal interface (`Guid.NewGuid()` is not allowed in `Application/`). Never repeated, also after a restart.
- D-4 **Expiry**: 10 minutes, checked at every access and by a single timer of the injected `TimeProvider`, so memory is really freed. Live run: from the later of its end and its last read (`current`, state, steps and map all count). Recording: from its last read.
- D-5 **Recording in memory** (`Application/Viewing/`): a singleton with one entry: series, episode, the running or finished load.
  - The load belongs to no request: a reader that goes away does not cancel it for the others. A failed load is not kept.
  - `DeleteRecordings` and `CancelSeries` drop the entry of their series in a `finally`, so also when the outcome is unknown. A reader whose entry was dropped while it was loading reads again, and then gets 404 from the database.
- D-6 **Request key.** `StartSeriesCommand` gets `RequestKey`; `IStartSeries` returns `StartedSeries(Id, Seed, Created)` instead of the id. The lookup is the first thing in the transaction, before the source of the maps is read. Column `request_key` (`varchar(100)`, nullable, unique index); PostgreSQL allows many nulls in it.
  - The coordinator already puts starts one after another. The index is for a save that was given up and is committed late: its violation must not count as a lost database (it would interrupt the running series). `SaveAsync` turns exactly this constraint into an internal exception, and the handler looks up once more.
  - Header: 1 to 100 of `[A-Za-z0-9-]`, checked in Host. Key of a saved live run: `live:<id>`; the colon cannot come from the header.
- D-7 **Saving a live run** calls `IStartSeries` with that key: 1 episode, the given seed, recording of every episode with a maximum of 1. "The same series as long as it exists" and "a new one after a cancel" follow from D-6. Settings and seed are taken under the lock of D-1 first.
- D-8 **Presets.** Aggregate `PresetList` (`Domain/`): at most 100 presets with the rules for name, limit and last one. Commands load it, change it and save it in one transaction that first locks the table (`LOCK TABLE ... IN SHARE ROW EXCLUSIVE MODE`); this is what makes the limits hold for two requests at the same time.
  - Column `normalized_name` (upper case, invariant) with a unique index: the guarantee of the database for names without case.
  - *Default* is inserted by SQL in the migration without an id. Not `HasData`: its fixed id would collide with the first generated one.
  - Presets do not go through `SeriesCoordinator`: they need the database, but not the worker. The time limit for an answer and the "nothing saved" rule of `SeriesDatabase` are reused, not copied. Lost before the save -> `DatabaseNotReady`, during it -> `DatabaseLost`.
- D-9 **Options.** `OptionsController` builds the answer from the limits and defaults in `Contracts/`, the same constants the validators use. The one value it cannot see, the threads of a series without a number, comes from a small query of Simulation (`IGetDefaultThreads`: configured number, brought within the limits of the computer). The number of episodes has no default in the API; the form starts with 100.
- D-10 **Paged lists.** `PagedListDto<T>(Items, Total)`; `RecordingListDto` gets `Items` and `Total` instead of `Page` and `Recordings`. Items and total are read in one snapshot. Order unchanged.
- D-11 **Steps.** `steps?from=&take=`: defaults 1 and 100. Answer `PagedListDto<ViewedStepDto>`. `state?step=` is required.
- D-12 **Error codes**

  | Code | Status |
  |---|---|
  | `LiveRunNotFound` | 404 |
  | `LiveRunStateConflict` (start while one runs, stop, save) | 409 |
  | `StepNotPlayed` (live run only) | 404 |
  | `PresetNotFound` | 404 |
  | `PresetNameTaken`, `PresetLimitReached`, `LastPreset` | 409 |

### UI (ADR 0005 has the reasons)
- D-13 **Structure** of `AiSandBox.UI.Web`: `Api/` (one typed client, `ApiException`, retries), `Shell/` (layout, menu, notifications, polling, error texts), `Features/Sandbox/{Run,Recordings,Player}`, `Features/Series/{Start,Executions}`, `Features/Statistics`. Logic in plain classes next to their page, visible to the tests by `InternalsVisibleTo`. Time from `TimeProvider`.
- D-14 **Addresses**: `/` and `/executions`, `/run`, `/recordings?series=16`, `/series/start`, `/statistics`. The home page of 0001 goes.
- D-15 **Reads and commands** go through two classes, never through `HttpClient` in a page: a reader (time limit, retries 1, 2 and 4 s, the shared state *unavailable*; one try each while the bar is on) and a command sender (60 s, no retry; the start of a series with its key: three more tries). `HttpClient.Timeout` is off, limits are per call.
- D-16 **`Poller`**: one loop per page: read, wait 5 s after its end, read. *Now* (after a command) cancels the wait, drops the answer of a read that is running, waits for its end and reads again. Disposed with the page.
- D-17 **Culture**: `CultureInfo.DefaultThreadCurrentCulture` = `en-US` at the start; local time zone of the browser.
- D-18 **Player** (plain class): the map at the shown step and one continuous window of at most 1,000 steps around it. Forward applies the new positions, back the old ones. A jump reads the map (`state`) and the piece of steps that begins before the turn of that step (a turn has at most 10). Every request carries the number of the last jump; an answer with an older number is dropped. When it has caught up with a live run, it asks for the steps again after 0.5 s and reads the state of the live run with them, so the last line does not wait for the next poll.
- D-19 **Journal**: `MudVirtualize` with an items provider; line i is step *shown - i*, after the last line when the episode is over. Its own store of pieces of 100 steps, at most 10 pieces; the pieces farthest from the visible part go first. *Exit reached* on the last step comes from the cell of the exit, not from the state of the live run.
- D-20 **Map**: SVG layers as components: floor (one pattern), blocks and exit (drawn again only when the map changes), actors, trail, labels. For the vision layer only a comment marks the place. The cell under the mouse: a transparent `div` over the SVG, `OffsetX/OffsetY` divided by its size from `IResizeObserver` of MudBlazor. No JavaScript of our own and no element per cell.
- D-21 **Start series**: the batch is a plain class with the states of a row (edited, sending, started, refused, not confirmed). A row that is not confirmed keeps the exact request and key it sent. Leaving is guarded by `NavigationLock` with `ConfirmExternalNavigation`.
- D-22 **Series figures**: figures are asked again only for ids whose `won, lost, failed` differ from those inside the shown figures (`SeriesFiguresDto.Series`); so a failed read is repeated without extra bookkeeping. 404 -> both requests again.

ADRs that apply: 0002, 0003, 0004; new: 0005 (T-11).

### Public contract, new or changed
| Project | Type | Content |
|---|---|---|
| Simulation | `IStartLiveRun`, `IStopLiveRun`, `ISaveLiveRun`, `ILiveRunShutdown` | commands |
| | `IGetLiveRun` (by id, current), `IGetLiveRunSteps`, `IGetLiveRunState`, `IGetRecordingSteps`, `IGetRecordingState` | queries |
| | `LiveRunSettings`, `LiveRun`, `LiveRunState`, `LiveRunFailure`, `ViewedStep`, `ObjectShift`, `StepPage` | their data |
| | `IListPresets`, `ISavePreset`, `IDeletePreset`, `Preset`, `PresetLimits` | presets |
| | `IGetDefaultThreads` | D-9 |
| | `IStartSeries`, `StartSeriesCommand`, `StartedSeries` | D-6 |
| | `IListSeries`, `SeriesList`, `RecordingList` | D-10 |
| | typed exceptions for the codes of D-12 | |
| Api.Dtos | DTOs for all of them, `OptionsDto`, `PagedListDto<T>` | the comments about SignalR models go |

## New packages, project references, migrations
- `MudBlazor` 9.17.0 in `AiSandBox.UI.Web` (MIT).
- New project `tests/AiSandBox.UI.Web.UnitTests` (SDK `Microsoft.NET.Sdk.Razor`): `MSTest`, `bunit` 2.15.2 (MIT), `Microsoft.Extensions.TimeProvider.Testing` (already used by other tests). References: `AiSandBox.UI.Web`, `AiSandBox.Api.Dtos`, `AiSandBox.SharedKernel`. Added to `AiSandBox.slnx` and to `engineering/check-references.ps1`.
- `InternalsVisibleTo` for it in `AiSandBox.UI.Web`.
- Migration `Ui` of `SimulationDbContext`: `series.request_key` with its unique index, table `presets` with *Default*. The expected number of migrations in `MigrationRunnerTests` goes from 3 to 4.

## Feasibility checks
The spec lists none. Assumption of this plan: D-20, the mouse position. `IResizeObserver` is in MudBlazor 9.17.0 (looked up in the package); whether `OffsetX` is right over the scaled map is checked in the browser at the end of part C (T-10), before the test stage. The way out, if not: the coordinates in the labels of the axes only, which would be a question for the user.

## Integrations
| Integration | Protocol | Contract (.proto file / endpoint) |
|---|---|---|
| None | - | - |

## Implementation tasks (implementer)
| Id | Context / layer | Task | Files | Read first | Serves | Depends on |
|---|---|---|---|---|---|---|
| **A** | | | | | | |
| T-1 | Simulation: Domain, Infrastructure; Migrations | Request key (D-6) and presets (D-8) down to the database, migration `Ui`, `SeriesList` with total (D-10). The in-memory store of the tests gets the same. | `src/AiSandBox.Simulation/`, `src/AiSandBox.Migrations/Simulation/`, `src/AiSandBox.SharedKernel/ErrorCodes.cs`, `tests/AiSandBox.Simulation.UnitTests/InMemorySeriesStore.cs` | `SeriesCoordinator.cs`, `SeriesDatabase.cs`, `SeriesUnitOfWork.cs`, `DatabaseErrors.cs`, `StartSeriesHandler.cs` | AC-26, AC-27, AC-30, AC-36 | - |
| T-2 | Simulation: Domain, Application | `ViewedEpisode` (D-2), the recording in memory with its queries (D-5), dropping it in the two deletions | `src/AiSandBox.Simulation/{Domain,Application,Contracts}/` | `RecordedEpisode.cs`, `RecordingFormat.cs`, `GetRecordingHandler.cs`, `DeleteRecordingsHandler.cs`, `CancelSeriesHandler.cs` | AC-13 to AC-15 | T-1 |
| T-3 | Simulation: Application | Live run: start, stop, end, expiry, save, shutdown, messages (D-1, D-3, D-4, D-7) | same | `EpisodeRunner.cs`, `SeriesRun.cs` (log scope), `SeriesLog.cs`, `EpisodeSeed.cs` | AC-6 to AC-12, AC-35 | T-2 |
| T-4 | Host, Api.Dtos | DTOs, controllers, validators, header of the key, errors, options, hosted service for the shutdown (D-6, D-9 to D-12). Existing tests follow the new shape of the lists. | `src/AiSandBox.Host/`, `src/AiSandBox.Api.Dtos/`, `tests/` | `SeriesController.cs`, `ApiExceptionHandler.cs`, `InvalidRequest.cs`, `Program.cs` | AC-6, AC-13, AC-26, AC-27, AC-29, AC-30 | T-3 |
| **B** | | | | | | |
| T-5 | Web, tests | Packages, new test project, theme and providers, menu, addresses, API client with reads and commands, error texts, bar, notifications with drawer, `Poller` (D-13 to D-17). Unit tests of this logic. | `src/AiSandBox.UI.Web/`, `tests/AiSandBox.UI.Web.UnitTests/`, `Directory.Packages.props`, `AiSandBox.slnx`, `engineering/check-references.ps1` | `ClientRoutingTests.cs` | AC-1 to AC-5, AC-33 | T-4 |
| T-6 | Web | Executions with card and dialogs | `Features/Series/Executions/` | requirement 16 | AC-31, AC-34 | T-5 |
| T-7 | Web | Form of the episode settings with presets and limits (shared by Start series and Run); Start series (D-21) | `Features/Series/Start/`, `Features/Shared/` | requirements 14, 15, 20 | AC-25, AC-28 | T-5 |
| T-8 | Web | Series figures and comparison (D-22) | `Features/Statistics/` | requirement 17 | AC-32 | T-5 |
| **C** | | | | | | |
| T-9 | Web | Logic of the player: window, playing, jumps, trail, journal (D-18, D-19), with unit tests | `Features/Sandbox/Player/` | requirements 11, 12 | AC-16 to AC-19 | T-5 |
| T-10 | Web | Map (D-20), player, pages Run and Recordings | `Features/Sandbox/` | requirements 6 to 9, 11 to 13 | AC-20, AC-21, AC-24 | T-7, T-9 |

Runs of the implementer: T-1 and T-2; T-3 and T-4; T-5 and T-6; T-7 and T-8; T-9 and T-10. After each run the Architect builds, runs the unit tests and commits. After B and after C the Architect looks at the pages in the browser.

## Doc tasks (Architect)
| Id | Task | Files | Serves |
|---|---|---|---|
| T-11 | Requirement 24: ADR 0005, changes in ADR 0002 and 0003, `CLAUDE.md`, overview, rules; the glossary already has the terms (check only). Rules before part B starts, because the implementer reads them; the rest after part C. | `docs/`, `CLAUDE.md`, `.claude/rules/` | requirement 24 |

## Test tasks (tester)
Means of 0007: own decision services, held back episodes, controlled clocks, no fixed delays. To hold a live run at its map or at its end, a test wraps the registered `IEpisodeRunner`.

| Id | Kind | Covers | Notes |
|---|---|---|---|
| TT-1 | unit, Simulation | AC-6 to AC-10, AC-12 to AC-15, AC-35 | Clock moved by the test; two starts, two first reads and a deletion during a read at the same time, repeated 20 times. |
| TT-2 | unit, Host | AC-7, AC-9, AC-12, AC-13, AC-27, AC-29 | HTTP contract with every limit; without a database. The number of processors is replaced. |
| TT-3 | integration | AC-10, AC-11, AC-15, AC-26, AC-27, AC-30 | Real transactions. Presets: two connections at the limits. AC-26 also with a commit that comes late: no loss of the database is reported. AC-15: the container is stopped. |
| TT-4 | integration | AC-36 (tables) | Migrate to the migration `Results`, insert series with recordings by SQL, then run the runner. |
| TT-5 | unit, Web | AC-2 to AC-5, AC-16 to AC-19, AC-33 | Plain classes with a fake clock and a fake API. AC-17: the maps are compared with those of an independent calculation in the test. |
| TT-6 | bUnit | AC-20, AC-24, AC-25, AC-28, AC-31, AC-32 | Behavior, not markup; contexts with `await using`. |

Existing unit tests stay green (676 at the start). At the end of the round one full run of all projects; new tests that depend on timing or threads 5 times. Independent projects can run at the same time, except those that start Host.

## One-off checks
In a disposable clone in the scratch folder with its own PostgreSQL container, never the working copy or the Compose database.

| Id | Covers | Run by | Command or steps | Expected |
|---|---|---|---|---|
| OC-1 | AC-36 | tester | `dotnet build AiSandBox.slnx --no-incremental`; `engineering/check-references.ps1`; `dotnet ef migrations has-pending-model-changes` for both contexts; the runner on an empty database, on one of 0008, and a second time on both | 0 warnings, 0 errors, no violations, no pending changes; *Default* exists; the second run applies 0 |
| OC-2 | AC-1 | Architect | Open the root address and every item of the menu | The pages of the spec |
| OC-3 | AC-21 | Architect | Live run 30x30, 5 steps per second; pause, back, forward, *Go to step*, click in the journal, hover over cells, end, *Save*, link | As in the spec |
| OC-4 | AC-34 | Architect | Executions open, stop the container, wait for the bar, start it again | The bar appears and goes away without a reload |
| OC-5 | AC-22 | Architect | **Measurement**, see below | Numbers in the report, no limit |

### Measurement OC-5
- When: once, as the last step of the test round, after everything else has passed. Again only when a later fix changes the player, the journal or the reading of recordings.
- Computer quiet: yes. The user is told before and after, as `stages/plan.md` says; processor load is checked for one minute first.
- Duration: about 5 minutes, plus one minute for the load check. The recording is made and inserted before that.
- Data: a recording of 100,000 steps on 100x100 with 20% blocks, written by a throwaway script (random walk that never enters the exit, format version 1), inserted by SQL with its series and result. Release build.
- What: open it; play one minute at the highest speed; *Go to step* 100,000; scroll the journal from top to bottom.
- Numbers: time from *Go to step* to the shown map, 5 times, from the network list and the page; steps shown in the minute; memory of the tab (JavaScript heap and WebAssembly memory) and working set of Host, before opening, after opening, at the end.

## Manual checks (user)
| Covers | Steps | Expected |
|---|---|---|
| AC-23 | Start a live run (for example 30x30, 5 steps per second), watch it, step back, click in the journal. Then open a recording and do the same. | Map, trail and journal are easy to follow |

## Review focus (reviewer)
- Live run (D-1, D-4): start, stop, end, save and expiry against each other; nothing waits under the lock; the end is decided once; a shutdown leaves no task.
- Recording in memory (D-5): a deletion while it is being read; a failed load is not kept; a request that is given up does not break the others.
- Request key (D-6): no path on which a repeated start creates a second series or interrupts the running one.
- Presets (D-8): the limits under two transactions.
- The start of a live run and all other commands are never sent twice by the UI; a row that is not confirmed sends exactly the same again (requirement 4, 14).
- Player (D-18, D-19): the limits of 1,000; answers that come late; the map after steps back equals the one of the server.
- No text of an exception reaches the API or the UI. Web references only `AiSandBox.Api.Dtos`; logic is not in `.razor` files.
- T-11 against requirement 24.

## Risks
- The diff is large. The parts are committed separately, so the reviewer can read them one after another.
- A deletion that was given up and is committed late can leave a recording readable in memory for at most 10 minutes. Requirement 12 accepts it (dropped, then read again).
- bUnit does not draw: how smooth the map is and the mouse position are seen only in the browser (OC-3, AC-23).

# Part D: changes after the user has tried the pages

Spec approved again on 2026-12-23 (commit `708e735`). What changed: `git diff 2a55843 708e735 -- specs/0005-ui/spec.md`. Where part D differs from the plan above, part D counts (D-14 addresses, D-22 as a whole).

## Decisions
- D-23 **Cancel of a live run.** Command `ICancelLiveRun` (`Contracts/`), `LiveRunKeeper.CancelAsync`: notes under the lock that the entry is given up, cancels its episode when it runs, waits for the end outside the lock. The end of a given up entry forgets it, so it also goes when the request that asked for it was given up. One that has ended is forgotten at once. A stop and a cancel at the same time: the stop answers as before, the entry is gone. Until the end it still counts as running (a start is 409). Message `Information`: cancelled.
- D-24 **Origin of a series** comes from the request key: the prefix `live:` (D-6) becomes one constant used by the save and by the filter. No column and no migration: the key is saved with the series and never changes. In the contract and the API it is an enum (`Series`, `LiveRun`), so a column can replace the key later without a change outside `Infrastructure/`.
- D-25 **Filters of the list.** `IListSeries` gets one filter object (origin, states; both optional); `GET /api/series` maps `origin` and `unfinished` to it. Items and total stay in one snapshot.
- D-26 **`GET /api/statistics/series`**: query `IListSeriesFigures` of Statistics. It takes the page of `Completed` series from `IListSeries` and their results from `IGetSeriesResults`, one after another, and calculates with the existing `FiguresCalculator`. `Completed` is final, so the figures fit the page; when a series is cancelled in between, the page is read again. Time limit of the UI for it: the one of figures (60 s).
- D-27 **Player**: the pause is a second value next to the steps per second; the wait before a step is the time of a step; when the step has another turn than the shown one, it is the pause, if that is longer (so a short pause never makes the turns faster than no pause). A change of either value counts for the wait that is running, from its begin. When the player has caught up with Host, nothing is added to that waiting.
- D-28 **Addresses**: `/recordings?series=16&episode=2`, `/statistics?compare=16`. *Previous* and *Next* are links to the neighbour; at the edge of a page of the list the neighbour page is read.
- D-29 **Mark of the other list**: a second read `GET /api/series?origin=...&unfinished=true&take=1` in the same poll; `total` > 0 is the mark.

## Implementation tasks (implementer)
| Id | Context / layer | Task | Serves | Depends on |
|---|---|---|---|---|
| T-12 | Simulation, Statistics, Host, Api.Dtos | D-23 to D-26 with unit tests; overview of the changed DTOs in the report | AC-30, AC-37, AC-39 | - |
| T-13 | Web: Run, Player, forms | Cancel, Stop simulation and the text of Host, pause between turns (D-27), seed fields, RV-3 | AC-28, AC-37, AC-38 | T-12 |
| T-14 | Web: Recordings | List over the full width, player in its place, line with Previous, Next, Back to recordings, address (D-28) | AC-24 | T-13 |
| T-15 | Web: Executions, Statistics | Switch with mark (D-29), Stop all text, Compare with..., Series figures without polling, pages of 30, Refresh, selection text | AC-31, AC-32 | T-12 |

Runs: T-12; T-13; T-14 and T-15. After each one the Architect builds, tests and commits; after the last one the pages are looked at in the browser.

## Doc tasks (Architect)
T-16: `overview.md` (endpoints, flow), ADR 0005 where it says that figures are polled, glossary (*Executions*), rules if they name the old behavior.

## Tests, round 3 (tester)
AC-3, AC-24, AC-28, AC-30, AC-31, AC-32, AC-37, AC-38, AC-39; cancel against stop, end, start, save and expiry at the same time (20 times); the filters on PostgreSQL with series of 0008 that have no key; full run at the end.

## One-off checks, round 3
OC-1 (tester), OC-2 to OC-4 (Architect), OC-5 again, because the player changes: last, after everything has passed; the user is told before and after. In addition the Architect looks at Recordings, Executions and Series figures at 1700 and 2560 px.

## Manual check (user)
AC-23 again on the new build: also pause between turns, Cancel, Recordings, *Compare with...*.

## Review focus, round 3
The whole feature again, because the spec was reopened. New: the end of a cancelled live run is decided once and leaves no task or timer; origin and total of the filters; no polling of figures but a failed read is repeated; the waits of the player.
