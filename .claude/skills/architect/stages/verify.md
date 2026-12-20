# Stage: verify

Goal: every acceptance criterion covered by passing tests.

1. Delegate to the `tester` subagent with the feature id and test tasks from the plan.
2. Read `reports/test.md`. For each defect, send a fix task to the implementer, then re-run the tester.
3. Criteria that cannot be automated: agree with the user how to check them manually and record the result.
4. When all criteria pass, update `state.md` and move to stage `review`.
