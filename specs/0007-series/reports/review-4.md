# Review 4: 0007-series

Date: 2026-12-22. By the Architect in the main session, asked for by the user; not independent of the plan. Scope: the production code of the feature at `22a6f07`: Simulation (application, domain, infrastructure) and Host read line by line, plus runs of a Release build of Host against an own PostgreSQL container.

**Verdict: approve after RV-9.** No defect in data, order of the queue, stopping or resuming. One finding, in the log only; its fix removes code.

## Finding

### RV-9, minor: after one failed save of a command, the next real loss is not reported
**Location:** `src/AiSandBox.Simulation/Application/SeriesCoordinator.cs`, `savingFailed` (lines 29-30, 64, 69-72, 145-148, 212-215, 315-318).

**Problem.** When the save of a command fails and nothing is queued, `EndLoss` leaves the loss open until something is saved again. Until then:
- the last message is "The database is lost ... No series runs until it is back", although the database works and commands are accepted;
- a later outage is not logged at all, because the old loss still counts as open. That breaks requirement 13 (one `Warning` per loss).

**Evidence.** Reproduced with a real Host: a trigger rejected one start, then the trigger was removed, then the database was stopped for 12 seconds with nothing queued. The log had no *lost* message for the outage; *is back* came only after the next accepted start.

**Cause.** The decision of the Architect for RV-1 ("no pair of warnings per try") was too strict. RV-1 was about the loop of the worker, which is solved by the pause and by ending the loss only after a successful choice. A failed command is caused by the user, so it cannot flood the log.

**Suggested fix.** Delete `savingFailed`; every failed command is a loss of its own with its own *is back*. Tried in a scratch clone: 24 lines less, 305 of 306 unit tests of Simulation pass. The one that fails, `CommandsThatCannotBeSavedReportOneLoss`, checks exactly the old decision and has to expect one pair per failed command. Plan D-7 changes too.

## Runs with a real Host
| What | Result |
|---|---|
| Heaviest settings (100x100, 50 % blocks, 10,000 turns, speed 10), 24 threads on 24 logical processors, 40 s | `GET` p50 13 ms, p95 41 ms, max 370 ms (idle: 2, 5, 12); the progress changes every 1.0 s, at most 1.1 s |
| Stop and cancel of that series | 73 ms and 19 ms |
| Restart of the database while Host is idle | The first `GET` gets 503 because of a dead connection in the pool, the next ones 200; the next start is accepted |
| About 8,900 random commands of 6 clients in 100 s on PostgreSQL, meanwhile closed connections, a restart, a kill and a pause of the server | Only the expected answers (201, 204, 404, 409, 503), no 500. No series whose counters differ from its results, no completed series with a missing episode, equal results for equal seeds in all series. Three losses, three *is back* |

The last run closes the gap named in `test-1.md`: its random runs used the in-memory database. After it all stopped series were resumed; 376 had completed when the run was ended after two minutes, the others were still queued.

## Not findings
- The first request after a restart of the database can get a 503 although the database works again. The UI (0005) should repeat a read after a 503.
- `SeriesRun` has 614 lines. It is one thing, the life of a run under one lock; splitting it would spread that lock over several classes.
