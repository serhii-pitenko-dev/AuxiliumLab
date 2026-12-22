# Stage: implement

Goal: plan tasks implemented or findings fixed, build and tests green.

1. Delegate to the `implementer` subagent: feature id, task ids or finding ids, decisions made since the plan. For findings also the location and the files to read; do not ask for measurements or explanations beyond the finding. For a repeated library-related finding, tell it to start with web-research (see Repeated findings in SKILL.md).
2. The `verify-build` hook runs `dotnet build`, the reference checker and the unit tests when the implementer stops and sends it back while they are red, up to 3 times per implementer run.
3. Run `dotnet build`, `pwsh -NoProfile -File engineering/check-references.ps1` (no output, exit 0) and the unit tests yourself after the implementer returns (the hook may have let a red implementer stop). Still red: send it back once with the errors; red again is a blocker. Do not run the integration tests (the tester does) and do not read the whole diff (the reviewer does): read the report, `git diff --stat`, and the code only where the report names a deviation, an open question or a choice the plan left open.
4. Read its report `reports/implement-<n>.md`. A reported spec conflict or out-of-plan dependency is a blocker.
5. Mark tasks or findings done in `state.md`, then commit.
6. When implement is done, the next stage is always `test`, even if this round fixed review findings. Never go from implement straight to `review`.
