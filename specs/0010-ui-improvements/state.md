# State: 0010-ui-improvements

stage: done            # spec | spec-review | preflight | plan | implement | test | review | done
status: waiting for user    # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: batch      # interactive | batch
branch: feature/0010-ui-improvements  # feature/0010-ui-improvements
from: batch/2026-12-25-1710  # main (plus merged dependency branches) | batch/<yyyy-MM-dd-HHmm>
reviewed commit: 382babc70e1de897e12b1d97b7284aa5e0e10b55  # commit of the last complete review; empty before round 1 and after a rebase or a reopened spec
base commit: 9fb680cc25812873b817a33140e8c12f927b8b76  # HEAD after the dependency merges; the reviewer diffs against it
test round: 1          # max 6
review round: 1        # max 6
baseline: 2203 passed in 6 projects, all green  # unit tests before the feature, e.g. "128 passed, all green"
updated: 2026-12-25

## Next step
- Done in the batch run. Open for the user: the manual check of AC-14.

## Decisions for the spec
- W-4 is built in 0010 with a small addition to the API: Host calculates the cells the hero has seen before the shown step; a switch at the map; not for enemies (user, 2026-12-25).
- The nine proposals for the other wishes are confirmed (user, 2026-12-25).

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|
| TD-1 | test 1 | minor | A seed that is no number shows its error, but the field has no `aria-describedby` to it | minor-left |
| RV-1 | review 1 | minor | A locked speed or pause with a wrong value shows only its error, not why it is locked (`PaceFields.razor`) | minor-left |
| RV-2 | review 1 | minor | Parameter `Class` of `BusyIconButton` is not used | minor-left |

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|
| AC-14 | Run, 30x30, radius 5, brain GoRight; watch the episode, switch *Show explored* and *Show vision*; look at Run, Start series, New training. Expected: explored, visible and unknown cells can be told apart at a glance, the pages look good | pending |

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
- 2026-12-25: T-4 to T-7 done (reports/implement-2.md). Decisions: the fields of *Record episodes* are compact too (requirement 1 wins over D-8 of the plan); a text that is no number is emptied by MudNumericField when its field is left, the error stays: accepted, as in every number field of the UI
- 2026-12-25: seen by the implementer, not part of this feature and not examined: the output of `dotnet publish` of Host did not serve the UI
- 2026-12-25: test round 1 passed: 2491 tests, OC-1 (slowest answer 187 ms), OC-2 to OC-5 (reports/test-1.md)
- 2026-12-25: review round 1: approve, 2 minor findings left (reports/review-1.md); done
