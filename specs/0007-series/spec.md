---
id: 0007-series        # <feature>: folder name; dependencies live only in specs/queue.md
status: approved          # draft | approved
approved: 2026-12-21   # date, set by the architect only after the user's explicit approval
---
# Series: many episodes in the background

## Problem
Feature 0004 runs one episode, which says little about a brain. The user wants to start a series of up to a million episodes, follow it, stop or remove it, and not lose hours of work when the computer goes down. Results and recordings (0008) and the UI (0005) are built on this.

## Scope
- In scope:
  - Tables for series and episode results; a queue of series in the database.
  - A background worker that runs one series at a time, its episodes in parallel.
  - API: start, list, one series with its progress, stop, stop all, resume, cancel.
  - Failed episodes, interruption and resuming.
  - Series and episode ids in the log lines.
- Out of scope:
  - SignalR and every screen, including the warning before a cancel (feature 0005). Agreed for 0005: the tab of a series is updated every minute. To decide in 0005: after a start without an answer the UI reloads the list, or sends a request id so that a repeated start cannot create a second series.
  - The event bus and its events (feature 0008, with Statistics as the first receiver); results of single episodes in the API, statistics, recordings, series from a saved state (feature 0008).
  - Several series at the same time; priorities; changing the order of the queue; several Host instances on one database.
  - Training runs.

## Requirements
1. **Series.** N episodes with the same settings (requirement 3 of spec 0004). Every episode has its own seed, so its own map.

   | Setting | Default | Limits |
   |---|---|---|
   | Number of episodes | none, required | 1 to 1,000,000 |
   | Episode settings: width, height, block share, turns, speed, brain | as in spec 0004 | as in spec 0004 |
   | Series seed | a random one, returned to the caller | any 64-bit signed integer |
   | Threads (episodes at the same time) | the value of `appsettings.json` (requirement 12) | 1 to the number of logical processors |

   The limits of the episode settings are defined in one place, in Simulation.
2. **Seed of an episode.** Episodes have numbers from 1. The seed of episode *n* is output *n* of SplitMix64 started with the series seed, all in 64-bit arithmetic that wraps around: `z = seed + n * 0x9E3779B97F4A7C15`; `z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9`; `z = (z ^ (z >> 27)) * 0x94D049BB133111EB`; `z ^ (z >> 31)`, with unsigned shifts; the 64 bits are read as a signed number. It depends only on the series seed and the number, not on the order of execution. Two episodes of a series never have the same seed; their maps are generated independently and can still be equal, above all on small grids. The same series seed and settings give every brain the same maps.
3. **States.**

   | State | Meaning | Stop | Resume | Cancel |
   |---|---|---|---|---|
   | `Queued` | accepted, waits for its turn | -> `Stopped` | - | yes |
   | `Running` | its episodes are being run | -> `Stopped` | - | yes |
   | `Stopped` | stopped by the user, results kept | - | -> `Queued`, at the end of the queue | yes |
   | `Interrupted` | was `Running` when Host or the database went down | -> `Stopped` | -> `Queued`, keeps its first place | yes |
   | `Completed` | all episodes are done | - | - | yes |
   | `Failed` | stopped because of errors, with the reason | - | - | yes |

   A command marked "-" changes nothing and is a typed error (409).
4. **Queue.**
   - A series is saved as `Queued` before its id is returned. An accepted series is not lost.
   - One series runs at a time, in the order of the queue. The place in the queue is its own saved number, not a time or the id: a resumed `Stopped` series goes behind newer ones.
   - An `Interrupted` series holds the queue: the series behind it, also new ones, stay `Queued` until it is resumed and ends, or is stopped or cancelled.
   - A new or resumed series starts without waiting for a polling interval when nothing runs or holds the queue.
   - All commands and the worker's choice of the next series take effect one after another, never interleaved. The time in which a running series is brought to a stop belongs to the command that stops it. After a series was stopped or cancelled nothing more is run or saved for it.
5. **Running.**
   - Episodes run in parallel, up to the threads of the series.
   - Results are saved in batches, one save at a time. A save starts when 1,000 results wait or 1 second after the oldest waiting one, whichever comes first, as soon as the previous save has ended. During a save up to 1,000 more results may wait; then no new episode starts. So at most 2,000 results plus one per thread are in memory. Steps are not kept.
   - One transaction saves the results of a batch, the counters and the running time. The last batch of a run and the new state of the series are one transaction too, so a series with nothing left to do is never found as `Running`.
   - While a series runs, its counters and running time are saved at least every 10 seconds, also when no episode ended.
   - Saved per episode: series, number, outcome, turns, steps, blocked steps. A series has at most one result per number, guaranteed by the database.
