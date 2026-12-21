# Batch mode (`/architect queue`)

Goal: the user specs several features, Claude implements them unattended.

## Before every run (user)
- Docker Desktop runs, the computer does not go to sleep.
- The session is in auto mode, and the permission list is installed (see Permissions).
- The workflow the run uses is merged into `main`: the batch branch starts there.
- Everything finished earlier is merged into `main` (see Run, step 4), and `main` does not change during the run. Otherwise its result can conflict with `main`.
- The user types `/architect queue` with the ids, e.g. `/architect queue 0002 0003 0004`.

## Run
1. Start check (SKILL.md). No ids given: list the approved unfinished features, ask which to run, and do not start.
2. Read `specs/queue.md` for order and dependencies. Derive each feature's status: no `specs/<feature>/` folder: planned, skip; `spec.md` not `approved`: skip; otherwise `state.md` stage, read from `feature/<feature>` when that branch exists. Take, in queue order, the named features that are approved and neither `done` nor `parked`. Never start a feature that was not named, also when it is approved and its dependencies are done. Print the list before the first change.
3. A feature to take that already has a branch was interrupted: do not start the run, tell the user to finish it with `/architect <id>` (see Interrupted run).
4. Look for finished work that `main` does not have: `git branch --no-merged main --list "feature/*" "batch/*"`. A batch branch, or a feature branch whose `state.md` says `stage: done`: do not start the run, name the branches, and ask the user to have them merged or to say that the run should leave them out. A parked feature's branch does not stop the run.
5. Create the batch branch: `git switch -c batch/<yyyy-MM-dd-HHmm> main`. Then for each feature, sequentially, one at a time:
   - preflight (creates the feature branch from the batch branch, so the baseline is checked together with the features finished before) -> plan -> implement -> test -> review -> done. Set `mode: batch` in its `state.md`;
   - after done: `git switch batch/<...>`, then `git merge --no-ff --no-edit feature/<feature>`. The batch branch has not changed since the feature started, so this cannot conflict and the result is the tree that was tested and reviewed. Check it: `git diff --exit-code feature/<feature>`. A conflict or a difference means that something else changed the batch branch: `git merge --abort` if needed, end the run;
   - before the next feature the working tree must be clean; if it is not, end the run and leave the files as they are.
6. A feature with dependencies in `specs/queue.md` starts only after they are done (branch: see Git in SKILL.md).
7. After the last feature run every test project once on the batch branch, also those outside the baseline (`dotnet test --solution AiSandBox.slnx`; it needs Docker): the tests of earlier features have to pass with the code of later ones. Red: do not repair it in the run; write the failing tests into the run summary, which then does not propose the merge.
8. Do not ask the user anything after the start. Every decision that needs the user is a blocker.

**Decision: features of a run are stacked on a batch branch** (user decision, 2026-12-21). In the first run 0002 and 0003 both started from `main`: each was green alone, together they conflicted in 8 files and had never been built or tested as one. Now every feature starts from the result of the one before. The price: a later feature contains the earlier ones, so the user accepts a run as a whole or its features up to one of them (see Merging a run), not a later one without an earlier one.

## Blocker in batch mode
- Park the feature: `state.md` `status: parked`, reason, stage, what the user must decide. Commit on the feature branch only the files that belong to the feature (check `git status` first; no scratch or diagnostic files). Do not merge it into the batch branch; the next feature starts from the batch branch without it.
- Features that depend on it, directly or transitively, are not started and their files are not changed: list them in the run summary as `blocked by <id>`. The next run derives this again from `specs/queue.md`.
- Dependency merge conflict: note the conflicting files, `git merge --abort` (the branch was just created from a clean checkout, so nothing is lost), check that the tree is clean (if not, end the run), then park the feature with these files as the reason. Leave `base commit` empty: it tells the next session that the merge is still missing (see Resuming in SKILL.md).
- One-off UI checks (`Run by` Architect) need a browser and a running Host, which an unattended run does not have yet: park a feature that needs them at the test stage. Decide this before the first UI feature runs in batch.
- Continue with the next independent feature.
- Red unit-test baseline that `main` alone already has (check with `git switch main` and preflight): end the run with the summary, the remaining features as `not started`; every branch derives from `main`. A baseline that is red only on the batch branch: also end the run; the cause is a feature of this run, name it when it is known.

## Unparking
Only the user clears a blocker, in an interactive session (`/architect <id>`):
1. Show the blocker and what the user must decide. Record the decision and its date in the `Log` of `state.md`, and set `Blocker` to none, `status: in progress`, `mode: interactive`.
2. Commit `state.md`. Continue as in Resuming in SKILL.md: from the stored stage, or from `spec` when the user reopened the spec.
   Round limit or repeated finding: the user decides to change the spec or plan, to accept the finding, or to allow a number of extra rounds. Record it in the `Log`; the counters are not reset.
3. The features it blocked become available to the next run once it is `done` and merged into `main`.

## Interrupted run
A restart, a crash or a closed session ends the run. There is no automatic continuation (user decision, 2026-12-21: a restart needs the user anyway).
- Finished features are on the batch branch and on their own branches. A finished feature that is not on the batch branch yet: merge it there first (Run, step 5).
- The user continues the interrupted feature with `/architect <id>` (see Continuing a feature of a run). The next `/architect queue` takes the rest once the batch branch and that feature are merged into `main`.
- No run summary was written: derive the results from the `state.md` files when the user asks.

## Continuing a feature of a run
A parked or interrupted feature started from the batch branch, so it contains the features finished before it. In the interactive session, before any other work on it:
1. The batch branch is not merged into `main` yet: propose to merge it first (Merging a run).
2. `main` has commits that the feature branch does not have (`git log --oneline HEAD..main`): with a clean working tree `git merge --no-edit main` on the feature branch; solve conflicts together with the user. Then set `base commit` in `state.md` to the merged commit of `main`, so that the reviewer's diff shows only this feature; set `baseline` to the unit tests of that commit; record both in the `Log`. If tests or review had already passed, run the tests again.

## Merging a run
Only after the user's go-ahead: `git switch main`, `git merge --no-ff batch/<...>`. The user wants only the first features of the run: merge the branch of the last wanted feature instead, it contains the ones before it. Run the unit tests on `main` when it had changed since the start of the run.

## Run summary
Write `specs/runs/<yyyy-MM-dd-HHmm>.md` from `templates/run-summary.md`: per named feature done, parked, blocked or not started and why, branch, rounds used, minor findings left, criteria needing manual check, denied actions, the result of the final test run. Commit only that file on the batch branch, leave this branch checked out, so that the user can look at the result, and end the run by pointing the user to the file and proposing the merge into `main`.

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
