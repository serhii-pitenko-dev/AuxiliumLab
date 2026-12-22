# Stage: test

Goal: every acceptance criterion verified by the method the spec gives it (`test`, `one-off`, `manual`).

1. Increase `test round` in `state.md`. Round 7 would exceed the limit: blocker.
2. Delegate to the `tester` subagent: feature id, round, verification tasks from the plan, open finding ids.
   - Round 1: everything the plan names.
   - Later rounds: the fixed findings, new tests only where a fix is not covered, and the full test run. Repeat a one-off check only when a change since its last pass touches what it measures; say which ones in the delegation.
   - A measurement follows the plan: no more rounds than it names. When the result is too close to the limit to decide, the tester reports that; interactive mode: you decide with the user, batch mode: a blocker. Nobody adds rounds on their own.
3. Read its report `reports/test-<round>.md` (the tester writes it). Its full test run counts; do not repeat it.
4. One-off checks with `Run by` Architect in the plan: run them yourself, UI checks in a browser, and add the steps, the observed result and pass/fail to the test report. A failure is a defect, at least major. A screenshot is optional and is not committed. No browser is an environment problem (step 6).
5. Record defects in `state.md` with ids `TD-<n>`. A repeated finding: see Repeated findings in SKILL.md.
6. Route what the report contains:
   - blocker or major defects in production code: back to `implement` with those ids;
   - a defect in the tests themselves: back to the tester in the same round, not to the implementer;
   - environment problems (missing SDK, browser, service, tool): a blocker for the user (interactive) or park the feature (batch); never an implement round.
   Only minor defects or none: set `state.md` to `review`, then commit.
7. `manual` criteria: copy them with their steps into the `Manual checks` table of `state.md` (status `pending`).
   - Interactive mode: ask the user to run them, one at a time; record `confirmed <date>`, `failed` (a defect, back to `implement`) or `waived <date>` (only on the user's explicit word).
   - Batch mode: leave them `pending` and list them in the run summary.
