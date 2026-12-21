---
id: 0007-series        # <feature>: folder name; dependencies live only in specs/queue.md
status: draft          # draft | approved
approved:              # date, set by the architect only after the user's explicit approval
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
  - SignalR and every screen, including the warning before a cancel (feature 0005). Agreed for 0005: the tab of a series is updated every minute.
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
   | Threads (episodes at the same time) | the value of `appsettings.json` | 1 to the number of logical processors |

   The limits of the episode settings are defined in one place, in Simulation.
2. **Seed of an episode.** Episodes have numbers from 1. The seed of episode *n* is output *n* of SplitMix64 started with the series seed: `mix(seed + n * 0x9E3779B97F4A7C15)`. It depends only on the series seed and the number, not on the order of execution, and two episodes of a series never have the same seed. The same series seed and settings give every brain the same maps.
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
   - One series runs at a time, in the order of acceptance. An `Interrupted` series holds the queue: the series behind it, also new ones, stay `Queued` until it is resumed and ends, or is stopped or cancelled.
   - A new or resumed series starts without waiting for a polling interval when nothing runs or holds the queue.
5. **Running.**
   - Episodes run in parallel, up to the threads of the series. A resumed series can get another number of threads.
   - Results are saved in batches: at the latest 1 second after an episode ended or when 1,000 are waiting, whichever comes first, and always before the series leaves `Running`. The results of a batch and the counters of the series are saved in one transaction.
   - When the database is slower than the episodes, the episodes wait; the number of results in memory is limited. Steps are not kept.
   - Saved per episode: series, number, outcome, turns, steps, blocked steps. A series has at most one result per number, guaranteed by the database.
6. **Resuming.** Only episodes without a saved result are run, with the same seeds. So a crash costs at most the episodes in progress and the results not saved yet. A series that was stopped or interrupted and resumed has the same episode results as one that ran through, when the code did not change and the brain is deterministic.
7. **Interruption.**
   - Nothing resumes a series except the user: a series that took the computer down must not do it again at every start.
   - When the worker starts, before it runs anything, a series that is `Running` in the database becomes `Interrupted`. This covers a crash and a normal shutdown. On a normal shutdown running episodes are cancelled and finished results are saved first.
   - Host starts without a database (spec 0002). The worker tries again every 5 seconds until it can be reached.
   - When the database is lost while a series runs, its episodes are cancelled and the unsaved results dropped. When it is back, the series becomes `Interrupted`. Losing the database is not a failed episode and never makes a series `Failed`.
8. **Failed episodes.** An exception that ends an episode, other than a cancellation, is a failed episode. Losing an episode is not.
   - It has no saved result, only the counter of the series grows; the other episodes go on.
   - When the counter reaches the limit (10 by default), the running episodes are cancelled, later failures are not counted and the series becomes `Failed`. A series with no successful run of any episode also ends as `Failed`, so a series shorter than the limit cannot end as `Completed` with nothing done.
   - With fewer failures it ends as `Completed` with their number.
   - Resuming runs the failed episodes again and starts the counter from zero.
   - The series stores why it failed: a reason code, and the error code of the last failed episode (a general code when the exception has none). The text of an exception is only in the log, never in the database or the API.
   - A failure of the worker itself that is neither an episode nor the database makes the series `Failed` with its own reason code, and the worker goes on with the queue.
9. **Stop and cancel.**
   - Stop: running episodes are cancelled and have no result, finished results are saved, the series becomes `Stopped`.
   - Cancel: running episodes are cancelled, then the series and all its results are deleted in one transaction. Afterwards the series is not found (404). What remains is one log message with its id, settings, seed and counters.
   - Stop all: the running, the interrupted and all queued series become `Stopped` in one operation; no series behind the running one starts in between. Afterwards nothing runs until the user resumes a stopped series or starts a new one. Stopped series are resumed one by one, so the user chooses the order. With nothing to stop it changes nothing and is not an error. A series accepted at the same moment is either stopped too or runs normally.
   - Stop, stop all and cancel answer when they are done, not when they are accepted. After a stop or cancel of one series the queue goes on. If Host goes down before that, the command did not happen.
   - Whatever is saved first wins: when the last episode ended before a stop, the series is `Completed` and the stop is a 409. A cancel still deletes it.
10. **Progress.** Read from the database, so at most about 1 second old: state; episodes in total, done, left, won (*exit reached*), lost (*turn limit reached*), failed; running time over all runs of the series; average speed in episodes per second; estimated time left (only while `Running` and when a speed is known); created, first started and ended times; seed; settings; threads; the reason of a failure.
    - done = won + lost + failed; left = total - done.
    - The waiting time in the queue and the time while stopped or interrupted are not running time.
