# State: 0016-ready-map-ui

stage: spec            # spec | spec-review | preflight | plan | implement | test | review | done
status: in progress    # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: interactive      # interactive | batch
branch:                # feature/0016-ready-map-ui
from: main             # main (plus merged dependency branches) | batch/<yyyy-MM-dd-HHmm>
reviewed commit:       # commit of the last complete review; empty before round 1 and after a rebase or a reopened spec
base commit:           # HEAD after the dependency merges; the reviewer diffs against it
test round: 0          # max 6
review round: 0        # max 6
baseline:              # unit tests before the feature, e.g. "128 passed, all green"
updated: 2026-12-25

## Next step
- Discuss the open questions of `spec.md` with the user, after 0014.

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|

## Manual checks
| AC | Steps | Status (pending/confirmed 2026-12-25/failed/waived <date>) |
|---|---|---|

## Blocker
- None.

## Log
- 2026-12-25: created
