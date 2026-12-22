# Review 1: 0007-series

Date: 2026-12-22. Scope: `git diff 1f34bb6...HEAD`, HEAD `837528a`. The reviewer read the code and ran the reference checker and searches; it did not build or run tests. Saved by the Architect: findings in full with the ids of `state.md`, the checks without findings shortened.

**Verdict: changes required.** 1 major, 4 minor, no blocker.

## Mechanical checks
No violations of the reference checker; no forbidden randomness or clock in `Domain/` and `Application/`; `Domain/` uses only SharedKernel, `Simulation.Contracts` and `System.Collections`; modules are called only by Host and Migrations; all six `AppException` subtypes use `ErrorCodes`; ADR 0004 is followed.

## Findings

### RV-1, major: a loss while starting the next series is retried without a pause
**Location:** `src/AiSandBox.Simulation/Application/SeriesWorker.cs:47-51` (`pause = recovering`), with `SeriesCoordinator.cs:167-191` and `:125`.

**Problem.** After a loss outside the recovery, `pause` is false, so the next recovery starts at once. That is meant for a loss during a run. It also applies when `StartNextAsync` fails. If reading works but the save of `Queued` -> `Running` fails every time, the worker loops with no delay:
1. `RecoverAsync` finds no `Running` series, so it has nothing to write and succeeds. `BecomeReady` clears `lossLogged` and logs "The database is back".
2. `StartNextAsync` fails on its `UPDATE` with a `DbException`. `NoticeLoss` logs "The database is lost", and `pause` is false.
3. Back to 1.

Triggers: a read-only database (`default_transaction_read_only`, a standby), missing `UPDATE` rights, or a full disk that rejects the update, with at least one series `Queued`. If writing fails only from the middle of a run on, the recovery itself has to write, fails, and pauses correctly. So only the start is affected.

**Why it matters.** It breaks requirement 7 ("tries again every 5 seconds") and requirement 13 (one `Warning` per loss, not at every try). Two warnings per turn at full speed can push everything useful out of the size-limited log files (10 x 100 MB). Commands switch between accepted and 503. It is unlikely on the local database, but nothing ends the loop except a repair or a shutdown.

**Evidence.** From reading the code, not reproduced. The existing tests make either every access fail (`Store.Available = false`) or one single save; none fails only the start repeatedly.

**Suggested fix.** Recover at once only when a run was lost; pause after a loss in `StartNextAsync`. To keep "once per loss", log "is back" only after a successful write, or accept the pair explicitly. Add a test in which every save with `Running` fails while reads work: `RetryInterval` must be waited for between the tries.

**Decision of the Architect:** pause after a loss while a series is chosen or started; "is back" is logged only when after a recovery the next choice of a series has succeeded.

### RV-2, minor: queue order is undefined for equal positions
**Location:** `src/AiSandBox.Simulation/Infrastructure/SeriesUnitOfWork.cs:15-20` and `:22-29`.

**Problem.** `GetEndOfQueueAsync` is `MAX + 1`. A start or resume that was given up and is committed late (D-5) can get the same `queue_position` as a series accepted after the recovery. Ordering only by `QueuePosition` then leaves the choice to PostgreSQL.

**Why it matters.** Requirement 4 wants a defined order. The late-start analysis also relies on the same series being chosen again. Nothing is lost or run twice; `xmin` still protects the rows.

**Suggested fix.** Add `.ThenBy(series => series.Id)` in both queries.

### RV-3, minor: return values that nobody uses
**Location:** `StopAllSeriesHandler.cs:15-16, 27, 47`; `StopSeriesHandler.cs:15, 21, 36`; `CancelSeriesHandler.cs:24`; `ResumeSeriesHandler.cs:23`.

**Problem.** Only start needs the result of `SeriesCoordinator.ExecuteAsync<T>`. The other four invent one to satisfy the generic signature. `StopAsync` of stop all even documents a count that is not complete by its own comment and is dropped.

**Why it matters.** A reader looks for the caller that uses it, and ADR 0004 says these commands return nothing.

**Suggested fix.** A non-generic overload `ExecuteAsync(Func<Task>, CancellationToken)` that wraps the generic one.

### RV-4, minor: unclear comment on the late start
**Location:** `src/AiSandBox.Simulation/Application/SeriesExtensions.cs:9-10`.

**Problem.** "Then it was interrupted, and only nobody has saved it yet" is hard to understand, and this is the only explanation of why a `Running` series is interrupted before it is stopped.

**Suggested fix.** For example: "Such a series has no run, so it counts as interrupted, although that is not saved yet."

### RV-5, minor: two places in the docs
- `docs/architecture/overview.md:143-144`: the blank line before `## Invariants` was lost.
- `docs/adr/0003-stack-and-runtime.md:83`: "the derivation gets its own reference test with feature 0007" is still in the future tense; the test exists (`EpisodeSeedTests`).

## Checked without a finding
- Every wait of the concurrent code has somebody who ends it: the lock, the end of a run, room for results, the save signal, the 30 seconds of a database access. A run never takes the lock. A brain that blocks its thread would hold commands (known risk of the plan).
- Stop, cancel and shutdown against the natural end of a run are decided once; nothing is saved after a stop or cancel; an unexpected exception leads to `Failed` with `WorkerFault`, or to the recovery when that cannot be saved.
- D-4 and D-5: a given-up access is cancelled, observed, disposes its own context, is never reused and cannot change a series after the recovery. The late start added in `implement-2.md` is handled correctly.
- The final state is decided only by the domain. At most 1,000 results in a save plus 999 and one per thread waiting. Episode failure, loss and fault of the program are kept apart. No exception text in the database or the API, no connection string in the log.
- The comment on `Parallel.ForEachAsync` is present and correct. T-9 fulfils requirement 15 except RV-5. Nothing outside the plan.
