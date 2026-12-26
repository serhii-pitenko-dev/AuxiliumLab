# State: 0019-statistics-charts

stage: done       # spec | spec-review | preflight | plan | implement | test | review | done
status: complete    # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: interactive      # interactive | batch
branch: feature/0019-statistics-charts   # feature/NNNN-short-name
from: main             # main (plus merged dependency branches) | batch/<yyyy-MM-dd-HHmm>
reviewed commit: 6fc9a95c01a7559c6c68fbce2f6d42288dad498a   # commit of the last complete review; empty before round 1 and after a rebase or a reopened spec
base commit: 81067006b86b7b0deea220b90abce2cb1487c4f7   # HEAD after the dependency merges; the reviewer diffs against it
test round: 1          # max 6
review round: 1        # max 6
baseline: 2899 passed in 6 projects, all green   # unit tests before the feature, e.g. "128 passed, all green"
updated: 2026-12-26

## Next step
- None. Merged into `main`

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
| TD-1 | test 1 | minor | Six integration test classes expected the number of migrations without `TrainingPoints` (tests only) | fixed |
| TD-2 | test 1 | minor | OC-4: the last label of the horizontal axis is cut at the right side when it is long and lies on the end of the axis (7,000,000 steps) | fixed |
| TD-3 | full run | major | `EveryPointIsSavedOnceWithTheNextSave` ended at its limit of 30 s: 278,000 messages, 5.5 s alone and 12 s on a loaded computer; now 10,000 messages (test only) | fixed |
| TD-4 | full run | major | `CancelLeavesThePageAsWithoutALiveRun` ended at the limit of one second that bUnit has for a wait; all page tests now have 30 s, only against a hang (test only) | fixed |
| RV-1 | review 1 | minor | overview, glossary: the point at the end of a stage is missing | fixed |
| RV-2 | review 1 | minor | Rule of Simulation: the reward of the enemies is divided in `TrainingGames` | fixed |

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|
| AC-21 | Open *Statistics*, *Charts* with own trainings and series | confirmed 2026-12-26 |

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
- 2026-12-26: pass (a) of test round 1: AC-1 to AC-8, AC-17 and the API part of AC-16 passed, no defect in the program; full run 3183 passed, `ml/` 43 (reports/test-1.md). Written in a clone while the page was built, taken over with the page
- 2026-12-26: the user looked at the page (own axis for each chart, common one above; *Refresh*): both axes in one row and no *Refresh* were proposed, the user leaves it as it is for now
- 2026-12-26: pass (b) of test round 1: AC-9 to AC-16 and AC-18 passed, no defect; full run on `d01649e` with the new tests 3339 passed, `ml/` 43 (reports/test-1.md). OC-1 passed: two real trainings, sums of the points equal the episodes of all four stages (500, 400, 604, 451), the line of a running training grows. OC-4: all values and axes of both kinds in headless Edge, TD-2
- 2026-12-26: TD-2 repaired by the Architect with a test; build, references and the 874 tests of the UI green
- 2026-12-26: the user has looked at the page and agrees (AC-21 confirmed); go-ahead for the merge into `main` and the push; further changes go into a spec of their own
- 2026-12-26: OC-2 (AC-20, speed) waived by the user, who looks at the speed themself later. Known only from a trial of the script while the full run was going on: adding 9 trainings to 6 charts (20 lines of 1,000 points each) took 3.3 and 3.5 s; the change of the axis was not measured
- 2026-12-26: review round 1: approve; RV-1 and RV-2 (documents) repaired
- 2026-12-26: full run on `34cb675`: exit 2, 3340 passed, 2 failed (TD-3, TD-4). The Architect read the result wrongly, merged into `main` (`92aeac8`) and pushed; this line said "0 failed" there
- 2026-12-26: full run on `74a7e3e`: exit 0, 7 projects, 3342 passed, 0 failed, 0 skipped; `ml/` unchanged since pass (b); done
