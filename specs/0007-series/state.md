# State: 0007-series

stage: spec            # spec | spec-review | preflight | plan | implement | test | review | done
status: waiting for user
mode: interactive      # interactive | batch
branch:                # feature/NNNN-short-name, from main plus merged dependency branches
base commit:           # HEAD after the dependency merges; the reviewer diffs against it
test round: 0          # max 6
review round: 0        # max 6
baseline:              # unit tests before the feature, e.g. "128 passed, all green"
updated: 2026-12-21

## Next step
- Decide the open points below with the user, one at a time, then write `spec.md`.

## Decisions (moved to `spec.md` when it is written)
1. Decided 2026-12-21: one series runs at a time; the others wait in a queue in start order.
2. Decided 2026-12-21: states Queued, Running, Interrupted, Completed, Cancelled, Failed. After a restart a series that was Running becomes Interrupted and waits until the user resumes or cancels it (reason: a series that took the computer down, e.g. out of memory, must not do it again at every start). Changes ADR 0003, `overview.md` and `rules/host-api.md`, which say that the worker reruns unfinished episodes by itself; resuming still reruns only unfinished episodes. Persisted as Queued before its id is returned.
   Decided 2026-12-21: an Interrupted series keeps its place at the head of the queue. Queued series stay Queued and wait, also new ones, until it is resumed and ends, or is cancelled.
3. Decided 2026-12-21: two commands.
   - Stop: the series becomes Stopped, finished episodes are kept and can be viewed. It can be resumed or, after a look at the results, cancelled.
   - Cancel: final. The series and all its data are deleted from the database, so there is no Cancelled state (this replaces the one in point 2); only a log message says that it existed and was cancelled. The UI (0005) warns first that all results will be lost and may show the cancellation as a message.
   - Reason: a series of 1,000,000 that turns out to be far too slow at 10,000 is stopped, examined and removed.
   - Proposed, not confirmed: episodes in progress are dropped in both cases; Stop also works on an Interrupted series; both free the queue; a resumed Stopped series goes to the end of the queue; Cancel also deletes a Completed or Failed series; a Failed series cannot be resumed.
4. Decided 2026-12-21: an episode that fails with an exception is skipped and counted; the series stops as Failed when 10 episodes have failed (configurable, all errors count, not only equal ones). With fewer failures it ends as Completed with the number of failed episodes. Full errors go only to the log; the database has the count and the reason of the stop. Benefit named by the user: one long run can show several different errors, not only the first.
5. Decided 2026-12-21: 12 episodes in parallel by default, changed in `appsettings.json`; later the user sets the number of threads when starting a series in the UI (0005).
   Proposed, not confirmed: the start request already has an optional number of threads (default from `appsettings.json`), also on resume; limits: 1 to the number of logical processors; a series has 1 to 1,000,000 episodes.
6. Decided 2026-12-21: no messages per step for a series, only overall progress: played, left, failed with an error, won (exit reached), lost (turn limit), speed, time left. The UI tab of the series gets it over SignalR every minute.
   Reading of the answer, told to the user: 0007 keeps the progress and returns it on request; SignalR comes with the tab in 0005, the event bus with its first receiver in 0008.
   Proposed, not confirmed: also an update at once when the state of the series changes, because a short series ends within the first minute.
7. Open: API: start (episode settings, number of episodes, optional series seed and threads), list, one series with progress, stop, resume, cancel. Question to the user: a new map for every episode only (proposed), or also one map for the whole series.

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|

## Blocker
- None / reason, stage, what the user must decide.

## Log
- 2026-12-21: created; discussion of seven decisions started
