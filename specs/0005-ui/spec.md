---
id: 0005-ui            # <feature>: folder name; dependencies live only in specs/queue.md
status: draft          # draft | approved
approved:              # date, set by the architect only after the user's explicit approval
---
# UI: live run, series, recordings and figures

## Problem
Features 0004, 0007 and 0008 give an engine, series, figures and recordings, but only through the HTTP API. The user cannot watch an episode, start and follow series, look at a recording step by step or compare brains without writing requests by hand. This feature adds the Blazor WebAssembly UI for all of it, a live run of one episode that the user watches while the backend plays it, presets of episode settings, and the few API changes the UI needs.

## Scope
- In scope:
  - UI shell: top menu, notifications, error handling, polling.
  - Sandbox: live run; viewing recordings.
  - Series: starting a batch of series; the list of series with its commands.
  - Statistics: figures of series; a minimal comparison.
  - Backend: live run, presets, `GET /api/options`, a request key for starting a series, one shape for paged lists, steps of a recording in pieces.
  - The decisions behind the UI (ADR) and the rules for the agents.
- Out of scope:
  - Training (its menu item comes with the first training feature); enemies and other roles; limited vision (0009; the map only has a place for its layer).
  - Starting a series or a live run from a step of a recording or from a JSON map (the API of 0008 stays, the UI does not offer it); several AI brains to compare on one position.
  - Filters of the journal (the API is shaped for them); charts and dashboards; highlighting the best value in a comparison.
  - SignalR: progress is polled. Keeping the notification history after a reload.
  - Save and load of a live run in the middle; running a live run from the middle of another one.
  - End-to-end tests with Playwright (feature 0006, later).

## Requirements

### Shell
1. **Menu.** A top app bar with one drop-down per area, in this order: **Sandbox** (Run, Recordings), **Series** (Start series, Executions), **Statistics** (Series figures). The menu can take a sub-menu inside a drop-down later; this feature has none. The root address opens Executions and replaces the home page of feature 0001. All texts of the UI are in English and use the terms of the glossary (*actor*, not *agent*); numbers have the English format whatever the language of the browser is, times are local.
2. **Components.** Everything that a MudBlazor component covers is built with it: app bar, menus, tables, forms, dialogs, notifications, drawers, virtualized lists. Own components only where none exists: the map and the player.
3. **Polling.** A page reads what it shows when it opens and again 5 seconds after the last read has ended, while it is open; a closed page reads nothing. Reads of a page never overlap. After a command answers, the page reads again at once, and the answer of a read that began before the command is dropped. Figures are read more rarely (requirement 17). There is no SignalR.
4. **Errors.** The API client turns an error `ProblemDetails` into one `ApiException(code)`.
   - A read that gets 503, or no answer within 10 seconds (figures: 60), is tried again after 1, 2 and 4 seconds. If it still fails, a yellow bar *Server or database unavailable, retrying...* stays at the top and the page keeps polling every 5 seconds, one try each; the bar goes away by itself when a read succeeds.
   - A command is never tried again by itself, except the start of a series and of a live run (requirements 18 and 7), which are tried again like a read. An error code is shown in words, from one table of codes for the whole UI; an unknown code gets a general text. 503 `DatabaseNotReady` says that nothing changed. No answer within 60 seconds or 503 `DatabaseLost` says *Could not confirm, the data was reloaded*, and the page reads again (spec 0007, requirement 9).
   - A 400 with field errors shows each error under its field.
   - A polled read that fails in another way (for example 404, because the series was cancelled in another tab) is reported once, not at every poll.
   - The UI never shows the text of an exception or a stack trace: only the error code, and where there is one, a step and a TraceId with a copy button. The TraceId is shown as the log writes it (32 characters); `traceId` of a `ProblemDetails` contains it as its second part. The details are in the log of Host (ADR 0003).
