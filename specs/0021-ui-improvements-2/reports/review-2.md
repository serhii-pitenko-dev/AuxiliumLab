# Review 2: whole feature

Written by the reviewer, saved by the Architect, shortened.

**Verdict: approve.** No blocker, no major, 2 minor findings, both about weak assertions in tests. RV-1 confirmed as fixed.

- Reviewed commit `f880d687f4c17b5c477b66449dc85bebcbf20c46` against `24bf1a29c5c641ec168029fb0345239010716a44`.
- A review by reading: reference checker, read-only git commands, text searches. That the tests pass is taken from report test-3.
- All mandatory mechanical checks passed on this commit (the same list as in review-1).

## Findings
| Id | Severity | Place | Problem | Fix |
|---|---|---|---|---|
| RV-2 | minor | `tests/AiSandBox.UI.Web.UnitTests/Shell/DeleteSelectedTests.cs:70-114`, AC-3 | The ten names in the dialog are never checked and only one unfinished row is used; no ticked row disappears while the dialog is open. A dialog with wrong names, or code that reads the rows again after the dialog, would pass. The production code is right today | check all names, a second unfinished row among the ten; remove a ticked row during the dialog and expect that it is still sent |
| RV-3 | minor | `tests/AiSandBox.Simulation.UnitTests/EnemyAmountTests.cs:138,148`, AC-31 | The comparison can never fail (`int.MaxValue` with 202), and the comment is wrong. AC-31 is covered by `EnemyWaysTests.DefaultTurnsKeepBothLimitsInEveryStage` | check the turns of all stages (200, 200, 400, 202), correct the comment |

Not a finding: `CollisionsOnAllPagesTests.cs:81-84` sorts both sides, so it would not see values at the wrong bars; `ChartsRunsTests` checks the order for other values.

## Coverage
- Changes since review 1 read completely; the rest of the production code is unchanged (checked with git diff).
- All 17 test classes that review 1 had not read completely, line by line. Apart from RV-2 and RV-3 their assertions are strong.
- Read again without relying on review 1, no defect found: `full-tests.ps1`, the deletion of several rows from click to database, both migrations, `EnemyAmount`, `LearningPace`, the SQL in `SeriesReader`.

Not covered: OC-4, the full run, the manual checks.
