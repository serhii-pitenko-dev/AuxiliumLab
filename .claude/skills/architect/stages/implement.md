# Stage: implement

Goal: plan tasks implemented, build and tests green.

1. Delegate to the `implementer` subagent: feature id, task ids (or finding ids when looping back from test/review), decisions made since the plan.
2. The `verify-build` hook runs `dotnet build` and `dotnet test` when the implementer stops; it cannot finish red.
3. Read its report `reports/implement-<n>.md`. A reported spec conflict or out-of-plan dependency is a blocker.
4. Mark tasks or findings done in `state.md`, commit.
5. Next: `test` (first pass or after a test round), or `review` (after a review round).