5. **Notifications.** A message appears at the bottom right and goes away after some seconds: red for errors, yellow for warnings, green for successes. A bell in the app bar opens a drawer on the right with the history of errors and warnings (not successes): time, level, text, error code and TraceId if there is one. The bell shows the number of entries that came since the drawer was last opened. The appearance and the end of the unavailable bar are entries too. The history keeps the last 100 entries in the memory of the browser, has a *Clear* button and is empty after a reload.

### Sandbox: live run
6. **Live run.** One episode that Host plays in its memory while the UI shows it. It is not a series: it does not use the queue, runs at the same time as a running series, and nothing of it is written to the database unless it is saved (requirement 9).
   - Settings: a preset (requirement 15), width, height, block share, maximum turns, actor speed, brain, seed (random when empty). Only generated maps.
   - The seed of the episode is derived from the given seed as for episode 1 of a series (spec 0007, requirement 2), so that a saved live run gives the same episode. Host draws the given seed when it is empty and returns it.
   - Host plays it at full speed with the episode runner of 0004 and keeps its initial state and all steps in memory; the UI follows at its own pace. It works without a database. A shutdown of Host cancels it.
   - With the Random brain Host needs milliseconds, so it has usually ended long before the UI has shown it. The page therefore shows both: how far Host is (*534 steps played, exit reached*) and the shown step. *Stop* is active only while Host plays, *Save* as soon as it is `Completed`, *Run* as soon as it is not `Running`, also when the UI still shows the old one.
   - States: `Running`, `Completed` (an outcome of spec 0004), `Failed` (the brain or the engine threw), `Stopped` (by the user).
7. **One at a time.** Host keeps at most one live run.
   - A start while one is `Running` is refused (409); the UI then reads the current one and shows it. A start whose answer was lost can therefore be sent again: it meets the running one, or replaces the ended one that nobody has seen.
   - A start while the kept one has ended replaces it.
   - The Run page shows the live run that Host keeps when it is opened or reloaded.
   - A live run that has ended is dropped 10 minutes after its last read; an open Run page keeps it by polling its state. A restart of Host drops it. Reading a dropped one gives 404, and the UI says that it is gone.
   - The id of a live run is never used again, also not after a restart of Host, so an old page cannot mix two of them.
8. **Failure.** When the brain or the engine throws, the steps applied before stay readable, the live run is `Failed` with the error code (a general code when the exception has none), the number of the step that failed (the last applied one + 1) and the TraceId of the log line with the exception. The UI plays up to the last applied step and then shows *Failed at step N: <code>* with the TraceId. When it failed before there was an initial state, there is no map to show, only the failure.
9. **Save.** A `Completed` live run can be saved: Host starts a series of 1 episode with the same settings, the given seed as the series seed, and a recording of every episode with a maximum of 1. The series goes through the queue like any other; with a deterministic brain its recording equals what the user saw. `Running`, `Failed` and `Stopped` live runs cannot be saved (409). The UI shows a link to the new series. Saving again gives the same series as long as it exists: Host starts it with the id of the live run as the request key (requirement 18).
10. **Logging.** Like an episode of a series (spec 0007, requirement 13): every line written inside the live run has the live run id. `Information`: a live run started, ended (outcome), was stopped, was saved (with the new series id). `Error`: a live run failed, with the exception, its seed and settings.

