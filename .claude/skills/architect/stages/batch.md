# Batch mode (`/architect queue`)

Goal: the user specs several features, Claude implements them unattended.

## Run
1. Start check (SKILL.md). Uncommitted changes: stop and tell the user; do not start.
2. Read the queue in `specs/README.md`. Take features in queue order whose spec is `approved` and state is not `done`.
3. For each feature run preflight -> plan -> implement -> test -> review -> done, sequentially, one feature at a time.
4. A dependent feature starts only after its dependency is done; it branches from `feature/<dependency>`.
5. Do not ask the user anything. Every decision that needs the user is a blocker.

## Blocker in batch mode
- Park the feature: `state.md` `status: parked`, reason, stage, what the user must decide. Commit what exists on the feature branch.
- Park every feature that `depends on` it (directly or transitively), reason `dependency <id> parked`.
- Continue with the next independent feature.

## Run summary
Write `specs/runs/<yyyy-MM-dd-HHmm>.md` from `templates/run-summary.md`: per feature done or parked and why, branch, rounds used, minor findings left, criteria needing manual check. End the run by pointing the user to it.

## Permissions for unattended runs
An unattended run stops at every permission prompt. Before the first batch run, the user decides which of these to pre-allow in `.claude/settings.json` (`permissions.allow`). Do not change permissions yourself.
- Edit/Write in `src/**`, `tests/**`, `ml/**`, `specs/**`
- `Bash(dotnet build:*)`, `Bash(dotnet test:*)`, `Bash(dotnet ef:*)` (if the plan has migrations)
- `Bash(git status:*)`, `Bash(git diff:*)`, `Bash(git log:*)`, `Bash(git switch:*)`, `Bash(git checkout -b:*)`, `Bash(git add:*)`, `Bash(git commit:*)`
- `Bash(powershell -NoProfile -ExecutionPolicy Bypass -File .claude/skills/architect/scripts/preflight.ps1)`
- `Bash(docker info:*)`, `Bash(docker inspect:*)`
- `WebSearch`, `WebFetch` (research)
- Subagents: `Agent(implementer)`, `Agent(tester)`, `Agent(reviewer)`
Never pre-allow push, merge, `git reset --hard`, deletes outside the repo, or package installs.