6. **Resuming.** Only episodes without a saved result are run, with the same seeds. So a crash costs at most the episodes in progress and the results not saved yet. A series that was stopped or interrupted and resumed ends with the same episode results as one that ran through, when the code did not change, the brain is deterministic and no episode failed.
7. **Interruption.**
   - Nothing resumes a series except the user: a series that took the computer down must not do it again at every start.
   - When the worker starts, before it runs anything, a series that is `Running` in the database becomes `Interrupted`. This covers a crash and a normal shutdown. On a normal shutdown running episodes are cancelled and finished results are saved first. When only `Queued` series exist, the queue goes on.
   - Host starts without a database (spec 0002). Until the step above is done, all commands are answered with 503; reading works as soon as the database does. The worker tries again every 5 seconds. A database without the tables of this feature is handled in the same way; Host never creates them.
   - *Database lost*: any error of the database while a series runs, or no answer to a save within 30 seconds. The episodes are cancelled and everything unsaved is dropped. The worker then does the same as after a start and trusts only what is saved: a series still `Running` becomes `Interrupted`; one whose last transaction was saved without the worker hearing of it stays as it was saved. This is not a failed episode and never makes a series `Failed`.
8. **Failed episodes.** An exception that ends an episode is a failed episode, also an `OperationCanceledException` that did not come from cancelling this episode. Losing an episode is not a failure: *won* and *lost* are both valid results.
   - It has no saved result, only the counter of the series grows; the other episodes go on.
   - Failures are counted one after another. When the counter reaches the limit (10 by default), the running episodes are cancelled, further failures are neither counted nor logged as failed episodes, and the series becomes `Failed`. Valid results that are already there are saved.
   - A series that has no episodes left and no valid result at all, over all its runs, is `Failed` too. Otherwise it is `Completed` with the number of failed episodes.
   - Resuming runs the failed episodes again; the command sets the counter and the error code back.
   - The series stores why it failed: a reason code, and the error code of the last counted failure (a general code when the exception has none). The text of an exception is only in the log, never in the database or the API.
   - A failure of the worker itself that is neither an episode nor the database makes the series `Failed` with its own reason code, and the worker goes on with the queue. If that cannot be saved, the database is lost (requirement 7).
9. **Stop and cancel.**
   - Stop: no new episode starts, running ones are cancelled, finished results are saved, the series becomes `Stopped`. If it turns out that nothing is left to do or the limit of failures is reached, the series ends as `Completed` or `Failed` by requirement 8 and the answer is 409. (By spec 0004 an episode is finished when its last step was applied.)
   - Cancel: running episodes are cancelled, then the series and all its results are deleted from the database in one transaction, whatever state it reached. Afterwards the series is not found (404). Its earlier log lines stay until the log file is removed as usual.
   - Stop all: the running, the interrupted and all queued series become `Stopped` in one operation; no series behind the running one starts in between. A running series that ends by itself at that moment keeps its result, the others are stopped. Afterwards nothing runs until the user resumes a stopped series or starts a new one. Stopped series are resumed one by one, so the user chooses the order. With nothing to stop it changes nothing and is not an error.
   - Stop, stop all and cancel answer when they are done, not when they are accepted. After a stop or cancel of one series the queue goes on.
   - A command has happened when its transaction is saved. An error answer of ours (400, 404, 409, 503 before the transaction) means that nothing changed. If the connection or the database is lost during a command, the caller cannot know; it reads the list of series before it tries again. Start has no protection against a repeated request: a second series is visible in the list and can be cancelled.
10. **Progress.** Read from the database: state; episodes in total, done, left, won (*exit reached*), lost (*turn limit reached*), failed; running time; speed; time left; created, first started and ended times; seed; settings; threads; the reason of a failure. With a database that answers normally it is about 1 second old.
    - Saved results = won + lost; done = won + lost + failed; left = total - done.
    - Running time: whole seconds over all runs of the series, up to the last save. Waiting in the queue, being stopped or interrupted and the time after a crash do not count.
    - Speed, episodes per second: the episodes that ended in the latest run (won, lost and failed), divided by the running time of that run. Empty when none ended.
    - Time left, seconds: left / speed, rounded up; only while `Running` and with a speed.
    - *First started* never changes. *Ended* is set by `Completed` and `Failed` only.
