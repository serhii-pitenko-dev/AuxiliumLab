# State: 0012-go-right-brain

stage: spec            # spec | spec-review | preflight | plan | implement | test | review | done
status: waiting for user # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: interactive      # interactive | batch
branch:                # feature/0012-go-right-brain
from: main             # main (plus merged dependency branches) | batch/<yyyy-MM-dd-HHmm>
reviewed commit:       # commit of the last complete review; empty before round 1 and after a rebase or a reopened spec
base commit:           # HEAD after the dependency merges; the reviewer diffs against it
test round: 0          # max 6
review round: 0        # max 6
baseline:              # unit tests before the feature, e.g. "128 passed, all green"
updated: 2026-12-23

## Next step
- The user reads the full text in Russian and agrees; then the external review (`stages/spec-review.md`). At approval: row in `specs/queue.md` after 0009 (depends on 0009, 0011), glossary.

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|

## Blocker
- None / reason, stage, what the user must decide.

## Log
- 2026-12-23: created; decided by the user: go right, memory, random side in the last column, remembered cells not on the map now
- 2026-12-23: the user chose the name `GoRight`; no open questions
