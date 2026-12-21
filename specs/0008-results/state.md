# State: 0008-results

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
- Discuss with the user, one at a time (nothing is decided yet):
  1. Which numbers a series shows (asked; proposed: only what 0007 saves per episode, plus comparing series).
  2. Where statistics are computed, and whether the event bus is needed now.
  3. The condition under which an episode is recorded.
  4. How many recordings are kept; very long ones.
  5. The format of a recording in the database (to be measured).
  6. Starting from any step of a recording, a map from JSON: one episode or a series.
  7. Cleaning the database.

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
