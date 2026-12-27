# State: 0021-ui-improvements-2

stage: spec-review     # spec | spec-review | preflight | plan | implement | test | review | done
status: waiting for external review # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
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
- The answer of the external review (`.review/0021-response.md`); then judge the findings (`stages/spec-review.md`, step 3). The user approves after that.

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
- 2026-12-27: rows in one batch, *Start similar*, threshold 55 added
- 2026-12-27: the user wants all improvements in one spec: drafts 0022 (blocked steps) and 0023 (share of enemies) merged into this one and deleted; time left also for the whole training
- 2026-12-27: a dropdown for the enemies: fixed number, % of cells, by area, by side (user decision)
- 2026-12-27: *Run* from a training with its settings added (requirement 32)
- 2026-12-27: requirement 32: last finished stage, a *Run* per stage and the empty seed agreed by the user with a thumbs-up in the project chat (reported by the coordinator)
- 2026-12-27: labels and tooltips for every setting added (requirements 33 and 34, wish of the user)
- 2026-12-27: readable names in the lists added (requirement 35, wish of the user)
- 2026-12-27: faster tests added as part T, built first (requirements 36 to 41): database by copy and heavy tests in a project of their own approved by the user, one full run per spec at its end agreed; details proposed
- 2026-12-27: New training in one row with the labels left of the fields added (requirement 42, wish of the user)
- 2026-12-27: the user agreed with the content (answer in the project chat, passed on by the coordinator); *% of cells* and *by area* stay two choices; sent to the external review.