11. **API.** JSON, DTOs in `AiSandBox.Api.Dtos`, validated with FluentValidation in Host.

    | Request | Success |
    |---|---|
    | `POST /api/series` | 201, id and seed |
    | `GET /api/series?skip=&take=` | 200, highest id first, with progress; `skip` from 0, default 0; `take` 1 to 100, default 20 |
    | `GET /api/series/{id}` | 200, progress |
    | `POST /api/series/{id}/stop` | 204 |
    | `POST /api/series/stop` (stop all) | 204 |
    | `POST /api/series/{id}/resume`, body optional: threads | 204 |
    | `DELETE /api/series/{id}` (cancel) | 204 |

    - Errors are `ProblemDetails` with a code of `ErrorCodes`: 400 with the field names, also for a body or number that cannot be read; 404 unknown series; 409 not possible in this state; 503 database not ready.
    - The id is a number that the database gives (1, 2, 3...), short enough to say and to search in the log. Numbers can be missing.
    - Host makes the random series seed when the request has none. Seeds keep all their 64 bits in JSON.
12. **Threads and configuration.** `appsettings.json`, section `Series`: `Threads` (12) and `FailedEpisodesLimit` (10). A change applies to a series that starts or resumes afterwards, without a restart.
    - Threads given in a request must be within the limits of this computer, otherwise 400. They are kept for the series, also for a resume without a number; a resume with a number replaces them.
    - Without a number in any request the value of `appsettings.json` is taken each time the series starts to run, not when it is accepted. Until then the API shows no threads; afterwards the number really used.
    - At that moment a number above the logical processors (from the settings, or kept from before the computer changed) is lowered to them with one `Warning`, so the committed 12 works on a smaller computer. Settings below 1 are lifted to 1 in the same way.
13. **Logging** (rule of feature 0003).
    - Every line written inside an episode, also from Decision, has the series id and the episode number as properties. Lines outside an episode, such as requests, do not get them from it.
    - `Information`: a series was accepted, started, resumed, completed, stopped, cancelled. The *cancelled* message is written after the deletion and has id, settings, seed and counters; if Host dies in between it is missing. `Warning`: a series became `Interrupted`; the database was lost (once per loss, not at every try) and is back. `Error`: every counted failed episode, with the exception, its seed and the settings, so at most `FailedEpisodesLimit` per run; a series became `Failed`.
14. **Boundaries.** Host has the controllers, the validators and the hosted service; Simulation runs the series and owns the tables (schema `simulation`, one migration). Host reaches it only through `Contracts/`. Commands and queries follow ADR 0004. The domain owns the transitions of requirement 3.
15. **Docs.**
    - `docs/architecture/glossary.md`: series (changed), the states, stop, stop all, cancel, resume, series seed, episode number.
    - ADR 0003: recovery (the user resumes, not the worker; the reason), results saved in batches, no `Cancelled` state; "Series lifecycle" and "Failed episodes" leave "Still open"; the event bus, statistics consistency, step buffer and recording items name 0008, progress volume is decided (no messages per step for a series). ADR 0002: SignalR progress comes with 0005.
    - `docs/architecture/overview.md`: the flow of a series, what exists after this feature.
    - `.claude/rules/host-api.md` and `.claude/rules/simulation.md`: the same decisions; events come with feature 0008.

## Acceptance criteria
Tests use a decision service of their own where they must hold back, fail or script an episode. No test waits with a fixed delay. "Database tests" are in `AiSandBox.IntegrationTests` (Testcontainers).

