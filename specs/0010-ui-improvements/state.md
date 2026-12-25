# State: 0010-ui-improvements

stage: spec            # spec | spec-review | preflight | plan | implement | test | review | done
status: in progress    # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: interactive      # interactive | batch
branch:                # feature/0010-ui-improvements
from: main             # main (plus merged dependency branches) | batch/<yyyy-MM-dd-HHmm>
reviewed commit:       # commit of the last complete review; empty before round 1 and after a rebase or a reopened spec
base commit:           # HEAD after the dependency merges; the reviewer diffs against it
test round: 0          # max 6
review round: 0        # max 6
baseline:              # unit tests before the feature, e.g. "128 passed, all green"
updated: 2026-12-25

## Next step
- Collect wishes in `spec.md` (table *Wishes*). When the user wants to build them: discuss the open questions, write requirements and acceptance criteria.

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|

## Blocker
- None.

## Log
- 2026-12-23: created on the wish of the user, who has confirmed 0005 and named three improvements for a later spec; not urgent
- 2026-12-24: W-4 added (explored cells on the map), postponed by the user in 0012; 0010 now depends on 0009 too
- 2026-12-25: wishes W-5 to W-12 of the user while trying 0009 to 0013. W-6 and W-10 need the simulation and the API: they go to a spec of their own, not written yet
