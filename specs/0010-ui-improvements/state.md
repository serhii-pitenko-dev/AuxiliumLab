# State: 0010-ui-improvements

stage: preflight            # spec | spec-review | preflight | plan | implement | test | review | done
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
- Preflight in the batch run `/architect queue 0010 0015 0014`, in a new session.

## Decisions for the spec
- W-4 is built in 0010 with a small addition to the API: Host calculates the cells the hero has seen before the shown step; a switch at the map; not for enemies (user, 2026-12-25).
- The nine proposals for the other wishes are confirmed (user, 2026-12-25).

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
- 2026-12-25: wishes W-5 to W-12 of the user while trying 0009 to 0013. W-6 and W-10 need the simulation and the API: they are spec 0015
- 2026-12-25: the user wants to build it now, in one queue with 0015 and 0014
- 2026-12-25: draft written by claude-opus-5-6 (effort unknown), for the external review
- 2026-12-25: external review round 1: 13 findings, 11 accepted, 2 partly; 0010, 0014 and 0015 changed
- 2026-12-25: approved by the user
