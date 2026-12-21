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
3. Decided 2026-12-21: two commands. Stop: the series becomes Stopped, finished episodes are kept and can be viewed. Cancel: the whole series is cancelled and its results are deleted; the UI (0005) warns first that all results will be lost.
   Proposed, not confirmed: episodes in progress are dropped in both cases; Stop also works on an Interrupted series; both free the queue; a cancelled series keeps its own row (settings, seed, state) without episodes; a series that already completed stays Completed.
   Open: whether a Stopped series can be resumed (proposed: yes, it goes to the end of the queue).
4. Open: failed episodes: when the series stops.
5. Open: default parallelism and series limits.
6. Open: event bus and progress volume.
7. Open: API requests.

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
