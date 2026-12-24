# State: 0009-actor-vision

stage: test            # spec | spec-review | preflight | plan | implement | test | review | done
status: in progress    # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: batch            # interactive | batch
branch: feature/0009-actor-vision
from: batch/2026-12-24-1139
reviewed commit:       # commit of the last complete review; empty before round 1 and after a rebase or a reopened spec
base commit: 92a3f90f885e8d4612d8f07878e6f0919798e580
test round: 1          # max 6
review round: 0        # max 6
baseline: 1290 passed, all green (5 unit test projects)
updated: 2026-12-24

## Next step
- Tester: round 1, TT-1 to TT-5, then the measurement OC-2 after the announcement. Architect: OC-1.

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
- 2026-12-23: external review round 1: 9 findings, 7 accepted, 2 partly
- 2026-12-23: wish of the user: the corner cases calculated before and tested, because they cannot be checked by eye; `vision-cases.md` with 58 cases, tests in the engine, the API and the UI
- 2026-12-23: approved by the user
- 2026-12-24: batch run; preflight OK (WARN: no ports, no Playwright project); plan written
- 2026-12-24: T-1 to T-5 done (`reports/implement-1.md`), 1,768 unit tests green
- 2026-12-24: T-6 to T-8 done (`reports/implement-2.md`), 1,783 unit tests green; test round 1 started
