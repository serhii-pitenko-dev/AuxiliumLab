# Stage: review

Goal: an independent review against spec and plan, then done.

1. Increase `review round` in `state.md`. Round 7 would exceed the limit: blocker.
2. Delegate to the `reviewer` subagent: feature id, round, review focus from the plan, open finding ids. Save its report as `reports/review-<round>.md`.
3. Record findings in `state.md` with ids `RV-<n>`. A repeated finding: see "Repeated findings" in SKILL.md.
4. Blocker or major findings: back to `implement`, then `test` runs again before the next review round (the test round counter continues).
5. Only minor or none: done.

## Done
- Set `state.md`: `stage: done`, list minor findings left.
- Commit on the feature branch.
- Interactive mode: summarize for the user and propose merge or PR. Do not push or open a PR without the user's go-ahead.
- Batch mode: add the feature to the run summary, take the next feature from the queue.