11. **API.** JSON, DTOs in `AiSandBox.Api.Dtos`, validated with FluentValidation in Host.

    | Request | Success |
    |---|---|
    | `POST /api/series` | 201, id and seed |
    | `GET /api/series?skip=&take=` | 200, newest first with progress; `take` 1 to 100, default 20 |
    | `GET /api/series/{id}` | 200, progress |
    | `POST /api/series/{id}/stop` | 200, no body |
    | `POST /api/series/stop` (stop all) | 200, the ids of the stopped series |
    | `POST /api/series/{id}/resume` (optional threads) | 200, no body |
    | `DELETE /api/series/{id}` (cancel) | 204 |

    - Errors are `ProblemDetails` with a code of `ErrorCodes`: 400 with the field names, 404 unknown series, 409 not possible in this state, 503 database not reachable. Nothing is queued on an error.
    - The id is a number that the database gives (1, 2, 3...), short enough to say and to search in the log.
12. **Configuration.** `appsettings.json`, section `Series`: `Threads` (12) and `FailedEpisodesLimit` (10). A change applies to a series that starts or resumes afterwards, without a restart. Threads above the number of logical processors are lowered to it with one `Warning`, so the committed 12 works on a smaller computer. A value below 1 is lifted to 1 in the same way.
13. **Logging** (rule of feature 0003).
    - Every line written while an episode runs, also from Decision, has the series id and the episode number as properties.
    - `Information`: a series was accepted, started, resumed, completed, stopped, cancelled, with its counters. `Warning`: a series became `Interrupted`; the database was lost (once, not at every try) and is back. `Error`: a failed episode, with the exception, its seed and the settings, so at most 10 per run; a series became `Failed`.
14. **Boundaries.** Host has the controllers, the validators and the hosted service; Simulation runs the series and owns the tables (schema `simulation`, one migration). Host reaches it only through `Contracts/`. Commands and queries follow ADR 0004. The domain owns the transitions of requirement 3.
15. **Docs.**
    - `docs/architecture/glossary.md`: series (changed), the states, stop, stop all, cancel, resume, series seed, episode number.
    - ADR 0003: recovery (the user resumes, not the worker; the reason), results saved in batches, no `Cancelled` state; "Series lifecycle" and "Failed episodes" leave "Still open"; the event bus, statistics consistency, step buffer and recording items name 0008, progress volume is decided (no messages per step for a series). ADR 0002: SignalR progress comes with 0005.
    - `docs/architecture/overview.md`: the flow of a series, what exists after this feature.
    - `.claude/rules/host-api.md` and `.claude/rules/simulation.md`: the same decisions; events come with feature 0008.

## Acceptance criteria
Tests use a decision service of their own where they must hold back, fail or script an episode. No test waits with a fixed delay. "Database tests" are in `AiSandBox.IntegrationTests` (Testcontainers).

