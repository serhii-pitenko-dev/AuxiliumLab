# State: 0004-simulation-engine

stage: preflight            # spec | spec-review | preflight | plan | implement | test | review | done
status: in progress
mode: interactive      # interactive | batch
branch:                # feature/NNNN-short-name, from main plus merged dependency branches
base commit:           # HEAD after the dependency merges; the reviewer diffs against it
test round: 0          # max 6
review round: 0        # max 6
baseline:              # unit tests before the feature, e.g. "128 passed, all green"
updated: 2026-12-21

## Next step
- After 0002 and 0003, in a new session: `/architect 0004` (preflight creates the feature branch).

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|

## Blocker
- None / reason, stage, what the user must decide.

## Log
- 2026-12-21: 0004 split into 0004, 0007 and 0008 with the user; engine rules agreed; trial build and experiments passed; draft written
- 2026-12-21: the user confirmed the proposed values; draft handed to external review
- 2026-12-21: review round 1 decided: 11 accepted, 1 partly (`reports/spec-review.md`); spec updated
- 2026-12-21: whole episodes on 2x1, 2x2 and 3x3 added at the user's request; spec approved by the user
