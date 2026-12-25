# State: 0015-larger-maps

stage: done            # spec | spec-review | preflight | plan | implement | test | review | done
status: complete    # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: batch      # interactive | batch
branch: feature/0015-larger-maps  # feature/0015-larger-maps
from: batch/2026-12-25-1710  # main (plus merged dependency branches) | batch/<yyyy-MM-dd-HHmm>
reviewed commit: 4b09fac60fc1845bca1ef8d713ff095e2f7e15f2       # commit of the last complete review; empty before round 1 and after a rebase or a reopened spec
base commit: f3b0ef304d97a7b9717eaa6379ea9656fb5b942e  # HEAD after the dependency merges; the reviewer diffs against it
test round: 1          # max 6
review round: 1        # max 6
baseline: 2332 passed in 6 projects, all green  # unit tests before the feature, e.g. "128 passed, all green"
updated: 2026-12-25

## Next step
- Done in the batch run.

## Decisions for the spec
Decided by the user, 2026-12-25:
1. A map can be up to 150 wide and 100 high.
2. The user types width and height of the largest map of a training, also different ones. The stages are proposed, by default four of equal steps when that is possible, fewer on small maps.
3. The user changes the list of the stages by hand: removes and adds rows, changes sizes.
4. The stages can have any order, sizes can be repeated.

Proposals of the Architect, stated to the user, not confirmed: a step between proposed stages is at least 10 cells; the limit holds on all pages; a training map is at least 10x10, 1 to 10 stages; turns by default 20 x the longer side; the list is proposed anew only by a button; old models work as before.

Found in the code, for the spec:
- `ModelInput.LargestSide` is `EpisodeLimits.MaxWidth` (100) and divides width and height in the input of a model. When the limit grows, this divisor must stay 100 for models of version 1, otherwise saved models get other inputs without any error.
- Stages are today derived from one side in steps of 10 (`TrainingLimits.SideStep`, `TrainingSettingsValidator.CheckStages`, `TrainingStageSettings.CreateDefaults`, `TrainingForm`); `largest_map` is one column.

## Open questions
- None.

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|
| RV-1 | review 1 | minor | `overview.md`: the list of what the forms read does not name the endpoint of the proposed stages | minor-left |

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|

## Blocker
- None.

## Log
- 2026-12-25: created from the wishes W-6 and W-10 of spec 0010; decisions 1 to 3
- 2026-12-25: draft written by claude-opus-5-6 (effort unknown), sent to the external review
- 2026-12-25: external review round 1: 13 findings, 11 accepted, 2 partly; 0015 and 0014 changed
- 2026-12-25: approved by the user
- 2026-12-25: batch run; preflight without FAIL (WARN: ports not configured, no Playwright project); plan written
- 2026-12-25: T-1 to T-7 done (reports/implement-1.md); build, references and 2364 unit tests green. Deviations accepted: the validator of Host checks only given turns, because those that Host fills in always fit; one answer names all wrong stages; the page shows its text for reading until options and first stages are there
- 2026-12-25: test round 1 passed: 2594 tests, OC-1 (60.0 of 63 seconds), OC-2 (training with the real trainer completed). One defect in an existing test (number of migrations) was fixed by the tester
- 2026-12-25: review round 1: approve, 1 minor finding left (reports/review-1.md); done