- AC-1 [test]: Given the series seeds 1234567, 0 and -1, when the seeds of episodes 1 to 3 are derived, then they are `6457827717110365317, 3203168211198807973, -8629252141511181193`; `-2152535657050944081, 7960286522194355700, 487617019471545679`; `-1956407806741107680, -1612297016619662647, 4048727598324417001`.
- AC-2 [test]: Given the real Host, database and Random brain, when a series of 200 episodes is started, then the answer is 201 with id and seed, it ends as `Completed`, 200 results with the numbers 1 to 200 are saved, won + lost = 200, and each result equals the one of feature 0004 for the derived seed.
- AC-3 [test]: Given the same settings and seed, when a series runs with 1 thread and with 8, then the saved results are equal.
- AC-4 [test]: Given 4 threads and episodes held back by the test, when a series runs, then exactly 4 episodes are in progress.
- AC-5 [test]: Given each setting just outside its limits, an unknown brain, or a missing number of episodes, when a series is started, then the answer is 400 with the name of the field and nothing is saved. Each limit value is accepted, and omitted settings get their defaults.
- AC-6 [test]: Given series A is held back while it runs, when B and C are started, then both are `Queued`; after A ends B runs, then C.
- AC-7 [test]: Given a running series with finished and held back episodes, when it is stopped, then it is `Stopped`, every finished episode has its result, the held back ones have none, and the next series starts. When it is resumed, it is behind the series already queued, runs only the missing episodes, and its results equal those of an uninterrupted series.
- AC-8 [test]: Given a series in each of the six states, when it is cancelled, then the answer is 204, neither the series nor any result is in the database, `GET` gives 404, one `Information` message has its id, and other series are untouched. A cancelled running or interrupted series lets the queue go on.
- AC-9 [test]: Given each pair of state and command marked "-" in requirement 3, when the command is sent, then the answer is 409 with a code and nothing changes. For an unknown id every command and `GET` give 404.
- AC-10 [test]: Given a series that is `Running` in the database with some results, and one `Queued` behind it, when Host starts, then the first is `Interrupted` and no episode of either runs, also not of a series started afterwards. When the first is resumed with 2 threads, it runs only the missing episodes with 2 threads, then the second runs. When it is stopped or cancelled instead, the second runs.
- AC-11 [one-off]: Given a series running in a real Host process, when the process is killed, started again and the series resumed, then it ends as `Completed` with one result per number, equal to those of an uninterrupted series with the same seed.
- AC-12 [test]: Given a normal shutdown of Host during a series, when Host starts again, then every episode that ended before the shutdown has its result and the series is `Interrupted`.
- AC-13 [test]: Given a brain that throws for 3 chosen episodes of 50, when the series runs, then it is `Completed` with 47 results and 3 failed, and there are 3 `Error` messages with the exception, series id, episode number and seed.
- AC-14 [test]: Given a brain that always throws and 1,000 episodes on several threads, when the series runs, then it is `Failed` with exactly 10 failed episodes, a reason code and an error code; the API and the database do not contain the text of the exception; the next series starts. With 5 episodes it is `Failed` too.
- AC-15 [test]: Given a stopped series with 3 failed episodes, when it is resumed with a brain that works, then the failed episodes are run again and it is `Completed` with 0 failed.
- AC-16 [test]: Given Host started without a reachable database, when a series is started, then the answer is 503. When the database becomes reachable, then a new series runs without a restart of Host.
- AC-17 [test]: Given a running series, when the database is stopped and started again, then the series is `Interrupted`, not `Failed`; its saved counters equal its saved results; after a resume it is `Completed`.
- AC-18 [test]: Given results that arrive one at a time and a controlled clock, when 1 second has passed or 1,000 results wait, then a batch is saved. Given a save that is held back, then the results in memory stay under a fixed limit and no new episodes start.
- AC-19 [test]: Given a controlled clock, when a series runs, is stopped, waits and is resumed, then the running time, speed and time left follow requirement 10, without the waiting time. `Queued` has no speed and no time left.
- AC-20 [test]: Given a stop at the moment when the last episode ends, repeated in both orders, then the series is either `Completed` and the stop is a 409, or `Stopped` with at least one episode missing; never something else.
- AC-21 [test]: Given two episodes in parallel and `Debug` on, when they run, then every line of Simulation and Decision has the series id and the number of its own episode.
- AC-22 [test]: Given 12 threads in the settings and a computer with fewer logical processors (replaced in the test), when a series starts, then it uses their number and one `Warning` is logged. A changed value applies to the next series without a restart.
- AC-23 [test]: Given 25 series, when the list is read with and without `skip` and `take`, then the order, the default and the limits follow requirement 11.
- AC-24 [test]: Given a held back running series and two queued ones, and separately an interrupted series with one queued behind it, when all are stopped, then every one is `Stopped`, the answer has their ids, the finished episodes of the running one have their results, no episode of a queued one ran, and completed series are unchanged. A series started afterwards runs. Two stopped series run in the order in which they are resumed. A second stop all gives an empty list.
- AC-25 [one-off]: Given a Release build and the default settings, when a series of 100,000 episodes runs with 1, 12 and all threads, then the report has the episodes per second, the processor load, the largest memory use and the share of time spent on saving. The memory does not grow with the number of episodes: 100,000 and 10,000 episodes differ by less than 50 MB.
- AC-26 [one-off]: Given the solution, when it is built and `engineering/check-references.ps1` runs, then there are 0 warnings, 0 errors, no violations and no pending model changes; the migration applies to an empty database and to one from feature 0002.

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

  So one save per episode, as ADR 0003 describes it, would make the database the limit; batches are needed. Whether EF Core is enough or `COPY` is needed is decided in the plan with the numbers of AC-23 in spec 0004.
- Verified: the seeds of AC-1 come from a separate JavaScript version of SplitMix64; the ones for 1234567 are the commonly published test values.
- Assumption: an episode reacts to a cancellation quickly, because spec 0004 checks it between steps and passes it to the brain. So stop and cancel can answer when they are done.
- Feasibility checks for the plan stage:
  - F1: a lost database is noticed in a limited time. Spec 0002 found that the driver can react much later than its time limit.
  - F2: the ids of requirement 13 reach the lines of Decision without a change of its contract.

## Open questions
- None. The user saw the proposals of the draft, raised no objection and added *stop all* (2026-12-21).
