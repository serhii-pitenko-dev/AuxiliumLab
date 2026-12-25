# State: 0012-go-right-brain

stage: done            # spec | spec-review | preflight | plan | implement | test | review | done
status: complete # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: batch            # interactive | batch
branch: feature/0012-go-right-brain
from: batch/2026-12-24-1139
reviewed commit: 5e1b47df88e8072612a86b29c54210d651c48356      # commit of the last complete review; empty before round 1 and after a rebase or a reopened spec
base commit: 6f92b346a51d505d58e12fd6a6db2d02ab82cf05
test round: 1          # max 6
review round: 1        # max 6
baseline: 1839 passed, all green (5 unit test projects)
updated: 2026-12-25

## Next step
- None.

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|
| RV-1 | 1 | minor | No test saves a live run with a brain other than the default | minor-left |
| RV-2 | 1 | minor | `rules/tests.md` and `overview.md` say that all integration tests need PostgreSQL; the slow test of AC-13 does not | minor-left |

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|
| AC-12 | *Run*: 20x20, 30% blocks, default radius, brain GoRight, seeds 1, 2 and 3; play each one: the way of the actor is easy to follow and looks sensible | confirmed 2026-12-25 |

## Blocker
- None / reason, stage, what the user must decide.

## Log
- 2026-12-23: created; decided by the user: go right, memory, random side in the last column, remembered cells not on the map now
- 2026-12-23: the user chose the name `GoRight`; no open questions
- 2026-12-23: the user agreed with the draft; external review requested
- 2026-12-23: external review round 1: 9 findings, 7 accepted, 2 partly; the behavior of the brain did not change
- 2026-12-23: approved by the user
- 2026-12-24: batch run; preflight OK (WARN: no ports, no Playwright project); plan written
- 2026-12-24: T-1 to T-3 done (`reports/implement-1.md`), 1,845 unit tests green; test round 1 started
- 2026-12-24: test round 1 passed; the slow test of AC-13 moved to the integration tests; OC-1 (AC-11) passed: GoRight 10,000 of 10,000 won, path figure 1.149; review round 1 started
- 2026-12-24: review round 1: approve, two minor (`reports/review-1.md`); done, AC-12 pending
- 2026-12-25: the user tried the application and accepted the run: AC-12 confirmed, complete
