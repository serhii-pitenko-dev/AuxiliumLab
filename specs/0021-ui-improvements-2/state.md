# State: 0021-ui-improvements-2

stage: spec            # spec | spec-review | preflight | plan | implement | test | review | done
status: waiting for user # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: interactive      # interactive | batch
branch:                # feature/0021-ui-improvements-2
from: main             # main (plus merged dependency branches) | batch/<yyyy-MM-dd-HHmm>
reviewed commit:       # commit of the last complete review; empty before round 1 and after a rebase or a reopened spec
base commit:           # HEAD after the dependency merges; the reviewer diffs against it
test round: 0          # max 6
review round: 0        # max 6
baseline:              # unit tests before the feature, e.g. "128 passed, all green"
updated: 2026-12-27

## Next step
- Discuss the open questions of `spec.md` with the user, one at a time; then add the feature to `specs/queue.md`.

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|

## Blocker
- None / reason, stage, what the user must decide.

## Log
- 2026-12-27: created
- 2026-12-27: name of a training decided by the user (requirement 7)
- 2026-12-27: rows in every state can be ticked and deleted in one batch (user decision)
