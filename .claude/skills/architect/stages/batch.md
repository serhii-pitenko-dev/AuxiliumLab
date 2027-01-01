# Batch mode (`/architect queue`)

Goal: the user specs several features, Claude implements them unattended.

**Decision: the features of a run are stacked on a batch branch** (user decision, 2026-12-21). In the first run 0002 and 0003 both started from `main`: each was green alone, together they conflicted in 8 files and had never been built or tested as one. Now every feature starts from the result of the one before. The price: a later feature contains the earlier ones, so the user accepts the whole run or its first features, not a later one without an earlier one.

The Git steps where a mistake would be costly are in `scripts/batch.ps1`. It checks first and refuses when something is not as expected. A refusal ends the run with the reason in the run summary; do not do the step by hand.

## Before every run (user)
- Docker Desktop runs, the computer does not go to sleep.
- The session is in auto mode, and the permission list is installed (see Permissions).
- The workflow the run uses and everything finished earlier are merged into `main`: the batch branch starts there. `main` does not change during the run.
- The user types `/architect queue` with the ids, e.g. `/architect queue 0002 0003 0004`.

## Run
1. Start check (SKILL.md). No ids given: list the approved unfinished features, ask which to run, and do not start.
2. Read `specs/queue.md` for order and dependencies. Derive each feature's status: no `specs/<feature>/` folder: planned, skip; `spec.md` not `approved`: skip; otherwise `stage` and `status` in `state.md`, read from `feature/<feature>` when that branch exists. Take, in queue order, the named features that are approved and neither `done` (stage) nor `parked` (status). Never start a feature that was not named, also when it is approved and its dependencies are done. Print the list before the first change, with the features whose spec has a limit on speed or memory: the computer must be quiet while they are measured.
3. A feature to take that already has a branch was interrupted: do not start the run, tell the user to finish it with `/architect <id>` (see Interrupted run).
4. `pwsh -NoProfile -File .claude/skills/architect/scripts/batch.ps1 start` creates the batch branch. It refuses when a finished feature is not merged into `main`: do not start the run, name the feature. The user has it merged (see Accepting a run) or decides not to use it for now; then set `status: parked` with the reason in its `state.md`.
5. For each feature, sequentially, one at a time:
   - Its dependencies in `specs/queue.md` must be on the batch branch: their `state.md` there says `stage: done`. Otherwise it is `blocked by <id>`: do not start it. Nothing else is merged into a feature branch in batch mode.
   - On the batch branch: preflight (creates the feature branch from it, so the baseline is checked together with the features finished before) -> plan -> implement -> test -> review -> full run (`stages/review.md`) -> done. Set `mode: batch` and `from: batch/<...>` in its `state.md`.
   - One-off UI checks (`Run by` Architect) are done in the run (user decision, 2026-12-24): start the Compose database and Host yourself, check in the built-in browser, and stop Host afterwards. Only when the browser or Host really does not work, it is an environment problem (`stages/test.md`, step 6).
   - After done: `pwsh -NoProfile -File .claude/skills/architect/scripts/batch.ps1 merge <feature>`. It refuses a feature without a passed full run that covers it, checks the committed specs and leaves the batch branch checked out.
   - Before the next feature the working tree must be clean; if it is not, end the run and leave the files as they are.
