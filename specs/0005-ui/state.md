# State: 0005-ui

stage: done          # spec | spec-review | preflight | plan | implement | test | review | done
status: complete # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: interactive      # interactive | batch
branch: feature/0005-ui #  feature/NNNN-short-name
from: main             # main (plus merged dependency branches) | batch/<yyyy-MM-dd-HHmm>
reviewed commit: 587efbc # commit of the last complete review; empty before round 1 and after a rebase or a reopened spec
base commit: 2a55843 #  HEAD after the dependency merges; the reviewer diffs against it
test round: 4          # max 6
review round: 4        # max 6
baseline: 676 passed in 4 projects, all green #  unit tests before the feature, e.g. "128 passed, all green"
updated: 2026-12-23

## Next step
- Implement, part A (T-1 to T-4) done, endpoints and DTOs in `reports/implement-2.md`. Part B: T-5 and T-6 done, shared UI classes in `reports/implement-3.md`; T-7 and T-8 done, form of the episode settings in `reports/implement-4.md`; pages looked at. Part C: T-9 and T-10 done, pages looked at. Test round 1 passed with 3 minor defects (`reports/test-1.md`). Review round 1: approved, 2 minor findings (`reports/review-1.md`). The 5 minor findings are fixed (`reports/implement-6.md`; RV-2 in ADR 0004). Test round 2 passed, OC-5 repeated (`reports/test-2.md`). Review round 2: approved (`reports/review-2.md`); RV-4 (text) fixed, RV-3 (rare, minor) left: it goes into the next fix round if the user has remarks on the player, otherwise the user decides. **Part D** (spec reopened and approved again, `708e735`): plan part D is written; T-12 to T-16 are done (`reports/implement-7.md` to `implement-9.md`); test round 3 passed (`reports/test-3.md`), pages looked at, OC-5 repeated; review round 3 of the whole feature approved (`reports/review-3.md`), its minor findings fixed (`reports/implement-10.md`); test round 4 passed (`reports/test-4.md`); review round 4 approved without findings (`reports/review-4.md`). AC-23 confirmed by the user. **Done**; left: the merge into `main`, only with the go-ahead of the user. AC-23 again on the new build. T-11: ADR 0005, ADR 0002 and 0003, `CLAUDE.md`, the rules and `overview.md` are done.
- Decisions behind the spec (user, 2026-12-22 and 2026-12-23):
  1. One spec for the whole UI (not split into series and results).
  2. MudBlazor; as much of its built-in functionality as possible; own components only for the map and the player.
  3. UI structure: folders by feature, one typed API client, state in the page or a small scoped service; no Fluxor, no MVVM.
  4. Menu: Sandbox (Run, Recordings) | Series (Start series, Executions) | Training (later, after Series) | Statistics (last; Series figures; dashboards later). English UI, glossary terms.
  5. Live run: its own mode, not a series; Host plays ahead at full speed, the UI follows at its own speed; on a failure the UI plays to the failing step and shows it. Can be extended later.
  6. The UI never shows exception details: code, step, TraceId; details stay in the log (ADR 0003 unchanged).
  7. Save of a live run = series of 1 episode with the same seed and recording.
  8. Progress by polling every 5 s; no SignalR for now.
  9. Steps are read from the server in pieces (future enemies, abilities, filtering of actions); the browser keeps only what it shows. No slider; one step back at a time and *Go to step* (a jump) are wanted. Starting a series or a live run from a step: not now (useful with several AIs).
  10. One live run at a time; a start while one runs is refused and shows the running one.
  11. Journal next to the map, newest on top; filters later.
  12. Request key (`Idempotency-Key`) for starting a series.
  13. Limits from code through `GET /api/options`; presets in the database (Default, save as preset, delete except the last).
  14. Paged lists: one shape `{ items, total }`, rules instead of a framework (no OData, Gridify, Sieve, GraphQL).
  15. Errors: reads retried, then a banner; commands not retried; texts by code; notifications with a history drawer, kept only in browser memory (persistence not even planned).
  16. Map in SVG layers (vision layer later, 0009); actor trail of the current turn.
  17. Series section only basic data; all analysis in Statistics; Series figures with expandable rows; minimal compare from ticked rows.
  18. Start series is a batch of several series (one per brain), same seed for all by default; recording block for the whole batch, off by default.
  19. Tests: unit tests and bUnit (behavior, not markup); e2e later, 0006 moves to the end of the queue.
