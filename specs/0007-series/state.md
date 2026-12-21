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
2. Open: states (proposed: Queued, Running, Completed, Cancelled, Failed) and whether a series continues by itself after a restart (proposed: yes); persisted before its id is returned.
3. Open: cancellation: episodes in progress and finished episodes.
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