- AC-1 [test]: Given the series seeds 1234567, 0 and -1, when the seeds of episodes 1 to 3 are derived, then they are `6457827717110365317, 3203168211198807973, -8629252141511181193`; `-2152535657050944081, 7960286522194355700, 487617019471545679`; `-1956407806741107680, -1612297016619662647, 4048727598324417001`. Episode 1 of the smallest and the largest seed gives `5196802822362493915` and `3055647633038352039`, episode 1,000,000 of 1234567 gives `7247091933065015275`.
- AC-2 [test]: Given the real Host, database and Random brain, when a series of 200 episodes is started, then the answer is 201 with id and seed, it ends as `Completed`, 200 results with the numbers 1 to 200 are saved, won + lost = 200, and each result equals the one of feature 0004 for the derived seed.
- AC-3 [test]: Given the same settings and seed, when a series runs with 1 thread and with 8 (the number of processors is replaced in the test), then the saved results are equal by episode number.
- AC-4 [test]: Given 4 threads and episodes held back by the test, when a series runs, then exactly 4 episodes are in progress.
- AC-5 [test]: Given each setting just outside its limits, an unknown brain, or a missing number of episodes, when a series is started, then the answer is 400 with the name of the field and nothing is saved. Each limit value is accepted, and omitted settings get their defaults.
- AC-6 [test]: Given series A is held back while it runs, when B and C are started, then both are `Queued`; after A ends B runs, then C.
- AC-7 [test]: Given a running series with finished and held back episodes, when it is stopped, then it is `Stopped`, every finished episode has its result, the held back ones have none, and the next series starts. When it is resumed, it is behind the series already queued, also behind newer ones, runs only the missing episodes, and its results equal those of an uninterrupted series.
- AC-8 [test]: Given a series in each of the six states, when it is cancelled, then the answer is 204, neither the series nor any result is in the database, `GET` gives 404, there is one *cancelled* message with id, settings, seed and counters, and other series are untouched. A cancelled running or interrupted series lets the queue go on. Given a cancel while a batch is being saved, then nothing of the series is saved afterwards. Given a deletion that fails, then the series is still there and there is no *cancelled* message.
- AC-9 [test]: Given each pair of state and command marked "-" in requirement 3, when the command is sent, then the answer is 409 with a code and nothing changes. For an unknown id every command and `GET` give 404.
- AC-10 [test]: Given a series that is `Running` in the database with some results, and one `Queued` behind it, when Host starts, then the first is `Interrupted` and no episode of either runs, also not of a series started afterwards. When the first is resumed with 2 threads, it runs only the missing episodes with 2 threads, then the second runs. When it is stopped or cancelled instead, the second runs. Given only `Queued` series, when Host starts, then they run.
- AC-11 [one-off]: Given a series running in a real Host process, when the process is killed, started again and the series resumed, then it ends as `Completed` with one result per number, equal to those of an uninterrupted series with the same seed.
- AC-12 [test]: Given a normal shutdown of Host during a series, when Host starts again, then every episode that ended before the shutdown has its result and the series is `Interrupted`.
- AC-13 [test]: Given a brain that throws for 3 chosen episodes of 50, when the series runs, then it is `Completed` with 47 results and 3 failed, and there are 3 `Error` messages with the exception, series id, episode number and seed.
- AC-14 [test]: Given a brain that always throws, at the same moment on several threads, and 1,000 episodes, when the series runs, then it is `Failed` with exactly 10 failed episodes, a reason code and an error code, and there are exactly 10 messages of failed episodes and one of the failed series; the API and the database do not contain the text of the exception; the next series starts. With 5 episodes it is `Failed` too. With the limit set to 3 all three numbers are 3. Results that were valid before the limit are saved.
- AC-15 [test]: Given a stopped series with 3 failed episodes, when it is resumed with a brain that works, then the failed episodes are run again and it is `Completed` with 0 failed. Given 50 episodes with 49 results, when the last one fails after a resume, then the series is `Completed` with 1 failed. A series in which every episode is lost is `Completed`. A brain that throws its own `OperationCanceledException` gives a failed episode.
- AC-16 [test]: Given Host started without a reachable database, and separately with a database without the tables, when any command or `GET` is sent, then the answer is 503. When the database becomes reachable or is migrated, then a new series runs without a restart of Host. Given the worker is held back before it has looked for a `Running` series, then a command gets 503 and changes nothing.
- AC-17 [test]: Given a running series with results and failures, when the database is stopped and started again, then the series is `Interrupted`, not `Failed`; its won and lost equal its saved results; after a resume it is `Completed` with one result per number. Given a last transaction that was saved but reported to the worker as lost, then the series stays `Completed`. Given a save that gets no answer, then after the limit of 30 seconds (controlled clock) the series is treated in the same way.
- AC-18 [test]: Given a controlled clock, when results arrive continuously, then a save starts 1 second after the oldest waiting one, and at once with 1,000. Given a save that is held back and 4 threads, then at most 2,004 results are in memory, no new episode starts, and after the release all of them are saved once. Given a long episode and no result, then the running time is saved at least every 10 seconds.
- AC-19 [test]: Given a controlled clock and 100 episodes: a first run of 10 s with 40 results, a stop, 1 hour of waiting, a resume, 5 s with 10 more. Then the running time is 15, the speed 2, the time left 25. Before the first episode ends speed and time left are empty. After a crash and an hour of downtime the running time is the last saved one.
- AC-20 [test]: Given the last step of the last episode is applied and its save is held back, when a stop comes, then the answer is 409 and the series is `Completed` with all results. Given a stop before that step, then it is `Stopped` with this episode missing. Given a stop when the last open episode has just failed within the limit, then it is `Completed`. The same with a shutdown of Host instead of the stop: it is `Completed` after the start in the first and third case.
- AC-21 [test]: Given two episodes in parallel and `Debug` on, when they run, then every line of Simulation and Decision written inside them has the series id and the number of its own episode; the line of a request at the same time and the lines of the next series do not have them.
- AC-22 [test]: Given 12 threads in the settings and 4 logical processors (replaced in the test), when a series without a number starts, then it uses 4 and one `Warning` is logged; a request with 5 gets 400. A setting changed while a series runs and another waits applies to the waiting one only. A series started with 3 and resumed without a number uses 3, with 2 it uses 2.
- AC-23 [test]: Given 25 series, when the list is read with and without `skip` and `take`, then the order, the defaults and the limits follow requirement 11. An id or a body that cannot be read gives 400; a resume without a body works. The smallest and the largest 64-bit seed come back unchanged.
- AC-24 [test]: Given a held back running series and two queued ones, and separately an interrupted series with one queued behind it, when all are stopped, then every one is `Stopped`, the finished episodes of the running one have their results, no episode of a queued one ran, and completed series are unchanged. A series started afterwards runs. Two stopped series run in the order in which they are resumed. A second stop all changes nothing. Given the running series is held back while it is being stopped and the user resumes another one meanwhile, then the resume takes effect after the stop all.
- AC-25 [one-off]: Given a Release build, the default settings and one fixed seed, when series of 100,000 episodes run after a warm-up with 1, 12 and all threads (as far as the computer has them), then the report has for each the episodes per second with map generation, the processor load, the peak working set of the process and the share of the time in which a save was running. The peaks with 10,000 and 100,000 episodes, each in a new process, differ by less than 50 MB. A resume of a series of 1,000,000 with few missing episodes is measured too.
- AC-26 [one-off]: Given the solution, when it is built and `engineering/check-references.ps1` runs, then there are 0 warnings, 0 errors, no violations and no pending model changes; the migration applies to an empty database and to one from feature 0002, whose migration history is kept; a second run applies nothing.
- AC-27 [test]: Given a fault of the worker outside any episode, when it happens, then the series is `Failed` with its own reason code and the next series runs. Given the database is lost at the same time, then the series is `Interrupted` when it is back.