- Own review of the draft against the code (2026-12-23), confirmed by the user:
  - corrected against an approved spec: an empty *Threads* at a resume keeps the number of the series (spec 0007, requirement 12; `Series.Resume`), it does not go back to `appsettings.json` as agreed in the discussion;
  - missing and added: `GET /api/live-runs/current`, the cell of the actor in every step, locked rows and the life of a request key in a batch, one common seed for rows sent later, dropping a deleted recording from memory, ids of live runs that are never repeated, repeated save, options and presets without a database;
  - figures are polled only for series whose counters changed; the comparison is read once and has *Refresh*;
  - the three feasibility checks were done in Edge and are closed.

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|
| TD-1 | 1 | minor | Run keeps showing a live run that Host no longer has after a lost answer to a start, for up to 5 seconds (`ShowCurrent(null)`) | fixed |
| TD-2 | 1 | minor | Journal lines can stay *not available* until the next scroll or step, after two answers at an unlucky moment (`Journal.GetLinesAsync`) | fixed |
| TD-3 | 1 | minor | After a jump in a running live run the shown step can be greater than the number of steps (`EpisodePlayer.JumpAsync`) | fixed |
| RV-1 | 1 | minor | The *Resume* dialog reads the options without `needsDatabase: false`, so it removes the bar while the database is away | fixed |
| RV-2 | 1 | minor | ADR 0004 does not mention two exceptions decided in the plan: queries on what is kept in memory, a start that returns also seed and created | fixed |
| RV-3 | 2 | minor | When the read of one piece is refused, the journal also loses the lines that the browser still has (`Journal.GetLinesAsync`) | fixed |
| RV-4 | 2 | minor | ADR 0004 said that a viewed recording has no store | fixed |
| RV-5 | 3 | minor | *Previous* can skip a recording when it goes to another page of the list while the series runs (`RecordingPages.ReadNeighbourAsync`) | fixed |
| RV-6 | 3 | minor | `NullReferenceException` when the series is taken out of the address of Recordings while an answer arrives (`RecordingsPage.ReadChosenAsync`) | fixed |
| RV-7 | 3 | minor | The text of a live run that is gone does not name a cancel (`ErrorTexts`) | fixed |
| RV-8 | 3 | minor | The glossary knows *Cancel* and *Stop* only for a series | fixed |
| TD-4 | 4 | minor | *Previous* can skip recordings when at least 41 earlier ones are saved around the click; needs a series with 42 threads or more (`RecordingPages.ReadPageOfAsync`) | minor-left |

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|
| AC-23 | Start a live run (for example 30x30, 5 steps per second), watch it, step back, click in the journal. Then open a recording and do the same. Expected: map, trail and journal are easy to follow | confirmed 2026-12-23 |

## Blocker
- None.

