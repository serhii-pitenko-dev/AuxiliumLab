# State: 0002-postgresql-docker

stage: done            # spec | spec-review | preflight | plan | implement | test | review | done
status: complete  # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: batch      # interactive | batch
branch: feature/0002-postgresql-docker    # feature/NNNN-short-name, from main plus merged dependency branches
base commit: ce629072a3b0029799c4962d5b022c92de8833df    # HEAD after the dependency merges; the reviewer diffs against it
test round: 2          # max 6
review round: 2        # max 6
baseline: 21 passed, all green    # unit tests before the feature, e.g. "128 passed, all green"
updated: 2026-12-21

## Next step
- None. The user merges into `main`; reported in the batch run summary.

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|
| RV-1 | 1 | major | Unresolvable host name probably gives 500 instead of 503 | fixed (not a defect with Npgsql 11.0.0; test added) |
| RV-2 | 1 | minor | Overview and preflight header still show closed decisions as open | fixed |
| RV-3 | 1 | minor | Three texts say every context has a `DbContext` | fixed |
| RV-4 | 2 | minor | Rare unwrapped Npgsql errors give 500: recorded as following requirement 6, is a deviation | fixed (wording); the deviation itself is for the user to know |

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|

## Blocker
- None / reason, stage, what the user must decide.

## Log
- 2026-12-21: created; six scope decisions agreed with the user; trial build passed; draft written
- 2026-12-21: draft handed to external review
- 2026-12-21: review round 1 decided: 9 accepted, 1 partly (`reports/spec-review.md`); spec updated
- 2026-12-21: user decision after the review: no credentials in the repository, not even local ones; requirement 2 changed to user secrets + git-ignored `.env` + setup script (AC-17 to AC-19)
- 2026-12-21: spec approved by the user
- 2026-12-21: batch run; preflight passed on `ce62907`: 0 FAIL; WARN: docker/database/ports not configured, no Playwright project (expected); baseline 21 unit tests green
- 2026-12-21: plan written; F1, F2, F3 confirmed by experiments in a scratch folder
- 2026-12-21: implement done: T-1 to T-7 (`reports/implement-1.md`), T-8 by the Architect; build, references and 27 unit tests green. Accepted deviation: `DatabaseHealthCheck` is public, because the public controller takes it
- 2026-12-21: test round 1 started
- 2026-12-21: test round 1: all 19 criteria pass, no defects (`reports/test-1.md`)
- 2026-12-21: review round 1 started
- 2026-12-21: review round 1: 1 major, 2 minor (`reports/review-1.md`); RV-2 and RV-3 (docs) fixed by the Architect; RV-1 to the implementer
- 2026-12-21: RV-1: with Npgsql 11.0.0 the case already gives 503; test added, no production change (`reports/implement-2.md`)
- 2026-12-21: Architect decision: rare settings and servers whose errors Npgsql does not wrap (list in `reports/implement-2.md`, for example `Host=0.0.0.0`) stay 500: an accepted small deviation from requirement 6 ("connection or authentication failure" is 503), because catching general exception types would hide our own errors; to be mentioned in the run summary
- 2026-12-21: test round 2 started
- 2026-12-21: test round 2: all criteria pass, 38 tests, no defects (`reports/test-2.md`)
- 2026-12-21: review round 2 started
- 2026-12-21: review round 2: approve, 1 minor (`reports/review-2.md`); done