### Sandbox: viewing an episode
11. **Player.** One component shows a live run and a recording in the same way.
    - **Map**, drawn in SVG in layers, from the bottom: floor and grid lines (one SVG pattern, not one element per cell); objects (block dark grey, exit green, actor a blue circle with its id; an actor on the exit is drawn over it); trail; vision (a place in the order only; it comes with 0009); axis labels and the tooltip of a cell. Each layer is its own component. (0, 0) is bottom left; only this component flips Y. The map fits its panel. Hovering over a cell shows its coordinates and what is in it. No animation: an object moves to its new cell at once.
    - **Trail**: the cells the actor passed in the turn of the shown step, as a line with an arrow at its end; a blocked step is a short red mark on the side it bumped into; a stay is a dot. A new turn starts a new trail.
    - **Controls**: play and pause; one step forward; one step back (pressed as often as needed); speed from 1 to 50 steps per second or as fast as possible; *Go to step* with a number. There is no slider. While playing a live run, the player waits at the last step played by Host and goes on when more arrive.
    - **Journal** next to the map, newest line on top, only up to the shown step: `Step 12 · Turn 4 · Actor 1: right (2,3) → (3,3)`; `... up, blocked at (3,3)`; `... stay, turn ended`; `... right (8,5) → (9,5), exit reached`. The last line of an ended episode gives its outcome (`Exit reached in 5 turns, 15 steps`), *Stopped after 15 steps*, or its failure (requirement 8). Clicking a line moves the map to that step. The journal is a virtualized list whose lines are read from the server in pieces; the browser keeps only what is near the visible part.
    - What is shown at a step (map, trail, journal) does not depend on how the user got there: by playing, stepping back or jumping. After a jump the player also reads the steps of the turn it landed in.
12. **Steps from the server.** The browser never holds a whole episode.
    - A step as the API gives it for viewing: number, turn, actor, the cell of the actor before the step, action, result, and for each object that moved its id, old and new position. The cell of the actor is there because a blocked step and a stay move nothing, but the journal and the trail need it. Host calculates the old positions; the stored format of a recording does not change.
    - `steps?from=&take=`: steps `from` to `from + take - 1` that exist, and `total`, the number of steps that exist now; `from` at least 1, `take` from 1 to 100. Playing asks for the steps after the last one it *received* when fewer than 20 received steps are not shown yet; an answer that is short or empty because Host has not played further is normal, and the UI asks again after half a second as long as the live run is `Running`.
    - `state?step=N`: the map after step N (0 is the initial state), for *Go to step* and a click in the journal. For a live run only steps already played; otherwise 404.
    - Host keeps the episode that is being viewed in memory: the live run, and the recording that was last opened (read from the database once). A recording not read for 10 minutes is dropped from memory and read again when needed. When it is deleted, alone or with its series, it is dropped at once: its steps are 404 and the player says that it no longer exists.
    - The query shape leaves room for filters of the journal later.
13. **Recordings page.** A series is chosen from the newest 20 or by typing its id; the choice shows the brain and the number of recordings, and a series that does not record is marked *no recording*. Below, the recordings of the series in pages: episode, outcome, turns, steps, shortest path, saved; above them *12 of 100 recorded, 3,540 matching* (spec 0008, requirement 9). Clicking a recording opens it in the player next to the list. *Delete all recordings* asks for confirmation (*Delete 12 recordings of series 16? Results and figures stay.*) and is disabled while the series is `Running`. A link from a series in Executions opens this page with the series chosen; the chosen series is part of the address, so a reload keeps it.

### Series
14. **Start series.** A batch of series is put together and started with one *Run*.
    - Each row is one series: preset and episode settings, brain, number of episodes, threads (empty: the value of `appsettings.json`). Rows can be added, duplicated and removed.
    - *Same seed for all*, on by default: one seed for every series of the batch, so rows with the same size, block share and number of episodes play the same maps; when the field is empty, the UI draws it at the first *Run* and writes it into the field, so rows that are sent later get the same one. Two rows that are equal in everything then give equal results. Off: each row has its own seed field.
    - One *Recording* block for the whole batch: *Record episodes*, off by default (nothing is recorded); outcome (any, exit reached, turn limit reached); steps from and to; path compared with the shortest from and to (disabled with *turn limit reached*); maximum recordings (100). Empty means no limit. The limits are those of spec 0008, requirement 4. Recording settings are not part of a preset.
    - *Run* sends the series one after another in the order of the rows, each with its own request key (requirement 18). A row that is refused shows its error; the others are still sent. A started row shows the id of its series and is locked: another *Run* sends only the rows that have not been started. The key of a row stays the same until something that the row sends is changed, also the common seed or the recording block, so a row whose start could not be confirmed is safe to send again. The page links to Executions.
