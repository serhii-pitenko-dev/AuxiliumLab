# Stage: review

Goal: an independent review against spec and plan, then done.

1. Increase `review round` in `state.md`. Round 7 would exceed the limit: blocker.
2. Delegate to the `reviewer` subagent: feature folder, `base commit` from `state.md`, round, review focus from the plan, open finding ids.
3. Save its report as `reports/review-<round>.md` (the reviewer has no write access).
4. Record findings in `state.md` with ids `RV-<n>`. A repeated finding: see Repeated findings in SKILL.md.
5. Blocker or major findings: back to `implement`, then `test` runs again before the next review round (the test round counter continues).
6. Only minor or none: done.

## Done
- Set `state.md`: `stage: done`, list minor findings left. Commit on the feature branch.
- Interactive mode: give the user the final summary (result, branch, minor findings, manual checks) and propose merging the feature branch into `main` (no PRs in this project).
- Batch mode: add the feature to the run summary, take the next feature from the queue.
