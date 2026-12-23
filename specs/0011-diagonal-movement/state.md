# State: 0011-diagonal-movement

stage: spec-review          # spec | spec-review | preflight | plan | implement | test | review | done
status: waiting for user  # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: interactive      # interactive | batch
branch:                # feature/0011-diagonal-movement
from: main             # main (plus merged dependency branches) | batch/<yyyy-MM-dd-HHmm>
reviewed commit:       # commit of the last complete review; empty before round 1 and after a rebase or a reopened spec
base commit:           # HEAD after the dependency merges; the reviewer diffs against it
test round: 0          # max 6
review round: 0        # max 6
baseline:              # unit tests before the feature, e.g. "128 passed, all green"
updated: 2026-12-23

## Next step
- The user approves the spec (all 7 findings are decided in `reports/spec-review.md`). Then step 7 of `stages/spec-review.md`; the glossary (term Action) changes in the same commit.

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|

## Blocker
- None.

## Log
- 2026-12-23: created; draft written from the decisions of the user in the project chat
- 2026-12-23: the user decided that earlier series are deleted, not supported; the Architect prepared the external review
- 2026-12-23: external review round 1: 7 findings, 5 accepted, 2 partly; new: a migration deletes the earlier series
