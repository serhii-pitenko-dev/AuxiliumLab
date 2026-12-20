# Stage: review

Goal: an independent review before the feature is considered done.

1. Delegate to the `reviewer` subagent with the feature id. Save its report to `reports/review.md`.
2. Go through findings with the user: fix (implementer), accept as is, or defer (record where).
3. After fixes, re-run verify and review as needed.
4. On verdict approve: set `state.md` to `stage: done`, summarize the result for the user, propose commit/PR. Do not push or open a PR without the user's go-ahead.
