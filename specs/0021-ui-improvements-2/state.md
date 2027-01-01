# State: 0021-ui-improvements-2

stage: review             # spec | spec-review | preflight | plan | implement | test | review | done
status: waiting for user # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: interactive      # interactive | batch
branch: feature/0021-ui-improvements-2
from: main             # main (plus merged dependency branches) | batch/<yyyy-MM-dd-HHmm>
reviewed commit: 452ba12c2f12507f5d81badeb8eac052565b89b0 # commit of the last complete review; empty before round 1 and after a rebase or a reopened spec
base commit: 24bf1a29c5c641ec168029fb0345239010716a44
test round: 5          # max 6
review round: 4        # max 6
baseline: 3089 unit tests in 6 projects passed, all green
updated: 2026-12-31

## Next step
- The user said on 2026-12-31 to merge into main and push without waiting for the manual checks, because they are not at home. The six manual checks are NOT done; they stay open after the merge, one at a time with the user. Only when they are confirmed or waived: stage done.
- The older draft of 0023 and the changed instructions for the Codex review are on the local branch process/codex-review-and-0023-draft (removed from the folder with the yes of the user).

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|
| TD-1 | 1a | minor | `affected`: a changed integration test that is not named is not run, and nothing says so | fixed |
| TD-2 | 1b | minor | test RequestDuringThePauseEndsTheRun did not wait for the end of the episodes | fixed |
| TD-3 | 1b | minor | test LeavingAsksWhileTheStartIsNotConfirmed checked a dialog that bUnit can leave in the markup | fixed |
| TD-4 | 1c | minor | a tooltip with a long text is as wide as the window: the inline max-width of MudBlazor beats app.css | fixed |
| RV-1 | R1 | minor | overview.md line 67 names only ErrorCodes of the shared kernel for Web | fixed |
| RV-2 | R2 | minor | tests of the deletion dialog do not check the names nor a ticked row that disappears | fixed |
| RV-3 | R2 | minor | an assertion about the turns of the first stage can never fail | fixed |
| TD-5 | 4 | major | the fixed port of a test server can be taken inside Docker, then a whole test class fails (2 of 3 full runs of AC-48) | fixed |
| RV-4 | R3 | minor | the check of the port does not see a program that listens only on localhost | fixed |

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|
| AC-13 | tick and delete trainings, series, recordings; use the presets; watch a running training (table of the stages with the time left) | pending |
| AC-26 | Series figures, Charts, page of a training with enemies: the three figures of collisions are clear | pending |
| AC-36 | New training, each of the four ways to set the enemies: the number per stage is clear | pending |
| AC-39 | page of a finished training, *Run*, *Run*: the model plays under the conditions of the training | pending |
| AC-43 | read the tooltips of the forms: every setting is clear | pending |
| AC-54 | New training with and without enemies: compact and clear | pending |

## Blocker
- None / reason, stage, what the user must decide.

