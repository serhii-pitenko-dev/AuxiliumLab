# Review 1: whole feature

Written by the reviewer, saved by the Architect; the coverage is shortened.

**Verdict: approve.** No blocker, no major, 1 minor finding.

- Reviewed commit `0a72dccc7b1094be550fc123a247ef8d92260e68` against `24bf1a29c5c641ec168029fb0345239010716a44` (382 files, +16565 / -2030).
- A review by reading: reference checker, read-only git commands and text searches. No build, test, container or browser was started; that the tests pass is taken from report test-2.

## Mechanical checks
All passed: `check-references.ps1` (exit code 0); no forbidden randomness or time in `Domain/` and `Application/`; `Domain/` without `Infrastructure` or external libraries; only Host and Migrations call `Add<Context>`; Host uses no type of `AiSandBox.UI.Web`; codes of `AppException` from `ErrorCodes`; ADR 0004 (folders, query handlers, results of commands); no added `[Ignore]`, `Assert.Inconclusive`, `[Timeout`.

## Fixed findings
TD-1, TD-2, TD-3 confirmed. TD-4 confirmed in the code (`max-width` on an own element inside the tooltip), not looked at in a browser by the reviewer.

## Findings
| Id | Severity | Place | Problem | Fix |
|---|---|---|---|---|
| RV-1 | minor | `docs/architecture/overview.md:67` | says that Web uses only `ErrorCodes` of the shared kernel, against line 28 and `.claude/rules/frontend.md:19`; since requirement 31 it also uses `EnemyAmount` and `EnemyWay`. A later agent could copy the calculation into the UI | name both |

## Coverage
Production code of all parts read against spec and review focus:
- **T**: gate, scripts, rules, template database, moved heavy tests (15 data rows kept). "Not finished" is recorded before the run, a skipped test does not pass, no test can change the template.
- **A**: confirmed rows are a fixed copy, each sent at most once, nothing after a loss or after leaving the list.
- **B**: whole numbers in hundredths, no `double`, no overflow; the migration keeps the existing values.
- **C**: the form exists only after its source was read; defaults do not replace copied values.
- **D**: null stays null, both parts of a fraction come from the same rows; only nullable columns added; no change found in the order of random draws or the messages to the trainer.
- **Last**: texts agree with requirements 34 and 35.
- **Time per episode**: from the exact time, null without episodes, no new column, in no chart.

Tests: no weakened expectation found; four tests removed because requirements 7 and 32 replace what they checked.

Not read completely: of `DeleteInEveryListTests`, `DeleteSelectedTests`, `FilledFormsTests`, `PlayedTrainingsTests`, `PresetFieldTests`, `NamesOfPagesTests`, `StartSimilarTrainingTests`, `TimeLeftTextTests`, `CollisionsOnAllPagesTests` only names and data rows; not line by line: `EnemyAmountTests`, `EnemyWaysTests`, `EnemyWaysApiTests`, `EnemyWaysMigrationTests`, `LearningPaceTests`, `TrainingTimeLeftTests`, `SavedTrainingTests`, `SavedSeriesTests`. So the criteria are confirmed as implemented, not that every assertion there is strong enough.

Not covered: OC-4, `TODO-MEASURE`, the full run, the manual checks.