15. **Presets.** A preset is a name and the episode settings of a generated map: width, height, block share, maximum turns, actor speed, brain. Not the number of episodes, the seed, the threads or the recording.
    - Stored in the database. A preset *Default* with the defaults of spec 0004 is created with the table.
    - The forms of the live run and of Start series start with a choice of preset; choosing one fills the fields, which can then be changed. *Save as preset* saves the current fields under a new name. A preset can be deleted unless it is the last one.
    - A name is 1 to 50 characters without spaces at its ends, and unique, ignoring case. At most 100 presets.
    - Without a database the forms start with the defaults of `GET /api/options` and say that presets are not available.
    - A preset is checked against the limits when it is saved, not when it is read: a preset that the limits no longer allow fills the form, and the field shows the error.
16. **Executions.** The series in pages, highest id first (spec 0007): id, state, brain, episodes done of the total with a bar, won, speed in episodes per second (spec 0007, requirement 10), time left, created. A `Failed` series shows its reason as an icon with a tooltip, an `Interrupted` one that it holds the queue until it is resumed, stopped or cancelled. Above the table: *Stop all*.
    - The buttons of a row follow spec 0007, requirement 3: `Queued`, `Running`: Stop, Cancel; `Stopped`: Resume, Cancel; `Interrupted`: Resume, Stop, Cancel; `Completed`, `Failed`: Cancel.
    - Stop: at once, no confirmation. Resume: a dialog with *Threads*, empty at first, at most the logical processors; empty means that nothing changes: the series keeps the number given for it earlier, or takes the one of `appsettings.json` when none was given (spec 0007, requirement 12). Cancel: a dialog *Cancel series 16? All its results and recordings will be deleted. This cannot be undone.* with a red button. Stop all: a confirmation *Stop all running, interrupted and queued series?*.
    - Commands answer when they are done (spec 0007). Until then the button shows that it is busy and the other buttons of the row are disabled.
    - Clicking a row opens the card of the series: all settings, seed, threads, map source, recording settings, times, won, lost and failed, the failure reason and the last error code; links *Recordings (12)* and *Figures*. No figures in the card.

### Statistics
17. **Series figures.** A table of series in pages of 10, highest id first: id, brain, state, episodes, success rate, average steps of won episodes, path compared with the shortest. Clicking a row opens a panel under it with everything else of spec 0008, requirement 2: settings, won, lost, failed, steps and turns of won episodes (average, median, minimum, maximum), share of blocked steps, losses by reason.
    - One page is read with one request for the series and one for their figures (at most 10 ids, spec 0008). The figures are read again only for the series whose counters changed since the last read, so in practice only for the running one: the figures of 1,000,000 results take about half a second of the database (measured for 0008). When a series was cancelled between the two requests, the figures are 404 and the page reads both again.
    - The UI rounds: percentages and averages to 1 decimal, the path figure to 2. A `null` figure is shown as *—* with a tooltip (*no won episodes yet* and similar).
    - Rows can be ticked; ticks are kept when the page of the table changes; *Compare selected* is active with 2 to 10 ticked rows. The comparison is a table with one row per figure (success rate, average steps, average turns, share of blocked steps, path compared with the shortest, won, lost, failed) and one column per series (id, brain, state above), and one mark above it: *Same conditions* or *Conditions differ*. It is read once when it is opened and has a *Refresh* button.