## Log
- 2026-12-22: discussion started (before `/architect`, notes kept outside the repository while 0008 was implemented)
- 2026-12-23: 19 decisions agreed; trial build passed; `/architect` typed; first full draft written
- 2026-12-23: draft reviewed by the Architect on the wish of the user, corrected; second trial closed the feasibility checks
- 2026-12-23: the user confirmed the rule for *Threads* at a resume and the draft; handed to external review, round 1
- 2026-12-23: review round 1 decided: 11 accepted, 3 partly (`reports/spec-review.md`); spec updated
- 2026-12-23: spec approved by the user; 0006 moved to the end of the queue
- 2026-12-23: preflight passed: no FAIL; WARN for the Compose database (not started), ports and Playwright (not there yet)
- 2026-12-23: plan written (three parts: backend, series and statistics screens, live run and player), waiting for the user
- 2026-12-23: the user approved the plan and was told about the measurement OC-5 (last step of the test round, about 6 minutes); implementation started
- 2026-12-23: T-1 and T-2 done, 733 unit tests green; deviations accepted (PresetSettings, RecordingList already with total, checks of key length and U+0000 in the domain)
- 2026-12-23: T-3 and T-4 done, 826 unit tests green. Decided: `GET /api/options` has no limits of a preset name (requirement 20 does not list them), the form shows the 400 of the server
- 2026-12-23: T-5 and T-6 done, 916 unit tests green; deviations accepted. To look at with T-10: on the Run page without a database the bar can flicker, because reads that need no database remove it
- 2026-12-23: T-7 and T-8 done, 968 unit tests green; deviations accepted. Decided: a second *Run* skips a row that is not confirmed and sends the rows after it (requirement 14, last but one point)
- 2026-12-23: looked at Executions, Start series and Series figures in the browser, no defects. For the final summary: the published Host (`dotnet publish`) answers `/` with 404, because index.html is missing in its static web asset endpoints; the same on `main` without this feature, publishing is in no spec yet
- 2026-12-23: T-9, T-10 and T-11 done, 1,032 unit tests green; deviations accepted. Reading of requirement 4, to be confirmed by the user in the final summary: after a read that needs the database has failed, only such a read removes the bar
- 2026-12-23: looked at Run and Recordings; one fix: the settings of Run collapse, the whole map is visible without scrolling (1,037 unit tests green). Test round 1 started
- 2026-12-23: test round 1 passed: 1,203 tests green, OC-1 to OC-5 passed, measurement in `reports/test-1.md`; review round 1 started
- 2026-12-23: review round 1: approved, no blocker or major finding
- 2026-12-23: the Architect decided to fix the 5 minor findings now, while the user is away (small, on the feature branch, can be reverted); the user was asked and has not answered yet
- 2026-12-23: the 5 minor findings fixed, 1,097 unit tests green; test round 2 started. The implementer deleted the scratch folder of the Architect by mistake (look copy, scripts of OC-5); rebuilt by the Architect, nothing of the repository was affected
- 2026-12-23: test round 2 passed: 1,209 tests, all findings fixed, OC-5 repeated without a relevant difference; review round 2 started
- 2026-12-23: review round 2: approved, 2 minor findings; RV-4 fixed at once (text only, after the reviewed commit)
- 2026-12-23: AC-23, remarks of the user so far: (1) *Stop* on Run is always disabled. It works as requirement 7 says (active only while Host plays; Random ends in milliseconds), but the page does not make clear that the playback is stopped with *Pause*. Proposal of the Architect: show *Stop* only while Host plays, and say in the progress line that Host has played the steps; waiting for the answer. Seen by the Architect on the screenshot and confirmed at 2560 x 1270: the journal is about 800 px away from a 10 x 10 map (`.player-map` takes 3/5 of a wide window, a cell is at most 64 px); to be fixed in the same round, with RV-3
- 2026-12-23: AC-23, more remarks of the user:
  - *Stop*: agreed that it stops the simulation in Host; the page has to say so (*Stop simulation*, shown only while Host plays; *Host has played 496 steps, ...*). No change of the spec.
  - The journal is well visible (the screenshot was cut by the user): its place is not changed.
  - Wanted: *Cancel* on Run, which ends the live run and goes back to the empty page. Proposed for requirements 6, 7, 19 and a new AC-37: `DELETE /api/live-runs/{id}` (204, 404), stops a running one, Host forgets it, the settings are open with their values, no confirmation. Needs the spec to be reopened by the user; not approved yet.
  - Wanted: seconds between turns in the player. Proposed for requirement 11 and a new AC-38: *Pause between turns, s*, 0 to 10 in steps of 0.5, default 0, no effect with *As fast as possible*. Not approved yet.
  - The format of a seed is not clear: an example in every seed field (Run, common seed and row seed of Start series), a whole 64-bit number. No change of the spec.
  - All of it goes into one fix round, together with RV-3.
