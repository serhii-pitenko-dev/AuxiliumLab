# Stage: review

Goal: an independent review against spec and plan, then done.

1. Increase `review round` in `state.md`. Round 7 would exceed the limit: blocker.
2. Delegate to the `reviewer` subagent: feature folder, `base commit` from `state.md`, round, review focus from the plan, open finding ids. From round 2 also the `reviewed commit` of the round before: the reviewer then checks the open findings and the changes since that commit, not the whole feature again.
   After the round set `reviewed commit` in `state.md` to the commit that was reviewed.
3. Save its report as `reports/review-<round>.md` (the reviewer does not write files).
4. Record findings in `state.md` with ids `RV-<n>`. A repeated finding: see Repeated findings in SKILL.md.
5. Blocker or major findings: back to `implement`, then `test` runs again before the next review round (the test round counter continues).
6. Only minor or none: done.

## Done
- Both modes, right after the commit that sets `done`: `git diff --exit-code main...HEAD -- ":(glob)specs/*/spec.md"`. It compares what is committed for the specs of all features with the approved versions on `main`; the hook covers only the edit tools, this also catches a change made through Bash. Exit code 0: fine. 1: allowed only for this feature's spec and only when the user reopened and approved it on this branch: compare it with that approval commit (its hash is in the `Log` of `state.md`). Any other difference or exit code: the feature is not done, set it back to a blocker.
- Interactive mode: done only when every `manual` check in `state.md` is `confirmed` or `waived`. Set `state.md`: `stage: done`, `status: complete`, minor findings left; then commit on the feature branch. Give the user the final summary (result, branch, minor findings, manual checks) and propose merging the feature branch into `main` (no PRs in this project).
- Batch mode: set `stage: done`; `status: complete`, or `waiting for user` while manual checks are `pending`. Dependent features may start (manual checks cover what automation cannot see; the run summary lists them). Commit, merge the feature with `scripts/batch.ps1 merge <feature>` (`stages/batch.md`, Run), add it to the run summary, take the next feature from the queue.