### API changes
18. **Request key of a start.** `POST /api/series` takes an optional header `Idempotency-Key`, 1 to 100 characters. The key is saved with the series, unique. A start with a key that a series already has creates nothing and answers 200 with that series' id and seed instead of 201; the body is not compared. This holds for two requests at the same time too. A start without a key works as before. When the series has been cancelled, its key is gone with it.
19. **Paged lists.** One answer shape `PagedListDto<T>`: `items` and `total` (the number of all items of the list with the same filters, from the same moment as the items). `GET /api/series` answers with it. The list of recordings (spec 0008) has the same `items` and `total` and keeps its `maximum` and `matching`; its old names `page` and `recordings` go. When a page of a table no longer exists, because series were cancelled, the UI goes to the last one that does.
20. **Options.** `GET /api/options` gives, from the place where the validators take them: the number of logical processors, the threads that a series without a number of its own would get now, the default and the limits of every setting of a series and of the recording filter, the known brains. It works without a database. The forms read it when they open, show the limits as hints and check the fields before sending; the last word is with the server. Until it has been read, a form cannot be sent. Seeds keep all their 64 bits in the forms and tables.
21. **New endpoints.** DTOs in `AiSandBox.Api.Dtos`, validated with FluentValidation in Host; errors and paging as in spec 0007.

    | Request | Success |
    |---|---|
    | `GET /api/options` | 200 |
    | `GET /api/presets` | 200, all, by name |
    | `POST /api/presets` | 201, the preset; 400 invalid; 409 name taken or 100 reached |
    | `DELETE /api/presets/{id}` | 204; 404; 409 the last one |
    | `POST /api/live-runs` | 201, id and seed; 409 one is running |
    | `GET /api/live-runs/current` | 200, the live run that Host keeps, like the next row; 204 when there is none |
    | `GET /api/live-runs/{id}` | 200: state, settings, seed, steps played, outcome, turns and steps of an ended one, failure (code, step, TraceId) |
    | `GET /api/live-runs/{id}/steps?from=&take=` | 200 (requirement 12) |
    | `GET /api/live-runs/{id}/state?step=` | 200, the map after the step, 0 is the initial state; 404 not played yet |
    | `POST /api/live-runs/{id}/stop` | 204; 409 not running |
    | `POST /api/live-runs/{id}/save` | 201, id and seed of the new series; 200 when it was saved before; 409 not `Completed`; 503 without a database |
    | `GET /api/series/{id}/recordings/{number}/steps?from=&take=` | 200 (requirement 12) |
    | `GET /api/series/{id}/recordings/{number}/state?step=` | 200; 404 beyond the last step |

    - An unknown or dropped live run is 404. The new refusals have their own codes in `ErrorCodes`.
    - Live runs and options work without a database; presets and recordings need it (503 as in spec 0007), but not the worker of the series.
22. **Boundaries.** Simulation owns the live run (in memory, through its `Contracts/`), the presets (table in schema `simulation`, one migration with the request key of a series) and the steps of a recording for viewing; Host has the controllers and validators. Web references only `AiSandBox.Api.Dtos`. Logic of the UI that is not drawing (journal texts, stepping back, the trail, rounding, texts of error codes, retries, paging) lives in plain C# classes, not in `.razor` files.
23. **Tests.** New project `AiSandBox.UI.Web.UnitTests` (MSTest and bUnit): unit tests of that logic, and bUnit tests of the behavior of components (what a click does, what is shown at a step), not of their markup. The backend changes are tested like the earlier features.
24. **Docs.**
    - New ADR 0005 *UI architecture*: MudBlazor and why; folders by feature (`Features/<Area>/`), one typed API client, state in the page or in a small scoped service, no Fluxor or MVVM; polling instead of SignalR (no event bus since 0008, one user, reads already about 1 second old); the live run as its own mode in Host memory, with the UI following; steps read in pieces; presets in the database, limits in code. ADR 0003: the open items *UI architecture* and *Live view* point to ADR 0005 and leave "Still open"; SignalR is no longer promised, neither for progress nor for faults of the worker, and its models leave the description of `Api.Dtos`. ADR 0002: progress is polled.
    - `CLAUDE.md`: the UI decision instead of TBD, no SignalR, the new test project.
    - `docs/architecture/overview.md`: Web and its structure, the flow of a live run, polling instead of SignalR, the new endpoints, the ADR index.
    - `docs/architecture/glossary.md`: live run, preset, journal, executions.
    - `.claude/rules/frontend.md`: MudBlazor first, folders, polling, error rules of requirement 4, logic in classes; the outdated line about an error tab is removed (errors are only in the log since 0003). `rules/host-api.md`: paged lists (one shape; the order always ends with a unique field such as the id; filters as typed parameters, each validated; the total with the same filters; keyset paging only after a measurement shows `skip` is too slow); SignalR is not used. `rules/tests.md`: the new test project, bUnit tests behavior and are disposed with `await using`; e2e later. `rules/simulation.md`: live run and presets.
    - `engineering/check-references.ps1`: the new test project.

