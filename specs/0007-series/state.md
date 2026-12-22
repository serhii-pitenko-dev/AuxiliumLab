# State: 0007-series

stage: done                 # spec | spec-review | preflight | plan | implement | test | review | done
status: complete
mode: interactive      # interactive | batch
branch: feature/0007-series
from: main             # main (plus merged dependency branches) | batch/<yyyy-MM-dd-HHmm>
base commit: 1f34bb63325f9508cbf18e9b08fff6a1fbc83418
test round: 5          # max 6
review round: 6        # max 6
baseline: 166 passed in 3 projects, all green
updated: 2026-12-22

## Next step
- The user decides on the merge of the RV-10 and RV-11 fixes into `main`.

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|
| RV-1 | 1 | major | A loss while the next series is started is retried without a pause, with two warnings per try | fixed |
| RV-2 | 1 | minor | Queue order undefined for equal positions | fixed |
| RV-3 | 1 | minor | Commands return values that nobody uses | fixed |
| RV-4 | 1 | minor | Unclear comment on the late start | fixed |
| RV-5 | 1 | minor | Two places in the docs | fixed |
| RV-6 | 2 | minor | `savingFailed` has a lock and two methods that it does not need | fixed |
| RV-7 | 2 | minor | Comment in the worker leaves out the loss noticed by a command (plan D-7 corrected) | fixed |
| RV-8 | 2 | minor | Two tests move the clock before the timer is certain to exist | fixed |
| RV-9 | 4 | minor | After one failed save of a command the next real loss of the database is not logged | fixed |
| RV-10 | 5 | minor | A start committed late between the two reads of the choice leaves two series `Running` until the next choice | fixed |
| RV-11 | 5 | minor | The warning about a wrong setting is repeated at every failed start | fixed |

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|

## Blocker
- None / reason, stage, what the user must decide.

## Log
- 2026-12-21: created; discussion of seven decisions started
- 2026-12-21: seven decisions agreed with the user (own ideas of the user: `Interrupted` waits for the user and holds the queue; Stop and Cancel are two commands; Cancel deletes everything); trial build and database measurements passed; draft written
- 2026-12-21: the user added *stop all* and raised no objection to the other proposals; draft handed to external review
- 2026-12-21: review round 1 decided: 11 accepted, 4 partly (`reports/spec-review.md`); spec updated
- 2026-12-21: spec approved by the user
- 2026-12-21: preflight passed, no FAIL. WARN, all expected: Compose database not created, ports not configured, no Playwright project
- 2026-12-21: F1 and F2 confirmed; F1 showed that a save that was given up can still be committed later (plan D-5); plan written, waits for the user
- 2026-12-22: plan approved by the user, with the test package `Microsoft.Extensions.TimeProvider.Testing`; the user asked for a code comment on why not `Parallel.ForEachAsync` (D-9)
- 2026-12-22: T-9 (docs) done; T-1 to T-3 done, 254 unit tests green. Docker did not start for the implementer; it runs again, and the Architect did the open checks: a conflicting save fails with `DbUpdateConcurrencyException` and leaves nothing behind (`xmin`, D-5), the migration makes no own column for it, integration tests 9 of 9 green
- 2026-12-22: T-4 to T-6 done, 295 unit tests and 9 integration tests green. The implementer closed a gap in D-5: a start of a series that was given up and committed late is interrupted when the next series is chosen
- 2026-12-22: T-7 and T-8 done, implementation complete: 355 unit tests and 10 integration tests green. Decided: a wrong content type stays ASP.NET Core's own 415; the request line of a 503 stays an `Error` as for `/api/health/database`
- 2026-12-22: test round 1 started
- 2026-12-22: test round 1: AC-1 to AC-27 pass, no defects; 404 unit tests, 41 integration tests. OC-2: saving limits a series from 12 threads on (28,000 episodes per second, 60,000 without saving)
- 2026-12-22: review round 1 started
- 2026-12-22: review round 1: 1 major, 4 minor. RV-5 fixed by the Architect. Decided for RV-1: pause 5 s after a loss while starting a series; *is back* is logged only after the next choice of a series has succeeded
- 2026-12-22: RV-1 to RV-4 fixed (`reports/implement-4.md`). Accepted by the Architect: after a failed save of a command, *is back* can come later, with the next successful save (plan D-7)
- 2026-12-22: test round 2 started
- 2026-12-22: test round 2: RV-1 to RV-4 confirmed, no defects; 409 unit tests, 44 integration tests
- 2026-12-22: review round 2 started
- 2026-12-22: review round 2: approved, 3 minor findings left; feature done
- 2026-12-22: reopened to fix the minor findings RV-6 to RV-8 before the merge; no merge or push without the user's go-ahead
- 2026-12-22: RV-6 to RV-8 fixed (`reports/implement-5.md`), also the same race in the test helper `TestClock`
- 2026-12-22: test round 3 started; the tester also fixes the clock race in `TimeSpeedAndTimeLeftCountOnlyTheRuns`
- 2026-12-22: test round 3: RV-6 to RV-8 confirmed, no defects; three tests made safe against clock races
- 2026-12-22: review round 3 started
- 2026-12-22: review round 3: approved, no findings left; feature done
- 2026-12-22: review round 4 by the Architect, asked for by the user: approve after RV-9 (`reports/review-4.md`)
- 2026-12-22: the user wants RV-9 fixed. Decided: `savingFailed` is deleted; every failed command is a loss of its own
- 2026-12-22: RV-9 fixed (`reports/implement-6.md`); test round 4 started
- 2026-12-22: test round 4: RV-9 confirmed, RV-1 still holds, no defects; a race in an older integration test fixed
- 2026-12-22: review round 5 started, reviewer with effort xhigh
- 2026-12-22: review round 5 (whole feature, effort xhigh): approved, RV-10 and RV-11 minor; feature done
- 2026-12-22: merged into local `main` (`496120e`), not pushed
- 2026-12-22: the user decided: saving stays with EF Core, no `COPY` (OC-2); RV-10 and RV-11 are fixed on this branch, moved forward to `main`
- 2026-12-22: RV-10 and RV-11 fixed (`reports/implement-7.md`); test round 5 started
- 2026-12-22: test round 5: RV-10 and RV-11 confirmed, also on PostgreSQL, no defects; a choice with 1,000 queued series takes 6.7 ms (2.1 ms before)
- 2026-12-22: review round 6 started, reviewer with effort xhigh
- 2026-12-22: review round 6 (RV-10, RV-11): approved, no findings; feature done
