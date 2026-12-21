# State: 0004-simulation-engine

stage: done            # spec | spec-review | preflight | plan | implement | test | review | done
status: complete
mode: batch      # interactive | batch
branch: feature/0004-simulation-engine    # from main plus feature/0003-debug-logging
base commit: ffb5aca2902e585affb58c72c6069b517b66bd22    # HEAD after the dependency merge; the reviewer diffs against it
test round: 1          # max 6
review round: 1        # max 6
baseline: 26 passed, all green
updated: 2026-12-21

## Next step
- None; merge into `main` is up to the user.

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|
| RV-1 | 1 | minor | `rules/decision.md` described grouping by brain that does not exist yet | fixed |
| RV-2 | 1 | minor | ADR 0003: the reference episode does not guard the seed derivation | fixed |
| RV-3 | 1 | minor | overview: condition of the rerun guarantee missing; feature of the events unclear | fixed |

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|

## Blocker
- None / reason, stage, what the user must decide.

## Log
- 2026-12-21: 0004 split into 0004, 0007 and 0008 with the user; engine rules agreed; trial build and experiments passed; draft written
- 2026-12-21: the user confirmed the proposed values; draft handed to external review
- 2026-12-21: review round 1 decided: 11 accepted, 1 partly (`reports/spec-review.md`); spec updated
- 2026-12-21: whole episodes on 2x1, 2x2 and 3x3 added at the user's request; spec approved by the user
- 2026-12-21: batch run; preflight passed on `ffb5aca`: 0 FAIL; WARN: docker/database/ports not configured, no Playwright project (expected); baseline 26 unit tests green
- 2026-12-21: plan written; no feasibility checks in the spec
- 2026-12-21: implement done: T-1 to T-6 (`reports/implement-1.md`), T-7 by the Architect; build, references and 31 unit tests green. Accepted deviations: parameter name `episodeStep` in `IEpisodeListener` (CA1716); `DecisionService` creates the decision maker (CA1859)
- 2026-12-21: test round 1 started
- 2026-12-21: test round 1: all 24 criteria pass, no defects, 158 unit tests, 38 of 38 planted errors caught (`reports/test-1.md`)
- 2026-12-21: review round 1 started
- 2026-12-21: review round 1: approved, three minor findings in the docs (`reports/review-1.md`), all fixed by the Architect (docs only); done
