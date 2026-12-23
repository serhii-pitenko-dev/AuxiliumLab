# State: 0009-actor-vision

stage: spec-review          # spec | spec-review | preflight | plan | implement | test | review | done
status: waiting for external review  # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: interactive      # interactive | batch
branch:                # feature/0009-actor-vision
from: main             # main (plus merged dependency branches) | batch/<yyyy-MM-dd-HHmm>
reviewed commit:       # commit of the last complete review; empty before round 1 and after a rebase or a reopened spec
base commit:           # HEAD after the dependency merges; the reviewer diffs against it
test round: 0          # max 6
review round: 0        # max 6
baseline:              # unit tests before the feature, e.g. "128 passed, all green"
updated: 2026-12-23

## Next step
- ChatGPT reviews `.review/0009-request.md` and answers in `.review/0009-response.md`; then decide every finding (`stages/spec-review.md`). The glossary changes at approval.

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|

## Blocker
- None.

## Log
- 2026-12-23: created; draft from the decisions of the user (circle, own radius per actor, default 5, explored cells later) and a prototype of the algorithm
- 2026-12-23: wish of the user: the visible area in a light tint of the colour of the actor (blue, later red for enemies), instead of darkening the rest
- 2026-12-23: the user decided: -1 is the whole map, 0 is the own cell only; the Architect prepared the external review
