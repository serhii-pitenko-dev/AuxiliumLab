# Stage: implement

Goal: plan tasks implemented or findings fixed, build and tests green.

1. Delegate to the `implementer` subagent: feature id, task ids or finding ids, decisions made since the plan. For a repeated library-related finding, tell it to start with web-research (see Repeated findings in SKILL.md).
2. The `verify-build` hook runs `dotnet build`, the reference checker and the unit tests when the implementer stops and sends it back while they are red, up to 3 times per implementer run.
3. Run `dotnet build`, `pwsh -NoProfile -File engineering/check-references.ps1` (no output, exit 0) and the unit tests yourself after the implementer returns (the hook may have let a red implementer stop). Still red: send it back once with the errors; red again is a blocker.
4. Read its report `reports/implement-<n>.md`. A reported spec conflict or out-of-plan dependency is a blocker.
5. Mark tasks or findings done in `state.md`, then commit.
6. When implement is done, the next stage is always `test`, even if this round fixed review findings. Never go from implement straight to `review`.
