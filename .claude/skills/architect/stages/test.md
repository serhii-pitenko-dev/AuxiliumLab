# Stage: test

Goal: every acceptance criterion verified by the method the spec gives it (`test`, `one-off`, `manual`).

1. Increase `test round` in `state.md`. Round 7 would exceed the limit: blocker.
2. Delegate to the `tester` subagent: feature id, round, verification tasks from the plan, open finding ids.
3. Read its report `reports/test-<round>.md` (the tester writes it).
4. Record defects in `state.md` with ids `TD-<n>`. A repeated finding: see Repeated findings in SKILL.md.
5. Route what the report contains:
   - blocker or major defects in production code: back to `implement` with those ids;
   - a defect in the tests themselves: back to the tester in the same round, not to the implementer;
   - environment problems (missing SDK, browser, service, tool): a blocker for the user (interactive) or park the feature (batch); never an implement round.
   Only minor defects or none: set `state.md` to `review`, then commit.
6. `manual` criteria: copy them with their steps into the `Manual checks` table of `state.md` (status `pending`).
   - Interactive mode: ask the user to run them, one at a time; record `confirmed <date>`, `failed` (a defect, back to `implement`) or `waived <date>` (only on the user's explicit word).
   - Batch mode: leave them `pending` and list them in the run summary.
