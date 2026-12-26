# State: 0019-statistics-charts

stage: implement       # spec | spec-review | preflight | plan | implement | test | review | done
status: in progress    # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: interactive      # interactive | batch
branch: feature/0019-statistics-charts   # feature/NNNN-short-name
from: main             # main (plus merged dependency branches) | batch/<yyyy-MM-dd-HHmm>
reviewed commit:       # commit of the last complete review; empty before round 1 and after a rebase or a reopened spec
base commit: 81067006b86b7b0deea220b90abce2cb1487c4f7   # HEAD after the dependency merges; the reviewer diffs against it
test round: 0          # max 6
review round: 0        # max 6
baseline: 2899 passed in 6 projects, all green   # unit tests before the feature, e.g. "128 passed, all green"
updated: 2026-12-26

## Next step
- Pass (a) of test round 1 (tester, in a clone in the scratchpad) is running; then pass (b) for the page, OC-1, OC-2, OC-4

## Tasks
| Id | Status |
|---|---|
| T-1 | done |
| T-2 | done |
| T-3 | done |
| T-4 | done |
| T-5 | done |
| T-6 | done |
| T-7 | done |
| T-8 | done |

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|
| AC-21 | Open *Statistics*, *Charts* with own trainings and series | pending |

## Blocker
- None

## Log
- 2026-12-26: created; decisions of the user: free axes, defaults training time and success; separate charts of trainings and runs; own page *Charts* and *Show chart*; several charts; no smoothing; saving of charts is a later spec; 30 series on the chart of runs; about 100 points per stage; no limit for the time of the recording
- 2026-12-26: external review round 1: 14 findings, 8 accepted, 5 partly, 1 decided by the user. Written by Claude claude-opus-5-6, effort medium; reviewer gpt-6.3-astra, effort high
- 2026-12-26: trial of the drawing (results in `spec.md`): own SVG
- 2026-12-26: approved by the user
- 2026-12-26: 0014 merged into `main`; preflight without FAIL (database WARN: the Compose database is stopped, not needed); spec compared with the finished code of 0014, nothing differs; plan written
- 2026-12-26: T-1 to T-4 done (reports/implement-1.md); build, references and 2923 unit tests green, `ml/` 40. Equal returns other than 0 give a finite, very low prediction of the library because of rounding: it is saved as it is (requirement 3) and drawn on the edge (requirement 15)
- 2026-12-26: T-5 to T-8 done (reports/implement-2.md); rebuild 0 warnings, references and 3018 unit tests green