## Constraints and assumptions
- Constraints:
  - One user and one Host per database (`docs/product-vision.md`). A second Host would mark the running series of the first as `Interrupted`.
  - The results of 1,000,000 episodes take about 100 MB in the database.
- New package: `FluentValidation` 12.2.0 in Host (chosen in ADR 0003, license Apache-2.0 according to the package). It is used without its deprecated ASP.NET integration.
- Trial build: passed 2026-12-21 on a copy of the repository, SDK 11.0.101: Host with FluentValidation 12.2.0, a validator and a `BackgroundService`. 0 warnings, 0 errors. No new projects.
- Verified 2026-12-21 with a throwaway program (EF Core on the Npgsql provider 11.0.0, a separate `postgres:18` container on the development computer):

  | What | Result |
  |---|---|
  | Saving results one by one, one transaction each | 240 per second |
  | EF Core, batches of 1,000 | 22,000 per second |
  | Npgsql `COPY`, batches of 1,000 | 110,000 per second |
  | Reading the numbers of 1,000,000 saved episodes | 0.3 s |
  | Deleting a series with 1,000,000 results (cascade) | 0.3 s |

  So one save per episode, as ADR 0003 describes it, would make the database the limit; batches are needed. The plan starts with EF Core; `COPY` replaces it only if AC-25 shows that saving limits a series.
- Verified: the seeds of AC-1 come from a separate JavaScript version of SplitMix64; the ones for 1234567 are the commonly published test values.
- The step results of spec 0004 are used as they come and not kept. Spec 0004 still names 0007 for the event bus; it moved to 0008.
- Assumption: an episode reacts to a cancellation quickly, because spec 0004 checks it between steps and passes it to the brain. So stop and cancel can answer when they are done.
- Feasibility checks for the plan stage:
  - F1: a save that gets no answer (paused container, not only a stopped one) is given up after 30 seconds. Spec 0002 found that the driver can react much later than its time limit.
  - F2: the ids of requirement 13 reach the lines of Decision without a change of its contract.

## Open questions
- None. External review: `reports/spec-review.md`. The user saw the proposals of the draft, raised no objection and added *stop all* (2026-12-21).
