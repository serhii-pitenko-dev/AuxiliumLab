# State: 0015-larger-maps

stage: preflight            # spec | spec-review | preflight | plan | implement | test | review | done
status: in progress    # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: interactive      # interactive | batch
branch:                # feature/0015-larger-maps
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
