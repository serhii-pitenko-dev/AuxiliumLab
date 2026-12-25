# State: 0009-actor-vision

stage: done            # spec | spec-review | preflight | plan | implement | test | review | done
status: complete  # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: batch            # interactive | batch
branch: feature/0009-actor-vision
from: batch/2026-12-24-1139
reviewed commit: e0ec3fd5ae77078110a5a9f86997a5ba59704dae      # commit of the last complete review; empty before round 1 and after a rebase or a reopened spec
base commit: 92a3f90f885e8d4612d8f07878e6f0919798e580
test round: 1          # max 6
review round: 1        # max 6
baseline: 1290 passed, all green (5 unit test projects)
updated: 2026-12-25

## Next step
- None.

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|
| RV-1 | 1 | minor | `ViewedStepDto.Visible` has the default `null`, which means *whole map*: a forgotten value would compile | minor-left |

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|
| AC-15 | Start Host, open *Run*, 30x30 with the default radius, play and watch: the tint is easy to see and light enough, and blocks, exit, trail and actor can be told apart in it | confirmed 2026-12-25 |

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
- 2026-12-24: OC-1 (AC-14) passed, run by the Architect with a Release Host on the local database in the built-in browser. Live run 30x30, defaults, seed 5: at the steps 0 and 300 (*Go to step*), after four steps back, one forward and 3 s of playing, the drawn cells equal `visible` of the map after the same step and the actor is in its cell; the switch takes the tint away and brings it back. 12 cases of `vision-cases.md` played through the API as recordings (V-12, 32, 33, 44, 45, 49, 50, 51, 52, 54, 55, 58): the cells read by a script from the page at step 0 are those of the pictures. Test series deleted, Host stopped
- 2026-12-24: test round 1 (`reports/test-1.md`): no defects, 1,839 unit and 126 integration tests green; the measurement OC-2 is left
- 2026-12-24: OC-2 (AC-7) passed; repeated once, because another program may have run at the start of the first measurement. Test round 1 passed; review round 1 started
- 2026-12-24: review round 1: approve, one minor (`reports/review-1.md`); done, AC-15 pending
- 2026-12-25: the user tried the application and accepted the run: AC-15 confirmed, complete
