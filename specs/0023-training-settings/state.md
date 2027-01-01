# State: 0023-training-settings

stage: done            # spec | spec-review | preflight | plan | implement | test | review | done
status: complete
mode: interactive      # interactive | batch
branch: feature/0023-training-settings
from: main             # main (plus merged dependency branches) | batch/<yyyy-MM-dd-HHmm>
reviewed commit: a1aff062fe2ab8e07e5fa4b571e792c7266a6799 # commit of the last complete review; empty before round 1 and after a rebase or a reopened spec
base commit: 61cff9ba86ca3a7b0d70699b95e0db0bbfe1b915
test round: 2          # max 6
review round: 1        # max 6
baseline: 3469 tests in 6 projects, all green
updated: 2027-01-01

## Next step
- None. Minor left: RV-1. AC-32 was waived by the user, not checked. Proposed texts for `.claude/rules` in `reports/implement-6.md` wait for the answer of the user.
- In the summary for the user: recordings with probabilities take 2.25 times the bytes in the database (4.2 to 9.4 MB for 100 episodes), 8% more memory; the UI has no dark theme.

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|
| TD-1 | 1 | major | Player: the wrapper of the dropdown grows in `.player-side`, the journal loses about half of its height | fixed |
| TD-2 | 1 | minor | New training, number of a stage: after the reset (button, or emptying and Tab) the focus is lost and a field stays painted as focused | fixed |
| RV-1 | 1 | minor | `StageEnemiesField.razor`: the comment and a test name say that text that is no number stays; only its error stays | minor-left |

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|
| AC-32 | New training with both sides learning: read the labels of the two kinds of penalty. Run with enemies: choose an enemy, read journal and panel | waived 2027-01-01 |

## Blocker
- None.

## Log
- 2026-12-30: spec written by claude-opus-5-6, effort medium. Not committed and no row in `specs/queue.md` yet: the user may be testing in this folder. Both to do before the approval; depends on 0021.
- 2026-12-30: review request sent to a new local Codex session (gpt-6.3-astra, high).
- 2026-12-30: review answered: 1 blocker, 16 major, 2 minor. Decisions wait for the reset of the weekly limit (2026-12-31 16:00).
- 2026-12-31: SR-1 to SR-19 decided: 14 accepted, 5 accepted partly, none rejected; spec updated.
- 2026-12-31: approved by the user ("Да, утверждаю"). Reviewed by gpt-6.3-astra, effort high.
- 2027-01-01: the user started 0023 before 0024. Preflight without FAIL (the container of the database was off; the tests start their own). Unit tests: 3469 tests in 6 projects, all green.
- 2027-01-01: plan written. Two of the three assumptions of the spec are confirmed (2x1 with the real trainer, the real number of enemies); the size of the JSON is measured in OC-3. See Feasibility checks in `plan.md`.
- 2027-01-01: plan confirmed by the user ("Да, я все подтверждаю. Начинай работу."), with all stages up to the checks without further questions. Not covered: merge into `main`, push, migrations on the local database.
- 2027-01-01: T-1 to T-3 done (`reports/implement-1.md`); build, references and 3514 unit tests green. Accepted: the proposal query keeps its check of the room in Host (no request key there); a number without room has the code `InvalidEpisodeSetup`; API field `gamesWithFewerEnemies`. For TT-3: the refusal of series and presets over the API with its field path has no test yet.
- 2027-01-01: T-4 to T-6 done (`reports/implement-2.md`); build, references and 3564 unit tests green. To look at in the browser with OC-2: width of the column of the enemies, typing the same number, emptying and the reset button with the keyboard (workaround for MudBlazor in `StageEnemiesField.razor`).
- 2027-01-01: T-7 to T-9 done (`reports/implement-3.md`); build, references and 3587 unit tests green. For TT-4, TT-5, TT-6: price 0 against the base commit (AC-15) and both halves of AC-18 have no test yet. To look at with OC-2: long labels of the step penalties and the line of the price in a narrow window.
- 2027-01-01: T-10 to T-12 done (`reports/implement-4.md`); build, references and 3636 unit tests green. Accepted: `StepRange.Hero` is the id 0; an id that is no actor of the episode is 400 `InvalidEpisodeSetup`. For TT-7, TT-8: the section "Not proven by my tests" of the report.
- 2027-01-01: T-13 to T-15 done (`reports/implement-5.md`); build, references and 3667 unit tests green. Nothing of part D was tried in the running application yet: OC-2 needs also the keyboard in the dropdown, ring and click on 150x100, Run with enemies and a model.
- 2027-01-01: T-16 done (`reports/implement-6.md`), all tasks implemented, 3667 unit tests green. Proposed for `.claude/rules` (the user decides at done): `EnemyAmount` also calculates the room (`frontend.md`, `shared-kernel.md`), and where the room is checked (`simulation.md`); texts in the report.
- 2027-01-01: test round 1: tester without defects, 4,024 tests passed (all projects completely), Python 44; OC-1, OC-3 passed; OC-2 found TD-1, TD-2.
- 2027-01-01: affected passed: 01b50982e48bbcdf68a9280d15ab5bf1ace1515c
- 2027-01-01: test round 2: TD-1, TD-2 confirmed, OC-2 complete; affected passed: ec37e595a5e46671b91463eb0195247064451ec7
- 2027-01-01: review round 1: approve, RV-1 minor.
- 2027-01-01: full run passed: 4,026 tests on bdf4c5d; `check` exit 0; `spec.md` files equal to `main`.
- 2027-01-01: local database backed up and migrated on the word of the user; AC-32 waived by the user ("I will not test anything for now"); merge into main on their word.
