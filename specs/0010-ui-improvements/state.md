# State: 0010-ui-improvements

stage: implement            # spec | spec-review | preflight | plan | implement | test | review | done
status: in progress    # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: batch      # interactive | batch
branch: feature/0010-ui-improvements  # feature/0010-ui-improvements
from: batch/2026-12-25-1710  # main (plus merged dependency branches) | batch/<yyyy-MM-dd-HHmm>
reviewed commit:       # commit of the last complete review; empty before round 1 and after a rebase or a reopened spec
base commit: 9fb680cc25812873b817a33140e8c12f927b8b76  # HEAD after the dependency merges; the reviewer diffs against it
test round: 0          # max 6
review round: 0        # max 6
baseline: 2203 passed in 6 projects, all green  # unit tests before the feature, e.g. "128 passed, all green"
updated: 2026-12-25

## Next step
- T-1 to T-3 and T-8 done. Implement T-4 to T-7, then test round 1.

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
- 2026-12-25: batch run started; preflight without FAIL (WARN: ports not configured, no Playwright project)
- 2026-12-25: T-1 to T-3, T-8 done (reports/implement-1.md). Grey of the explored cells is #c8c8c8, so that the grid lines stay visible
