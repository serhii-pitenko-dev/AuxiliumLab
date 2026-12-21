# Batch mode (`/architect queue`)

Goal: the user specs several features, Claude implements them unattended.

## Before every run (user)
- Docker Desktop runs, the computer does not go to sleep.
- The session is in auto mode, and the permission list is installed (see Permissions).
- The user types `/architect queue`.

## Run
1. Start check (SKILL.md).
2. Read `specs/queue.md` for order and dependencies. Derive each feature's status: no `specs/<feature>/` folder: planned, skip; `spec.md` not `approved`: skip; otherwise `state.md` stage, read from `feature/<feature>` when that branch exists. Take in queue order the approved features whose `state.md` is neither `done` nor `parked`.
3. A feature to take that already has a branch was interrupted: do not start the run, tell the user to finish it with `/architect <id>` (see Interrupted run).
4. For each feature run preflight (creates the feature branch, so the baseline is checked before every feature) -> plan -> implement -> test -> review -> done, sequentially, one feature at a time. Set `mode: batch` in its `state.md`.
5. A feature with dependencies in `specs/queue.md` starts only after they are done (branch: see Git in SKILL.md).
6. Do not ask the user anything. Every decision that needs the user is a blocker.

## Blocker in batch mode
- Park the feature: `state.md` `status: parked`, reason, stage, what the user must decide. Commit what exists on the feature branch.
- Features that depend on it, directly or transitively, are not started and their files are not changed: list them in the run summary as `blocked by <id>`. The next run derives this again from `specs/queue.md`.
- Dependency merge conflict: `git merge --abort` (the branch was just created from a clean checkout, so nothing is lost), then park the feature with the conflicting files as the reason.
- One-off UI checks (`Run by` Architect) need a browser and a running Host, which an unattended run does not have yet: park a feature that needs them at the test stage. Decide this before the first UI feature runs in batch.
- Continue with the next independent feature.
- Red unit-test baseline that `main` alone already has (check with `git switch main` and preflight): end the run with the summary; every branch derives from `main`.

## Unparking
Only the user clears a blocker, in an interactive session (`/architect <id>`):
1. Show the blocker and what the user must decide. Record the decision and its date in the `Log` of `state.md`, and set `Blocker` to none, `status: in progress`, `mode: interactive`.
2. Continue as in Resuming in SKILL.md: from the stored stage, or from `spec` when the user reopened the spec.
3. The features it blocked become available to the next run once it is `done`.

## Interrupted run
A restart, a crash or a closed session ends the run. There is no automatic continuation (user decision, 2026-12-21: a restart needs the user anyway).
- Finished features stay on their branches. The user continues the interrupted one with `/architect <id>` (see Resuming in SKILL.md); then `/architect queue` can take the rest.
- No run summary was written: derive the results from the `state.md` files when the user asks.

## Run summary
Write `specs/runs/<yyyy-MM-dd-HHmm>.md` from `templates/run-summary.md`: per feature done, parked or blocked and why, branch, rounds used, minor findings left, criteria needing manual check, denied actions. Switch to `main`, commit only that file, and end the run by pointing the user to it.

## Permissions
The list is `templates/batch-permissions.json`. Only the user installs or changes the active settings: they copy it to `.claude/settings.local.json` (git-ignored, so it applies on every branch and does not make the tree dirty). Never change permission settings yourself.

How it works in auto mode ([permission modes](https://code.claude.com/docs/en/permission-modes)):
- commands in `allow` run at once, `deny` always blocks, everything else is decided by the auto mode classifier;
- writes to `.claude/` always go to the classifier; an allow rule does not cover them;
- `Agent` allow rules are ignored in auto mode, so they are not in the list;
- after 3 blocked actions in a row or 20 in total Claude Code asks the user again, and the run waits.

A denied action: do not look for a way around it. If the feature can be finished without it, go on; otherwise park the feature. In both cases record the exact command, why it was needed and the effect in the run summary.

**The list grows from experience** (user decision, 2026-12-21). After a run, go through the denied actions with the user, one at a time: what the command does, what it could harm on the computer, the narrowest rule that covers it. What the user accepts is added to the template, and the user installs it again. Only what cannot harm the user's computer is proposed.
Never proposed: push, merge into `main`, `git reset --hard`, deletes outside the repository, installing programs.
