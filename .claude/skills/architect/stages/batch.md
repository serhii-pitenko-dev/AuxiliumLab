# Batch mode (`/architect queue`)

Goal: the user specs several features, Claude implements them unattended.

## Before the first batch run
Batch mode is not ready until these gaps are closed (found in the external review of the workflow, 2026-12-20, `specs/0001-solution-skeleton/reports/spec-review.md`). Until then `/architect queue` stops and tells the user.
- Resume by stored stage: preserve baseline, base commit, plan, finding ids and round counters; separate revalidating the environment from initializing the feature; test a restart in the middle of a test round and between writing a report and committing `state.md` (WF-03).
- A dependency merge conflict leaves the branch mid-merge, so the feature cannot be committed and parked as below: define recovery from the pre-merge commit, or stop with instructions (WF-04).
- Dependents of a parked feature that have no branch yet: derive "blocked by dependency" in the run summary instead of writing their `state.md`; recompute when the prerequisite is resolved (WF-05).
- Unparking: who clears a blocker, what evidence, which stage comes next, which checks repeat (WF-06).
- Interrupted work: an interactive recovery path for a dirty working tree (feature branch, last committed state, pending diff, reports) decided with the user; never infer ownership of uncommitted edits from the branch name (WF-09).
- `guard-specs` covers Edit/Write/MultiEdit only: compare an approved `spec.md` with its approved commit before done, so a change through Bash is caught too (AU-01).
- One-off UI checks run by the Architect need browser tools and a running Host: decide how an unattended run gets both, and add them to the permissions below.
- `preflight.ps1` always exits 0: return distinct codes for success, prerequisite failure and script failure, and update its callers (AU-03).

## Run
1. Start check (SKILL.md).
2. Read `specs/queue.md` for order and dependencies. Derive each feature's status: no `specs/<feature>/` folder: planned, skip; `spec.md` not `approved`: skip; otherwise `state.md` stage, read from `feature/<feature>` when that branch exists. Take in queue order the approved features whose `state.md` is neither `done` nor `parked`.
3. For each feature run preflight (creates the feature branch, so the baseline is checked before every feature) -> plan -> implement -> test -> review -> done, sequentially, one feature at a time.
4. A feature with dependencies in `specs/queue.md` starts only after they are done (branch: see Git in SKILL.md).
5. Do not ask the user anything. Every decision that needs the user is a blocker.

## Blocker in batch mode
- Park the feature: `state.md` `status: parked`, reason, stage, what the user must decide. Commit what exists on the feature branch.
- Park every feature that depends on it (directly or transitively), reason `dependency <id> parked`.
- Continue with the next independent feature.
- Red unit-test baseline that `main` alone already has (check with `git switch main` and preflight): park all remaining features and end the run with the summary; every branch derives from `main`.

## Run summary
Write `specs/runs/<yyyy-MM-dd-HHmm>.md` from `templates/run-summary.md`: per feature done or parked and why, branch, rounds used, minor findings left, criteria needing manual check. Switch to `main`, commit only that file, and end the run by pointing the user to it.

## Permissions for unattended runs
An unattended run stops at every permission prompt. Before the first batch run, the user decides which of these to pre-allow in `.claude/settings.json` (`permissions.allow`). Do not change permissions yourself.
- Edit/Write in `src/**`, `tests/**`, `ml/**`, `specs/**`
- `Bash(dotnet build:*)`, `Bash(dotnet test:*)`, `Bash(dotnet ef:*)` (if the plan has migrations)
- `Bash(git status:*)`, `Bash(git diff:*)`, `Bash(git log:*)`, `Bash(git switch:*)`, `Bash(git merge --no-edit feature/*)`, `Bash(git add:*)`, `Bash(git commit:*)`
- `Bash(pwsh -NoProfile -File .claude/skills/architect/scripts/preflight.ps1)`
- `Bash(pwsh -NoProfile -File engineering/check-references.ps1)`
- `Bash(docker info:*)`, `Bash(docker inspect:*)`
- `WebSearch`, `WebFetch` (research)
- Subagents: `Agent(implementer)`, `Agent(tester)`, `Agent(reviewer)`
Never pre-allow push, merge into `main`, `git reset --hard`, deletes outside the repo, or package installs.