6. Finish (below).
7. Do not ask the user anything after the start. Every decision that needs the user is a blocker.
8. External reviews: the run makes those about defects itself, without asking, and no others ([codex-review.md](../codex-review.md#when)).

## Finish
The same steps at the end of a run and, in an interactive session, after an interrupted one.
1. Switch to the batch branch. The working tree must be clean; if it is not, stop and leave the files as they are.
2. Nothing was merged into the batch branch: skip the tests, there is nothing to accept.
3. `pwsh -NoProfile -File engineering/full-tests.ps1 check` (its exit code is the result). The full run of the last merged feature covers this commit and contains the features before it, so it is not repeated. Only when no run covers the commit, for example after `main` was merged in: Full run (`stages/review.md`) on it.
4. Write the run summary (below) with the tested commit and the result: `passed`, `failed` with the failing tests, or `not run` with the reason. Commit only that file.
5. `passed`: propose accepting the run. Anything else: do not propose it. Do not repair a red result in the run.

Repairing a red result, interactive session: record the failing tests as findings (`TD-<n>`) in the `state.md` of the last merged feature, set it back to `implement` on its branch, and go through test and review again. Then merge its branch into the batch branch with `git merge --no-edit` and repeat Finish.

## Accepting a run
Only after the user's go-ahead, interactive session. **What is merged into `main` is always a commit that contains `main` and on which all tests passed.**
- The whole run: the batch branch. Only its first features: list the merges with `git log --oneline --first-parent main..batch/<...>` and create `batch/<...>-part` at the merge commit of the last wanted feature (not at its feature branch); take over the run summary with a line on what was accepted.
- `main` has changed since the start of the run: merge `main` into this branch first.
- The commit differs from the tested one by more than the run summary: Finish, step 3, again.
- `pwsh -NoProfile -File engineering/full-tests.ps1 merge <branch>`.
- A finished feature that the user did not accept: `status: parked` with the reason in its `state.md`, on its branch.

## Blocker in batch mode
- Park the feature: `state.md` `status: parked`, reason, stage, what the user must decide. Commit on the feature branch only the files that belong to the feature (check `git status` first; no scratch or diagnostic files). It is not merged into the batch branch. Switch to the batch branch and continue with the next independent feature.
- Features that depend on it, directly or transitively, are not started and their files are not changed: list them in the run summary as `blocked by <id>`. The next run derives this again from `specs/queue.md`.
- Red unit-test baseline: the batch branch itself is broken, so end the run with Finish, the remaining features as `not started`.

## Unparking
Only the user clears a blocker, in an interactive session (`/architect <id>`):
1. Show the blocker and what the user must decide. Record the decision and its date in the `Log` of `state.md`, and set `Blocker` to none, `status: in progress`, `mode: interactive`.
2. Commit `state.md`. Move the feature to `main` (below). Continue as in Resuming in SKILL.md: from the stored stage, or from `spec` when the user reopened the spec.
   Round limit or repeated finding: the user decides to change the spec or plan, to accept the finding, or to allow a number of extra rounds. Record it in the `Log`; the counters are not reset.
3. The features it blocked become available to the next run once it is `done` and merged into `main`.

## Interrupted run
A restart, a crash or a closed session ends the run. There is no automatic continuation (user decision, 2026-12-21: a restart needs the user anyway).
1. A dirty working tree: see Resuming in SKILL.md, before any switch. A merge in progress on the batch branch: `git merge --abort`.
2. A feature with `stage: done` that is not on the batch branch: `batch.ps1 merge <feature>` (its checks are the same as in the run).
3. Finish, then let the user decide about accepting the run.
4. The user continues the interrupted feature with `/architect <id>` (below). The next `/architect queue` takes the rest.

## Moving a feature to main
A parked or interrupted feature has `from: batch/<...>`: its branch contains the features finished before it, whether the user accepts them or not. Before any other work on it, with a clean working tree:
1. The user has decided about the run (Accepting a run). A dependency of the feature that is not `done` on `main`: stop, the feature cannot continue without it.
2. Keep the old state: `git branch old/<feature> feature/<feature>`.
3. Put only the commits of this feature on top of `main`: `git rebase --onto main <base commit> feature/<feature>`. Solve conflicts together with the user. An empty `base commit` (setup not finished): use `git merge-base feature/<feature> batch/<...>`.
4. In `state.md`: `from: main`, `base commit` the commit of `main`, `baseline` from preflight on `main` before the rebase, `reviewed commit` empty; note the move and the old base commit in the `Log`. This is the one exception to keeping these values (Resuming in SKILL.md). The reviewer's diff then shows only this feature.
5. Test and review results from before the move do not count any more: a feature that was at `review` or `done` continues at `test`. The round counters and finding ids stay.

## Run summary
Write `specs/runs/<yyyy-MM-dd-HHmm>.md` from `templates/run-summary.md`, with the date of the batch branch: per named feature done, parked, blocked or not started and why, branch, rounds used, minor findings left, criteria needing manual check, external reviews about defects, denied actions, the result of Finish. It is committed on the batch branch, which stays checked out, so that the user can look at the result. End the run by pointing the user to the file.

## Permissions
The list is `templates/batch-permissions.json`. Only the user installs or changes the active settings: they copy it to `.claude/settings.local.json` (git-ignored, so it applies on every branch and does not make the tree dirty). If that file already has other entries, they add the rules by hand instead of overwriting it. Never change permission settings yourself.

How it works in auto mode ([permission modes](https://code.claude.com/docs/en/permission-modes)):
- commands in `allow` run at once, `ask` always asks the user, `deny` always blocks, everything else is decided by the auto mode classifier;
- `git push` is in `ask` (user decision, 2026-12-21): the user approves every push in the prompt; a force push stays denied. The prompt has no time limit and would stop an unattended run, so never push during a run;
- writes to `.claude/` always go to the classifier; an allow rule does not cover them;
- `Agent` allow rules are ignored in auto mode, so they are not in the list;
- after 3 classifier blocks in a row or 20 in total Claude Code asks the user again. The run then usually waits; some prompts end after two minutes with the action blocked.

A denied action: do not look for a way around it. If the feature can be finished without it, go on; otherwise park the feature. In both cases write the command, why it was needed and the effect into the `Log` of the feature's `state.md` at once, and later into the run summary. Replace passwords, connection strings and tokens with `<secret>`: both files are committed.

**The list grows from experience** (user decision, 2026-12-21). After a run, go through the denied actions with the user, one at a time: what the command does, what it could harm on the computer, the narrowest rule that covers it. What the user accepts is added to the template, and the user installs it again. Only what cannot harm the user's computer is proposed.
Never proposed for `allow`: push, merge into `main`, `git reset --hard`, deletes outside the repository, installing programs.
