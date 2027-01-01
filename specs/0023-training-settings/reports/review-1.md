# Review report, round 1: 0023-training-settings

- **Reviewed commit:** `a1aff062fe2ab8e07e5fa4b571e792c7266a6799`, whole feature against `61cff9ba86ca3a7b0d70699b95e0db0bbfe1b915`.
- **Verdict: approve.** No blocker, no major, one minor.
- **How:** reading code, migrations and tests; reference checker; read-only git and grep. No tests, no build (test results are those of `test-1.md` and `test-2.md`).

## Mechanical checks
All pass: `check-references.ps1` (exit 0); no forbidden randomness or time in `Domain/` and `Application/`; no `Infrastructure` or external library in `Domain/`; `Add<Context>` only in Host and Migrations; no UI type in Host; the 23 `AppException` subtypes take their code from `ErrorCodes`; commands and queries by ADR 0004. `contracts/`, `ml/trainer`, project files and `engineering/` are unchanged.

## Findings marked fixed
TD-1 and TD-2: fixed, confirmed by reading (the heights and the focus in the browser are from `test-2.md`).

## New findings
**RV-1, minor: the comment on text that is no number is wrong.**
- Location: `StageEnemiesField.razor:20` and `:71-77`; `TrainingWithEnemiesPageTests.cs:579`.
- The comment says "It stays there with its error". In the browser only the error stays and the field is empty. The test `TextThatIsNoNumberStaysWithItsErrorUntilItIsSetBack` claims the same in its name, but asserts only `aria-invalid`. While the error is there, the name of the training keeps its `m` and the turns are checked with a number that is not shown.
- The spec is not broken: it says nothing about such text, the start is blocked, and the button sets the number back.
- Suggested: correct the comment and the name of the test; keeping the text is optional.

## Review focus
All eight points of the plan are met: room only for new work and after the key; one place for the number of a stage; random order, inputs, messages and the draw unchanged (stored hashes of the base commit); a hit belongs to its decision; null never becomes 0; old versions and `null` against missing; late answers, one read for the next move and at most 10 pieces of 100 steps; migrations give no price to a side that has not learned.

## Accepted decisions
None of the five contradicts the spec.

## Acceptance criteria
AC-1 to AC-29 and AC-33 are implemented, each with a fitting test or check. For the summary:
- AC-8: the part with the real trainer is the one-off check OC-1; the automatic test uses the scripted trainer.
- AC-22: that rounded percents would choose another action is proven in a unit test of the draw, not on the stored episode.
- AC-30: there is no dark theme to check.
- AC-32: manual check of the user, pending.