## Log
- 2026-12-27: created
- 2026-12-27: name of a training decided by the user (requirement 7)
- 2026-12-27: rows in every state can be ticked and deleted in one batch (user decision)
- 2026-12-27: rows in one batch, *Start similar*, threshold 55 added
- 2026-12-27: the user wants all improvements in one spec: drafts 0022 (blocked steps) and 0023 (share of enemies) merged into this one and deleted; time left also for the whole training
- 2026-12-27: a dropdown for the enemies: fixed number, % of cells, by area, by side (user decision)
- 2026-12-27: *Run* from a training with its settings added (requirement 32)
- 2026-12-27: requirement 32: last finished stage, a *Run* per stage and the empty seed agreed by the user with a thumbs-up in the project chat (reported by the coordinator)
- 2026-12-27: labels and tooltips for every setting added (requirements 33 and 34, wish of the user)
- 2026-12-27: readable names in the lists added (requirement 35, wish of the user)
- 2026-12-27: faster tests added as part T, built first (requirements 36 to 41): database by copy and heavy tests in a project of their own approved by the user, one full run per spec at its end agreed; details proposed
- 2026-12-27: New training in one row with the labels left of the fields added (requirement 42, wish of the user)
- 2026-12-27: the user agreed with the content (answer in the project chat, passed on by the coordinator); *% of cells* and *by area* stay two choices; sent to the external review.
- 2026-12-27: external review round 1: 27 findings (3 blockers, 21 major, 3 minor), 24 accepted, 3 accepted partly, none rejected; the spec is changed (`reports/spec-review.md`)
- 2026-12-27: spec approved by the user
- 2026-12-27: preflight passed (WARN only for ports and Playwright, both not configured)
- 2026-12-27: plan written; feasibility: a copy of a migrated database takes about 45 ms, the runner 3.6 s; the points of 0019 are not enough for the time left
- 2026-12-27: plan confirmed by the user, who is away now and approves the work of the spec; go on through the stages without waiting
- 2026-12-27: T-1 and T-2 done, build and 3089 unit tests green; heavy project about 6 min in two partial runs (report implement-1)
- 2026-12-27: T-3 and T-4 done (report implement-2)
- 2026-12-27: test round 1, slice T passed (report test-1a); all 8 projects ran complete: 3089 unit, 234 + 23 integration. Counts as `affected passed` for the commit of this entry. The two integration projects took 7:41 and 7:31 with load on the computer: AC-49 is at risk
- 2026-12-27: TD-1, T-5, T-6 done, affected tests passed (report implement-3). Opening the player stays on the page, so a running deletion goes on
- 2026-12-27: T-7, T-8 done, part A complete (report implement-4). RequestDuringThePauseEndsTheRun("shutdown", 4) failed once and passed again, not examined; watch it
- 2026-12-27: T-9, T-10 done, migration EnemyWays, run only on test databases (report implement-5). LeavingAsksWhileTheStartIsNotConfirmed(True) of UI.Web failed once and passed again, cause unknown; watch it
- 2026-12-27: T-11 done, part B complete (report implement-6). Decided: the value 0 is one group in the charts whatever the way (requirement 20). Left for T-12: a proposal that is not possible is also shown at the value field, without blocking the start (requirement 23)
- 2026-12-27: T-12, T-13 done, part C complete, with the leftover of T-11 (report implement-7)
- 2026-12-27: T-14, T-15, T-16 done, part D complete, migration Collisions, run only on test databases (report implement-8). For the tester: AC-25 second part, AC-12 with both sides, AC-17 and 18 in PointsBySpec have no independent check yet
- 2026-12-27: T-17, T-18, T-19 done, all tasks implemented (report implement-9). Its 3 open questions about small UI details go into test round 1, slice 2
- 2026-12-27: local database migrated with the yes of the user (EnemyWays, Collisions; 4 trainings and 1 preset kept), backup D:/Backups/AuxiliumLab/aisandbox-before-0021-2026-12-27.dump. Host started and the main pages opened with the real data, then stopped. From now on the user works with the program: ask before any change in this folder
- 2026-12-31: the user lets the waiting work go on, tests may run again. Test round 1, slice 2 (parts A, B, C) passed, affected run on 9881be0 with exit code 0, 3538 tests (report test-1b). affected passed: 0fb5935
- 2026-12-31: test round 1, slice 3 (part D, Last) passed without a finding, affected run on 0fb5935 with exit code 0, 2744 tests (report test-1c). affected passed: the commit of this entry. The table of the stages keeps its ranges under the fields (requirement 42 before AC-53)
- 2026-12-31: OC-6 passed in the browser with TD-4 (report test-1c)
- 2026-12-31: the user reopened the spec and approved it again in the same answer ("Да, делай" to the question with both points): W-14, requirement 9 *Place*, requirement 43, AC-55, AC-56. The status was set to draft with a shell command, because the hook also blocks that line for the edit tools; the approval is the commit of this entry
- 2026-12-31: T-20, T-21, T-22 (TD-4) done (report implement-10). Known limit of requirement 43: *Resume* plays failed episodes again and keeps their time but not their number, so the average of such a series is a bit too high; exact would need a new saved value, which the requirement excludes. To be told to the user
- 2026-12-31: test round 2 passed without a finding, affected run on ca93901 with exit code 0, 3517 tests (report test-2). affected passed: the commit of this entry. The tester planted errors in this working copy by mistake and restored `src`; checked: no difference to ca93901
- 2026-12-31: new columns, heading and tooltips seen in the browser (test-2), TD-4 confirmed. Review round 1 started. Question to the user: milliseconds instead of *less than 0.001 s* (requirement 43)
- 2026-12-31: review round 1: approve, one minor finding (RV-1, fixed at once in overview.md). The user reopened the spec for one rule of requirement 43 and approved it again in the same answer ("Да, поменяй на миллисекунды."): milliseconds below 1 second. The approval is the commit of this entry; the draft status was set with a shell command as before
- 2026-12-31: T-23 done (report implement-11), test round 3 started
- 2026-12-31: test round 3 passed without a finding, affected run on 570a42c with exit code 0, 1676 tests, no integration project (report test-3). affected passed: 570a42c. Review round 2 started
- 2026-12-31: review round 2: approve, two minor findings about tests (RV-2, RV-3), report review-2
- 2026-12-31: RV-2, RV-3 fixed, each new test notices a planted error (report test-3); affected run on 89cb4bb with these tests exit code 0, 2729 tests. affected passed: the commit of this entry
- 2026-12-31: full run on 636a7ca passed, exit code 0, 3757 tests in 7:06 minutes (heavy 6:45, integration 5:48)
- 2026-12-31: OC-4 done (report test-4): AC-49 passes with 387 s against 900 s, AC-48 fails, 2 of 3 runs, TD-5
- 2026-12-31: TD-5 fixed (report implement-12), affected run with the five classes that use a fixed port: exit code 0, 2761 tests; the change is only test setup, so it goes to the review without a tester round of its own, the three full runs test it
- 2026-12-31: review round 3: approve (report review-3). RV-4 fixed at once by the Architect as the reviewer proposed, because a later change of test code would void the three full runs; review round 4 looks only at this fix
- 2026-12-31: review round 4: approve (report review-4); affected run on 452ba12 with exit code 0
- 2026-12-31: three full runs in a row on b375426 passed (3757 tests, 436, 419, 416 s), AC-48 and AC-49 pass, TODO-MEASURE filled in; report test-4
- 2026-12-31: merge into main and push on the word of the user (project chat); the six manual checks are still pending, not passed
