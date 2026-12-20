# Stage: implement

Goal: plan tasks implemented or findings fixed, build and tests green.

1. Delegate to the `implementer` subagent: feature id, task ids or finding ids, decisions made since the plan. For a repeated library-related finding, tell it to start with web-research (see Repeated findings in SKILL.md).
2. The `verify-build` hook runs `dotnet build` and `dotnet test` when the implementer stops; it cannot finish red.
3. Read its report `reports/implement-<n>.md`. A reported spec conflict or out-of-plan dependency is a blocker.
4. Mark tasks or findings done in `state.md`, commit.
5. When implement is done, the next stage is always `test`, even if this round fixed review findings. Never go from implement straight to `review`.
