# Stage: test

Goal: every acceptance criterion verified by the method the spec gives it (`test`, `one-off`, `manual`).

1. Increase `test round` in `state.md`. Round 7 would exceed the limit: blocker.
2. Delegate to the `tester` subagent: feature id, round, verification tasks from the plan, open finding ids.
   - Round 1: everything the plan names.
   - Later rounds: the fixed findings, new tests only where a fix is not covered, and the affected tests: `pwsh -NoProfile -File engineering/full-tests.ps1 affected <base>`, where `<base>` is the commit of the last full test run that passed; name it in the delegation. It takes all tests unless only the UI changed since then. No passed full run yet: the full test run. A one-off check counts from an earlier round only with a pass, its report and the reason why no change since then affects it, also not indirectly (shared code, serialization, saving). In doubt repeat it. Say in the delegation which ones to repeat; the same rule holds for the checks of step 4.
   - Measurements: the section Measurements in `stages/plan.md`. Delegate them separately, after the rest of the round has passed, and tell the user before and after.
3. Read its report `reports/test-<round>.md` (the tester writes it). Its full test run counts and is not repeated when the report proves it (command without a filter, every project of `tests/`, numbers, exit code, on the final code and tests) and you commit exactly the tests it ran on. For the merge into `main` it does not count: that needs a run of `engineering/full-tests.ps1` on a commit. In a later round the `affected` run counts in its place, when the report names its base commit. Otherwise the round is not finished.
4. One-off checks with `Run by` Architect in the plan: run them yourself, UI checks in a browser, and add the steps, the observed result and pass/fail to the test report. A failure is a defect, at least major. A screenshot is optional and is not committed. No browser is an environment problem (step 6).
5. Record defects in `state.md` with ids `TD-<n>`. A repeated finding: see Repeated findings in SKILL.md.
6. Route what the report contains:
   - blocker or major defects in production code: back to `implement` with those ids;
   - a defect in the tests themselves: back to the tester in the same round, not to the implementer;
   - environment problems (missing SDK, browser, service, tool): a blocker for the user (interactive) or park the feature (batch); never an implement round.
   - a measurement that is `undecided`: never a pass. Interactive mode: the user decides, and the decision goes into the `Log` of `state.md` (a changed criterion only by reopening the spec); batch mode: a blocker.
   Only minor defects or none, and nothing undecided: set `state.md` to `review`, then commit.
7. `manual` criteria: copy them with their steps into the `Manual checks` table of `state.md` (status `pending`).
   - Interactive mode: ask the user to run them, one at a time; record `confirmed <date>`, `failed` (a defect, back to `implement`) or `waived <date>` (only on the user's explicit word).
   - Batch mode: leave them `pending` and list them in the run summary.
