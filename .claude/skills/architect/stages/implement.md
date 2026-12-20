# Stage: implement

Goal: plan tasks implemented, build and tests green.

1. Delegate to the `implementer` subagent, one task or a small coherent group at a time. Prompt: feature id, task ids, anything decided since the plan.
2. The `verify-build` hook runs build and tests when the implementer stops; it cannot finish red.
3. Read its report in `reports/implement-<task>.md`. Resolve open questions with the user; never let a spec problem be fixed in code silently.
4. Mark tasks done in `state.md` after each run.
5. When all implementation tasks are done, move to stage `verify`.
