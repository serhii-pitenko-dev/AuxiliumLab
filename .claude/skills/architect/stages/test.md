# Stage: test

Goal: every acceptance criterion covered by passing tests.

1. Increase `test round` in `state.md`. Round 7 would exceed the limit: blocker.
2. Delegate to the `tester` subagent: feature id, round, test tasks from the plan, open finding ids.
3. Read its report `reports/test-<round>.md` (the tester writes it).
4. Record findings in `state.md` with ids `TD-<n>`. A repeated finding: see Repeated findings in SKILL.md.
5. Blocker or major findings: back to `implement` with those ids. Only minor or none: commit, move to `review`.
6. Criteria that cannot be automated: interactive mode, agree a manual check with the user; batch mode, list them in the run summary.
