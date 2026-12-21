# Batch mode (`/architect queue`)

Goal: the user specs several features, Claude implements them unattended.

## Before every run (user)
- Docker Desktop runs, the computer does not go to sleep.
- The session is in auto mode, and the permission list is installed (see Permissions).
- The workflow the run uses is merged into `main`: every feature branch starts there.
- The user types `/architect queue` with the ids, e.g. `/architect queue 0002 0003 0004`.

## Run
1. Start check (SKILL.md). No ids given: list the approved unfinished features, ask which to run, and do not start.
2. Read `specs/queue.md` for order and dependencies. Derive each feature's status: no `specs/<feature>/` folder: planned, skip; `spec.md` not `approved`: skip; otherwise `state.md` stage, read from `feature/<feature>` when that branch exists. Take, in queue order, the named features that are approved and neither `done` nor `parked`. Never start a feature that was not named, also when it is approved and its dependencies are done. Print the list before the first change.
3. A feature to take that already has a branch was interrupted: do not start the run, tell the user to finish it with `/architect <id>` (see Interrupted run).
4. For each feature run preflight (creates the feature branch, so the baseline is checked before every feature) -> plan -> implement -> test -> review -> done, sequentially, one feature at a time. Set `mode: batch` in its `state.md`. Before the next feature the working tree must be clean; if it is not, end the run and leave the files as they are.
5. A feature with dependencies in `specs/queue.md` starts only after they are done (branch: see Git in SKILL.md).
6. Do not ask the user anything. Every decision that needs the user is a blocker.

## Blocker in batch mode
- Park the feature: `state.md` `status: parked`, reason, stage, what the user must decide. Commit on the feature branch only the files that belong to the feature (check `git status` first; no scratch or diagnostic files).
- Features that depend on it, directly or transitively, are not started and their files are not changed: list them in the run summary as `blocked by <id>`. The next run derives this again from `specs/queue.md`.
- Dependency merge conflict: note the conflicting files, `git merge --abort` (the branch was just created from a clean checkout, so nothing is lost), check that the tree is clean (if not, end the run), then park the feature with these files as the reason. Leave `base commit` empty: it tells the next session that the merge is still missing (see Resuming in SKILL.md).
- One-off UI checks (`Run by` Architect) need a browser and a running Host, which an unattended run does not have yet: park a feature that needs them at the test stage. Decide this before the first UI feature runs in batch.
- Continue with the next independent feature.
- Red unit-test baseline that `main` alone already has (check with `git switch main` and preflight): end the run with the summary, the remaining features as `not started`; every branch derives from `main`.

## Unparking
Only the user clears a blocker, in an interactive session (`/architect <id>`):
1. Show the blocker and what the user must decide. Record the decision and its date in the `Log` of `state.md`, and set `Blocker` to none, `status: in progress`, `mode: interactive`.
2. Commit `state.md`. Continue as in Resuming in SKILL.md: from the stored stage, or from `spec` when the user reopened the spec.
   Round limit or repeated finding: the user decides to change the spec or plan, to accept the finding, or to allow a number of extra rounds. Record it in the `Log`; the counters are not reset.
3. The features it blocked become available to the next run once it is `done`.

## Interrupted run
A restart, a crash or a closed session ends the run. There is no automatic continuation (user decision, 2026-12-21: a restart needs the user anyway).
- Finished features stay on their branches. The user continues the interrupted one with `/architect <id>` (see Resuming in SKILL.md); then `/architect queue` can take the rest.
- No run summary was written: derive the results from the `state.md` files when the user asks.

## Run summary
Write `specs/runs/<yyyy-MM-dd-HHmm>.md` from `templates/run-summary.md`: per named feature done, parked, blocked or not started and why, branch, rounds used, minor findings left, criteria needing manual check, denied actions. Switch to `main`, commit only that file, and end the run by pointing the user to it.

## Permissions
The list is `templates/batch-permissions.json`. Only the user installs or changes the active settings: they copy it to `.claude/settings.local.json` (git-ignored, so it applies on every branch and does not make the tree dirty). If that file already has other entries, they add the rules by hand instead of overwriting it. Never change permission settings yourself.

How it works in auto mode ([permission modes](https://code.claude.com/docs/en/permission-modes)):
- commands in `allow` run at once, `deny` always blocks, everything else is decided by the auto mode classifier;
- writes to `.claude/` always go to the classifier; an allow rule does not cover them;
- `Agent` allow rules are ignored in auto mode, so they are not in the list;
- after 3 classifier blocks in a row or 20 in total Claude Code asks the user again. The run then usually waits; some prompts end after two minutes with the action blocked.

A denied action: do not look for a way around it. If the feature can be finished without it, go on; otherwise park the feature. In both cases write the command, why it was needed and the effect into the `Log` of the feature's `state.md` at once, and later into the run summary. Replace passwords, connection strings and tokens with `<secret>`: both files are committed.

**The list grows from experience** (user decision, 2026-12-21). After a run, go through the denied actions with the user, one at a time: what the command does, what it could harm on the computer, the narrowest rule that covers it. What the user accepts is added to the template, and the user installs it again. Only what cannot harm the user's computer is proposed.
Never proposed: push, merge into `main`, `git reset --hard`, deletes outside the repository, installing programs.
