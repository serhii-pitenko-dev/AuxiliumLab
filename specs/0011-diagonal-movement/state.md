# State: 0011-diagonal-movement

stage: review          # spec | spec-review | preflight | plan | implement | test | review | done
status: in progress    # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: batch            # interactive | batch
branch: feature/0011-diagonal-movement
from: batch/2026-12-24-1139
reviewed commit:       # commit of the last complete review; empty before round 1 and after a rebase or a reopened spec
base commit: 87729ae091e3a940afe3342186c138784d1f4f64
test round: 1          # max 6
review round: 1        # max 6
baseline: 1225 passed, all green (5 unit test projects)
updated: 2026-12-24

## Next step
- Reviewer: round 1, whole feature from the base commit.

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|
| AC-13 | Sandbox -> Run, start a live run with the default settings, play it slowly for some turns, step back and forward over diagonal and blocked steps: trail, arrow and red marks are easy to understand | pending |

## Blocker
- None.

## Log
- 2026-12-23: created; draft written from the decisions of the user in the project chat
- 2026-12-23: the user decided that earlier series are deleted, not supported; the Architect prepared the external review
- 2026-12-23: external review round 1: 7 findings, 5 accepted, 2 partly; new: a migration deletes the earlier series
- 2026-12-23: approved by the user
- 2026-12-24: batch run; preflight OK (WARN: local database not started, no ports, no Playwright project); plan written
- 2026-12-24: T-1 to T-5 done (`reports/implement-1.md`), 1,245 unit tests green; test round 1 started
- 2026-12-24: OC-1 (AC-12) passed: Release Host on the local database with all migrations applied, series of 10,000 episodes, seed 11, defaults: 0 failed, success rate 63.84% (allowed 60 to 66%). Also seen in the browser on a live run with seed 5: journal names, trail and arrow of diagonal moves, mark of a blocked diagonal move. Host stopped
- 2026-12-24: test round 1 passed (`reports/test-1.md`): no defects, 1,290 unit and 119 integration tests green; review round 1 started
