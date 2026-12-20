# Batch mode (`/architect queue`)

Goal: the user specs several features, Claude implements them unattended.

## Run
1. Start check (SKILL.md).
2. Read `specs/queue.md` for order and `depends_on`. Derive each feature's status: no `specs/<id>/` folder: planned, skip; `spec.md` not `approved`: skip; otherwise `state.md` stage, read from `feature/<id>` when that branch exists. Take in queue order the approved features whose `state.md` is neither `done` nor `parked`.
3. For each feature run preflight (on its base branch, so the baseline is checked before every feature) -> plan -> implement -> test -> review -> done, sequentially, one feature at a time.
4. A feature with `depends_on` starts only after its dependencies are done (branch base: see Git in SKILL.md).
5. Do not ask the user anything. Every decision that needs the user is a blocker.

## Blocker in batch mode
- Park the feature: `state.md` `status: parked`, reason, stage, what the user must decide. Commit what exists on the feature branch.
- Park every feature that depends on it (directly or transitively), reason `dependency <id> parked`.
- Continue with the next independent feature.
- Red unit-test baseline on `main`: park all remaining features and end the run with the summary; every branch derives from `main`.

## Run summary
Write `specs/runs/<yyyy-MM-dd-HHmm>.md` from `templates/run-summary.md`: per feature done or parked and why, branch, rounds used, minor findings left, criteria needing manual check. Switch to `main`, commit only that file, and end the run by pointing the user to it.

## Permissions for unattended runs
An unattended run stops at every permission prompt. Before the first batch run, the user decides which of these to pre-allow in `.claude/settings.json` (`permissions.allow`). Do not change permissions yourself.
- Edit/Write in `src/**`, `tests/**`, `ml/**`, `specs/**`
- `Bash(dotnet build:*)`, `Bash(dotnet test:*)`, `Bash(dotnet ef:*)` (if the plan has migrations)
- `Bash(git status:*)`, `Bash(git diff:*)`, `Bash(git log:*)`, `Bash(git switch:*)`, `Bash(git add:*)`, `Bash(git commit:*)`
- `Bash(pwsh -NoProfile -File .claude/skills/architect/scripts/preflight.ps1)`
- `Bash(docker info:*)`, `Bash(docker inspect:*)`
- `WebSearch`, `WebFetch` (research)
- Subagents: `Agent(implementer)`, `Agent(tester)`, `Agent(reviewer)`
Never pre-allow push, merge, `git reset --hard`, deletes outside the repo, or package installs.
