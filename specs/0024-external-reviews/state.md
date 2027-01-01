# State: 0024-external-reviews

stage: done                 # spec | spec-review | preflight | plan | implement | test | review | done
status: complete # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: interactive      # interactive | batch
branch: process/0024-external-reviews   # feature/NNNN-short-name
from: main             # main (plus merged dependency branches) | batch/<yyyy-MM-dd-HHmm>
reviewed commit:       # commit of the last complete review; empty before round 1 and after a rebase or a reopened spec
base commit: 83a60a4   # HEAD after the dependency merges; the reviewer diffs against it
test round: 1          # max 6
review round: 0        # max 6
baseline:              # unit tests before the feature, e.g. "128 passed, all green"
updated: 2027-01-01

## Next step
- Merge into `main` after the user's go-ahead. The user adds the new line of `templates/batch-permissions.json` to `.claude/settings.local.json` before the next batch run.

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|

## Blocker
- None.

## Log
- 2027-01-01: created; drafted and discussed by Claude Opus 5.6, effort medium; reviewed by ChatGPT gpt-6.3-astra, effort high, one round, 16 findings, all accepted in whole or in part
- 2027-01-01: approved by the user after the review; rows for SR-1, 2, 6, 7, 8, 9, 12 and 16 in `docs/review-log.md`; committed on `main` while 0023 is implemented in the working copy
- 2027-01-01: branch created from `main`; the preflight script was not run, because the work does not touch the program (no build, tests, Docker or database); plan written
- 2027-01-01: plan confirmed by the user; T-1 to T-8 done; AC-1 to AC-10 pass (`reports/test-1.md`); no workflow review of this branch, because the reviewed spec describes all of it; no full run, the program is not changed