## Acceptance criteria
Backend criteria use the means of spec 0007 (own decision services, no fixed delays, database tests in `AiSandBox.IntegrationTests`). `bUnit` tests replace the API client with a fake.

- AC-1 [one-off]: Given Host with a database, when the UI is opened at the root, then Executions is shown; the menu has Sandbox (Run, Recordings), Series (Start series, Executions) and Statistics (Series figures), and each item opens its page.
- AC-2 [test]: Given the polling logic with a controlled clock, when a page is open, then it reads 5 seconds after the last read has ended and after each command answer, never twice at the same time; the answer of a read that began before a command is dropped; when the page is closed, then it reads no more.
- AC-3 [test]: Given reads that get 503 three times and then succeed, then the bar does not appear; given four failures, then the bar appears, one warning entry is in the history, and the next success removes the bar and adds the entry of its end.
- AC-4 [test]: Given a command that gets each error code of `ErrorCodes`, an unknown code, `DatabaseNotReady`, `DatabaseLost` and no answer, then the text is the one of the table, the general text, *nothing changed*, and *Could not confirm* with a new read for the last two; no command is sent twice. The TraceId is the 32 characters of the log. A polled read that keeps failing with 404 is reported once.
- AC-5 [test]: Given 105 errors and warnings and 3 successes, then the history has the last 100 errors and warnings, no success, and the bell counts those since the drawer was opened; *Clear* empties it.
- AC-6 [test]: Given a live run with a scripted brain that reaches the exit, when it is read through the API, then its initial state and steps equal those of the episode run directly with the derived seed (spec 0004), and it is `Completed` with the outcome, turns and steps.
- AC-7 [test]: Given a running live run, when another is started, then the answer is 409 and nothing new runs; given an ended one, then a start replaces it and the old id is 404. `current` gives the kept one, and 204 when there is none. Ids are not repeated after a restart of Host.
- AC-8 [test]: Given a live run that has ended, when it is not read for 10 minutes (controlled clock), then it is 404; read once at 9 minutes, it is kept 10 more.
- AC-9 [test]: Given a brain that throws at step 7, when the live run runs, then it is `Failed` with steps 1 to 6 readable, the step 7, an error code and a TraceId that is the one of the `Error` line with the exception; the answer has no text of the exception. Given a brain that throws when the episode is set up, then it is `Failed` with step 1, `state?step=0` is 404 and the UI logic shows the failure without a map.
- AC-10 [test]: Given a running series held back by the test, when a live run is started, then it ends without waiting for the series, and the series is not changed.
- AC-11 [test]: Given a completed live run with the Random brain, when it is saved, then a series of 1 episode with its settings and seed is created, and after it ran its recording equals the steps of the live run. Saving it a second time gives the same series and creates none. Saving a running, failed or stopped live run is 409.
- AC-12 [test]: Given a running live run held back between steps, when it is stopped, then it is `Stopped`, its applied steps stay readable and the answer is 204; stopping it again is 409. A shutdown of Host during a live run ends normally.
- AC-13 [test]: Given a live run and a recording, when `steps` is read with `from` and `take` at the limits, beyond the last step and with a `take` of 0 and 101, then the answers are the steps that exist, empty, and 400; every change has the old and the new position, and old positions equal the positions after the step before; a blocked step and a stay have no change but the cell of the actor; `total` is the number of steps that exist.
- AC-14 [test]: Given a recording of 600 steps, when `state` is read for 0, 1, 300 and 600, then each equals the initial state plus the changes up to that step; 601 is 404. For a live run a step not played yet is 404.
- AC-15 [test]: Given a recording read for viewing, when its steps are read many times, then the database is read once; after 10 minutes without a read (controlled clock) it is read again. Two first reads at the same time read it once. After its deletion, alone or with its series, `steps` and `state` are 404 at once.
- AC-16 [test]: Given the journal logic and steps with a move, a blocked move, a stay and the step into the exit, then the lines are the texts of requirement 11, newest first, and only up to the shown step; the last line of a failed live run names the step, the code and the TraceId.
- AC-17 [test]: Given the player logic, when it steps forward from 0 to 15 and back to 0, then the map at each step equals `state?step=` of that step; *Go to step 9* and a click on the line of step 4 show those steps; map, trail and journal at a step are the same however it was reached.
- AC-18 [test]: Given the trail logic and a turn of speed 3 with a move, a blocked move and a move, then the trail has the two moves and one mark on the blocked side; in the next turn it starts again; a stay is a dot.
- AC-19 [test]: Given the player at a speed of 10 and steps given in pieces of 100, when it plays, then it asks for the steps after the last received one when fewer than 20 are left, never asks twice for the same step, and waits and asks again when an answer is empty.
- AC-20 [test]: Given the map component (bUnit) and a state with a block, the exit and the actor, then the actor is drawn at the right cell with Y flipped (the cell (0, 0) at the bottom left), the actor on the exit is drawn over it, and the layers are in the order of requirement 11.
- AC-21 [one-off]: Given Host with the Random brain, when a live run of 30x30 is started at speed 5 steps per second, then the map, the trail and the journal follow step by step; pause, one step back and forward, *Go to step* and a click in the journal work; at the end the outcome line is shown and *Save* links to a new series.
- AC-22 [one-off]: Given a recording of 100,000 steps on 100x100, put into the database by the check (the Random brain cannot make one), when it is opened, played for a minute at the highest speed, moved to step 100,000 with *Go to step* and scrolled through the journal, then the report has the time of *Go to step*, the memory of the browser tab and of Host before and after; there is no limit, the numbers are for a later decision.
- AC-23 [manual]: Given the live run of AC-21 and a recording, when the user watches them, then the map, the trail and the journal are easy to follow.
- AC-24 [test]: Given the Recordings page (bUnit) and a series with recordings, then the list shows the numbers of spec 0008; *Delete all recordings* asks first, sends the deletion only after the confirmation, and is disabled for a `Running` series; a series that does not record is marked.
- AC-25 [test]: Given Start series (bUnit) with three rows, *Same seed for all* and a recording block, when *Run* is pressed and the second row is refused with 400, then three requests are sent in the order of the rows with three different keys and the same seed, which the field shows when it was empty, the first and third series are reported, and the second shows the error under its field. When it is corrected and *Run* is pressed again, then only the second is sent, with a new key. Given a row whose start was not confirmed, then the next *Run* sends it with the same key.
- AC-26 [test]: Given a start that was saved but whose answer is lost, when the UI sends it again with the same key, then the answer is 200 with the same id and seed and there is one series; the same with two requests at the same time; a start with another key creates a second one; a key of 101 characters is 400.
- AC-27 [test]: Given the presets API, then *Default* exists with the defaults of spec 0004; a preset is saved and listed by name; a name taken in another case, an empty name, 51 characters, a 101st preset and a setting outside its limits are refused; the last preset cannot be deleted.
- AC-28 [test]: Given a form (bUnit) and a preset, when it is chosen, then the fields get its values and can be changed; *Save as preset* sends the current fields. A field outside the limits of `GET /api/options` shows its error and nothing is sent. Without a database the defaults are filled in. The smallest and the largest 64-bit seed are sent unchanged.
- AC-29 [test]: Given `GET /api/options`, then its limits and defaults equal those the validators use, the threads limit is the number of logical processors (replaced in the test), and it answers without a database.
- AC-30 [test]: Given 25 series and recordings, when the lists are read, then `items` and `total` follow requirement 19, `total` counts all items, and the order of spec 0007 and 0008 is kept. The UI logic goes to the last page when the shown one no longer exists.
- AC-31 [test]: Given Executions (bUnit) and a series in each state, then each row has the buttons of requirement 16; Cancel opens the dialog and sends the deletion only after the confirmation; Resume starts with an empty field and sends the threads entered or none; Stop all asks first; while a command waits, the row's buttons are disabled.
- AC-32 [test]: Given Series figures (bUnit) and a page of series, then the table shows rounded figures and *—* for `null`; a click opens the panel with the other figures; *Compare selected* is active only with 2 to 10 ticked rows also over two pages of the table, and shows the table and the mark of *same conditions* from the API. When the page is polled, then only the figures of series with changed counters are asked for.
- AC-33 [test]: Given the client of the API (unit) and a `ProblemDetails` with a code, then it throws `ApiException` with that code; field errors reach the form.
- AC-34 [one-off]: Given the database stopped while Executions is open, then the yellow bar appears after the retries and goes away by itself after the database is back, without a reload.
- AC-35 [test]: Given two live runs in turn and `Debug` on, then every line written inside them has its live run id; the `Information` and `Error` messages of requirement 10 are there.
- AC-36 [one-off]: Given the solution, when it is built and `engineering/check-references.ps1` runs, then there are 0 warnings, 0 errors and no violations; the migration applies to an empty database and to one of feature 0008, *Default* exists afterwards, and a second run applies nothing.