- 2026-12-23: the user approved *Pause between turns* (both speeds can be changed while it plays) and *Cancel* as proposed above. Open: the user sets the spec to `draft`; whether the reading of requirement 4 (only a read that needs the database removes the bar after such a read has failed) is written into the spec
- 2026-12-23: the user asked what *Figures* means and why the link of a series shows all series. Proposed for requirements 16 and 17, not approved yet: the name *Series statistics* in the UI, and the link from the card of a series opens the page with the details of that series on top, the list below it
- 2026-12-23: the user rejected the name *Series statistics*. New proposal, not approved yet: the name *Figures* stays, only the link from the card of a series changes (details of that series on top)
- 2026-12-23: decided by the user (requirements 16 and 17): the link *Figures* in the card of a series becomes *Compare with...*; it opens Series figures with that series already ticked, the user ticks the others and compares. The page says which series is ticked, because it can be on another page of the table. The name of the page stays
- 2026-12-23: wanted by the user (requirements 16 and 19): Executions shows either the series started as a batch (default) or the single runs, with a switch; no *All*. Proposed details, not approved yet: *Batches* / *Single runs*; a single run is a live run saved with *Save* (known by the request key `live:...`, no migration), not every series of 1 episode; the filter is in `GET /api/series`, because the list is paged; the other button shows a mark when a series there is running, queued or interrupted, because all share one queue; *Stop all* still covers both
- 2026-12-23: remark of the user (requirement 13): the list on Recordings takes too much room (at 1700 px it has 637 px, the map 534 px). Proposed, not approved yet: before a recording is chosen, the table over the full width; after it, one line on top (episode, outcome, turns, steps) with *Previous*, *Next* and a button that opens the table with its pages as a drop-down; the player gets the full width as on Run
- 2026-12-23: decided by the user (requirement 17): Series figures has pages of 30 instead of 10. The figures of a page are read in up to 3 requests of at most 10 ids, so the limit of spec 0008 stays; the comparison stays at 2 to 10 series
- 2026-12-23: the user wants to change the API instead of 3 requests, with a parameter for the number of series. Proposed, not approved yet: `take` of `GET /api/series` exists already (1 to 100); `GET /api/statistics` takes up to 100 ids instead of 10 (changes requirement 3 and the API table of spec 0008, to be written into spec 0005); the comparison in the UI stays at 2 to 10
- 2026-12-23: Series figures, final: 30 rows per page (user), `GET /api/statistics` takes up to 100 ids (the user asked to change the API; how is decided by the Architect), no parameter for the count. Open questions to the user: *Batches* / *Single runs*, the list on Recordings, the reading of requirement 4, and `status: draft` of the spec
- 2026-12-23: decided by the user (requirement 17), replaces the two entries above about the figures request: Series figures shows only `Completed` series. Read as: Stopped, Failed, Interrupted, Queued and Running are not shown there; Executions still shows all. Their figures never change, so the page needs one request, `skip` and `take` (30 rows), which gives the rows with their figures; no polling, read when it is opened, when the page changes and with *Refresh*. The request by ids stays only for the comparison (2 to 10), so its limit of 10 from spec 0008 stays. *Compare with...* only in the card of a `Completed` series
- 2026-12-23: decided by the user (requirements 16 and 19): Executions has *Batches* (default) and *Single runs*. A single run is every series of exactly 1 episode, also one from Start series (not only a saved live run, as the Architect had proposed). Filter in `GET /api/series` by the number of episodes; the mark on the other button and *Stop all* for both lists as proposed
- 2026-12-23: the entry above about *Single runs* was too early, the user had not decided. The user now wants to separate by purpose: runs made to be watched, and series (also those of 1 episode); a run to be watched can get conditions of its own later. Name of the user: *Presentation run*; the Architect proposes *Live runs*, the term of the glossary. Not decided yet
- 2026-12-23: decided by the user (requirements 16 and 19): Executions has *Series runs* (default) and *Live runs*, separated by where they were started: *Live runs* are the live runs saved from Run, *Series runs* everything from Start series, also a series of 1 episode. No *All*. A mark on the other button when something there is running, queued or interrupted; *Stop all* covers both. Still open: the list on Recordings, the reading of requirement 4, `status: draft` of the spec
- 2026-12-23: decided by the user (requirement 13): before a recording is chosen, the table over the full width; after it, one line on top (episode, outcome, turns, steps) with *Previous*, *Next* and *Back to recordings*, and the player over the full width. *Back to recordings* shows the table again on the same page of it. The open episode is part of the address, so Back of the browser and a reload work too (detail of the Architect). The complete list was sent to the user for one approval, with the reading of requirement 4
- 2026-12-23: text of the seed fields: placeholder *e.g. 12345*, below it *Any whole number, up to 19 digits; empty: drawn by Host* (the user took the example for a limit of 5 digits)
- 2026-12-23: the user approved the complete list of 10 changes as a change of this spec, with the reading of requirement 4 and the text of the seed fields. Left before the work starts: the user sets the spec to `status: draft`
- 2026-12-23: the user approved the changes and allowed the Architect, in words and for this one change, to reopen the spec, write the approved 10 points into it and set it to approved again. Approval commit of the changed spec: `708e735`. `reviewed commit` is emptied, because the spec was reopened (the last complete review was `f2fb976`). Next: plan of part D, implementation, test round 3, review round 3
- 2026-12-23: T-12 to T-15 done, 1,209 unit tests green, RV-3 fixed in T-13. D-27 corrected by the Architect: at a new turn the wait is the longer of the pause and the time of a step. Deviations accepted, one against D-28: *Previous* and *Next* are buttons, because a link always adds an entry to the history of the browser. Found on the way and fixed by the Architect: the labels of small maps were cut off on the left (inherited `letter-spacing`)
- 2026-12-23: test round 3 passed: 1,333 tests, no defects, OC-1 to OC-5 passed (`reports/test-3.md`); review round 3 of the whole feature started
- 2026-12-23: review round 3 of the whole feature: approved, 4 minor findings (R-5 to R-8 in `reports/review-3.md` are RV-5 to RV-8). RV-8 fixed by the Architect; RV-5 to RV-7 are fixed now, because they are small and RV-6 can stop the page. The user can do AC-23 meanwhile: the build on port 5091 (`616f2fc`) has everything that was approved
- 2026-12-23: RV-5 to RV-7 fixed, 1,223 unit tests green; the user was asked for AC-23 on the build `616f2fc`; test round 4 started. Decided by the Architect: *Previous* and *Next* inside a shown page open the neighbour that the page shows, without a read; a recording saved in the last 5 seconds can be skipped so while the series runs
- 2026-12-23: test round 4 passed: 1,340 tests; TD-4 left (cannot happen with fewer than 42 threads); review round 4 of the changes since `b1ddd84` started
- 2026-12-23: review round 4: approved, no new finding. TD-4 also depends on `Series:FailedEpisodesLimit` (default 10): it needs *threads - 1 + limit* of at least 41. Everything but AC-23 is finished; waiting for the user
- 2026-12-23: the user has tried the new build and likes it: AC-23 confirmed. Three wishes go into a later spec, not into this feature (user): speed and pause before the start of a live run; the series of a comparison from the lowest id to the highest; more compact rows on Start series. They are collected in spec 0010 (`0010-ui-improvements`, on `main`)