## Constraints and assumptions
- Constraints:
  - One user on the own computer (`docs/product-vision.md`): polling costs nothing that matters, and one live run at a time is enough.
  - Host memory per viewed episode: a recording of 100,000 steps is 11 to 12 MB as JSON (spec 0008); one live run and one recording are kept at a time.
- Trial build: passed 2026-12-23 on a copy of the repository (commit `223c866`), SDK 11.0.101, Release, `AnalysisMode` Recommended with warnings as errors: MudBlazor 9.17.0 in Web; new project `AiSandBox.UI.Web.UnitTests` (SDK `Microsoft.NET.Sdk.Razor`, MSTest 4.5.3, bunit 2.15.2) with a bUnit test that clicks a button; a page with an app bar, a nested menu, a badge, a drawer, a table with child rows, `MudVirtualize` over 100,000 items, a message box and an SVG grid. 0 warnings, 0 errors, the test passed. Found: the bUnit context must be disposed with `await using`, because MudBlazor's services are only asynchronously disposable; MudBlazor needs its CSS and script in `index.html` and its providers in the layout; `check-references.ps1` must list the new project. Both packages: MIT, `net11.0` (NuGet, 2026-12-22).
- Assumptions:
  - Documented: MudBlazor ships its own JavaScript file; our code writes none (rule "prefer native Blazor" holds for our code).
  - Assumption: a step for viewing is about 100 bytes in memory; the player keeps few, so the browser stays small. Measured by AC-22.
  - Verified 2026-12-23 in Edge with a second throwaway copy (Host without a database):
    - a menu inside a `MudMenu` opens, for later;
    - `Virtualize` and `MudVirtualize` with an `ItemsProvider` go to the end of 100,000 lines that are read in pieces, with 50 and 26 rows in the page; with `Virtualize` the analyzer BL0011 of .NET 11 asks for an `ItemComparer`;
    - an SVG map of 100x100 with 5,000 blocks takes 500 steps in 10.0 s at 50 steps per second, when the layer of the blocks is not drawn again. How smooth it looks is AC-23;
    - `MudNumericField` keeps the largest 64-bit number;
    - a line logged in the background after the request has ended has the TraceId of the request that started it, and `ProblemDetails` already has a `traceId` that contains it.
- Feasibility checks for the plan stage: none.

## Open questions
- None. Decided with the user on 2026-12-22 and 2026-12-23, one question at a time (`state.md`); the draft was then checked against the code and the specs 0004, 0007 and 0008. The move of 0006 to the end of the queue is part of the approval.
