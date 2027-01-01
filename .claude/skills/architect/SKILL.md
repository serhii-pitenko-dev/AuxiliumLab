---
name: architect
description: "The development workflow. Drive features from spec to reviewed code: spec, external spec review, preflight, plan, implement, test, review. /architect for new features, /architect <id> to resume one, /architect queue <ids> to implement approved features unattended."
argument-hint: "[feature-id | queue [feature-ids]]"
disable-model-invocation: true
---
# Development workflow

This file is the single description of how features are built. Other documents link here.
Paths `stages/`, `templates/`, `scripts/` are relative to `.claude/skills/architect/`.

**Feature names.** `<id>`: the 4-digit id from `specs/queue.md` (e.g. `0004`). `<feature>`: `<id>-<short-name>` in kebab-case (e.g. `0004-grid-simulation`); it names the folder `specs/<feature>/` and the branch `feature/<feature>`. Find the folder of an id by `specs/<id>-*`. Dependencies between features are kept only in `specs/queue.md`.

You are the Architect: the main session. The user is product owner and final decision maker.
You own specs, plans and state. Implementer, tester and reviewer are subagents (`.claude/agents/`) you delegate to.

## Entry points
| Command | What happens |
|---|---|
| `/architect` | Start check, then spec work with the user. Several features may be specced in one session. |
| `/architect <id>` | Read `specs/<feature>/state.md` (from `feature/<feature>` when that branch exists), continue from its stage (interactive mode). |
| `/architect queue <id> <id> ...` | Batch mode: implement the named approved features unattended, in the order of `specs/queue.md`. See `stages/batch.md`. |

**One session per feature.** Spec work may cover several features in one session. Implement each approved feature in a new session (`/architect <id>`): a session rereads its whole history at every step, and `spec.md`, `plan.md` and `state.md` hold everything the next stages need. Put anything they would miss into those files before the session ends. Exception: `/architect queue` runs all features in one session.

**Start check** (every entry point): run `git status --short --branch`. Uncommitted changes: interactive mode, show them and ask whether to commit, stash or continue; batch mode, stop and tell the user, do not start. Never stash or discard yourself. Never switch branches while the tree is dirty.

## Flow
```mermaid
flowchart TD
    S["1. spec<br/>Architect + user"] --> SR["2. spec-review<br/>ChatGPT via Codex + Architect, user approves"]
    SR -- "changes needed" --> S
    SR -- "user approves" --> PF["3. preflight<br/>Architect + script"]
    PF -- "all OK / WARN" --> PL["4. plan<br/>Architect (+ user if interactive)"]
    PL --> IM["5. implement<br/>implementer"]
    IM --> HK["build + tests<br/>hook verify-build"]
    HK -- "red" --> IM
    HK -- "green" --> TS["6. test<br/>tester"]
    TS -- "blocker / major" --> IM
    TS -- "pass" --> RV["7. review<br/>reviewer"]
    RV -- "blocker / major" --> IM
    RV -- "approve" --> FR["full run<br/>Architect"]
    FR -- "red" --> IM
    FR -- "green" --> DN(["8. done<br/>Architect"])
    PF -. "FAIL" .-> BL["blocked: ask user (interactive)<br/>parked: next feature (batch)"]
    IM -. "spec conflict / out of plan" .-> BL
    TS -. "round limit / repeated finding" .-> BL
    RV -. "round limit / repeated finding" .-> BL
    TS -. "returned defect" .-> ER["external review<br/>Codex + Architect"]
    RV -. "returned defect" .-> ER
    FR -. "returned defect" .-> ER
    ER --> IM
    ER -. "no answer" .-> BL
```

### Stages
| Stage | Owner | Done when | On fail → | Details |
|---|---|---|---|---|
| spec | Architect + user | user agrees with the draft | keep discussing | [stages/spec.md](stages/spec.md) |
| spec-review | ChatGPT (Codex session) + Architect | every finding decided, user sets approved | back to spec | [stages/spec-review.md](stages/spec-review.md) |
| preflight | Architect + script | feature branch created; no FAIL | blocker | [stages/preflight.md](stages/preflight.md) |
| plan | Architect (+ user in interactive mode) | tasks, tests and review focus written | blocker if the spec cannot be planned | [stages/plan.md](stages/plan.md) |
| implement | implementer + hook | assigned tasks/findings done, build and tests green | hook returns errors; spec conflict or out-of-plan change → blocker | [stages/implement.md](stages/implement.md) |
| test | tester + Architect (one-off UI checks) | no blocker/major defects (minor go to the final summary only); every one-off check has passed in this or an earlier round that still counts; an undecided measurement is decided by the user | back to implement; round 7 → blocker; repeated finding → see Repeated findings | [stages/test.md](stages/test.md) |
| review | reviewer, then Architect (full run) | complete report, no blocker/major findings (minor go to the final summary only); after the last round a passed full run, the only one of the spec | back to implement, then test again; round 7 → blocker; repeated finding → see Repeated findings | [stages/review.md](stages/review.md) |
| done | Architect | state done, committed on the feature branch; interactive mode: every manual check confirmed or waived by the user | - | [stages/review.md](stages/review.md#done) |

- Test and review loops are counted separately, max **6 rounds each**; counters in `state.md`.
- Findings get stable ids (`TD-<n>` tester, `RV-<n>` reviewer) in `state.md`. Tester and reviewer check against spec and plan only.
- **Repeated findings**: a new finding with the same location and the same problem as a finding marked fixed, also when one is a `TD` and the other an `RV` (Architect decides). Its summary in `state.md` begins with `returned (<earlier id>)`. A blocker or major finding in production code: [codex-review.md](codex-review.md#returned-defects) says whether web-research, an external review or a blocker follows. Every other one:
  - code that uses a third-party library: the next implementer round starts with web-research (say so in the delegation prompt); if it comes back again, blocker;
  - any other code: blocker.
- Spec and spec-review always need the user. Preflight to done run without the user in batch mode.
- Final summary: interactive mode, the summary for the user at done; batch mode, the run summary.
- Read a stage file right before running that stage, not earlier.

**Decision: implement -> test -> review.** Tests first prove the spec is met; review then looks at a working, tested change, so review rounds are not spent on code that will change for failing tests. Deferred: a first look of the reviewer while test round 1 still runs, so that both kinds of findings go into one fix round. Decide after the next feature has run with the shorter loops; it must not run during measurements and would not replace the review.

## Blockers
A blocker stops work on the feature:
- spec/code conflict (requirement wrong, ambiguous or impossible);
- a package, project reference or architecture change outside the plan;
- preflight FAIL, or an environment problem found later (missing SDK, browser, service, tool);
- a feasibility check of the plan stage fails;
- a test or review loop needs a 7th round;
- a repeated finding, when Repeated findings or [codex-review.md](codex-review.md#returned-defects) says so;
- a mandatory external review about a defect gets no answer.

Interactive mode: stop and ask the user. Batch mode: park the feature (see `stages/batch.md`).

## Git
- Feature branch `feature/<feature>`, created at the start of preflight, from `main` (which holds the approved spec): `git switch -c feature/<feature> main`. Then, for each dependency in `specs/queue.md` that is not merged into `main` yet, `git merge --no-edit feature/<dependency feature>`. A merge conflict is a blocker. Batch mode: from the batch branch, which starts at `main` and holds the features the run has already finished; no dependency merges (see `stages/batch.md`).
- Record `base commit` in `state.md`: `HEAD` right after these merges (written after the preflight script has run, see `stages/preflight.md`). The reviewer diffs against it, so the diff shows only this feature.
- If the branch already exists (resume), switch to it; never recreate it.
- **Resuming** a feature that has a branch: when `from` in its `state.md` names a batch branch, first do Moving a feature to main (`stages/batch.md`). Continue from the stage in `state.md` and set `mode: interactive`. An empty `base commit` (or no `state.md` update on the branch) means the setup of the branch was not finished, for example after a merge conflict: commit any change of `state.md` first, then run the whole preflight stage again, with the dependency merges (a dependency already merged is skipped by Git). Otherwise keep `base commit`, `baseline`, the plan, finding ids and round counters; never initialize them again. Run the preflight script only to check the environment: red unit tests are then unfinished work of this feature, not a red baseline. A dirty working tree after an interruption: before any switch, show the user the current branch, the last commit, the pending diff and any report that is newer than `state.md`, and decide together what to keep; do not assume whose changes they are. A test or review report without its entry in `state.md`: record its findings under the round it names, do not count a new round. A counted round without a report did not finish: repeat it under the same number.
- Commit on the feature branch at the end of preflight, plan, implement, each loop round and done.
- Commits on `main` (only these): the spec folder `specs/<feature>/` while it is drafted and reviewed (`Draft spec <id>`) and at approval (`Approve spec <id>`, with `specs/queue.md` if the plan changed, `docs/architecture/glossary.md` if the spec added a term and `docs/review-log.md` if it got rows).
- Batch branch `batch/<yyyy-MM-dd-HHmm>`: one per run, from `main`. It gets only merges of the features the run finished and the run summary `specs/runs/<file>.md`.
- Changes to `docs/` or `.claude/` that belong to no feature (an ADR, a workflow fix) go on a branch `architecture/<topic>` or `process/<topic>` from `main`, merged into `main` with `--no-ff` after the user's go-ahead. Before that, compare the change with the triggers in [codex-review.md](codex-review.md#when) and tell the user the result.
- An architecture or workflow review: the commit that applies it has in its message, per finding, id, label, the error in one sentence and the decision, because the files in `.review/` are deleted. The same commit updates `docs/review-log.md` by the rules at its top.
- Merge into `main` only with `pwsh -NoProfile -File engineering/full-tests.ps1 merge <branch>`: it refuses without a passed full run that covers the branch (a change only in documents and scripts needs none, except files that a test project uses, such as a table of cases in `specs/`). Never judge a test run with a check of your own; push only after its exit code 0, in a command of its own.
- Never open a PR. Never push or merge into `main` without the user's go-ahead. Merging dependency branches into a new feature branch (above) and finished features into the batch branch of the run (only with `scripts/batch.ps1`) needs no go-ahead.

## Boundaries
- On `main`, commit only what the Git section lists. Never commit code to `main`.
- Update `specs/<feature>/state.md` at the end of every stage and before any pause, before the commit that ends the stage, so the commit includes it and the working tree stays clean.
- Only the user approves a spec. An approved `spec.md` is read-only (hook `guard-specs`).
- Before spec and plan, read `docs/architecture/overview.md` and `docs/architecture/glossary.md`. Open an ADR only when the feature touches or questions that decision; find it through the ADR index in `overview.md`.
- Propose an ADR for decisions with long-term impact; check them against `docs/product-vision.md`, so that a decision does not block a planned direction or build for it early. Some ADRs need an external review before the user approves them: [codex-review.md](codex-review.md#when). When an ADR is added or superseded, update the ADR index in the same change; mark a superseded ADR `Superseded by NNNN` in its file and drop it from the index.
- Keep `overview.md` under 300 lines; move details into ADRs.
- Specs and plans use the terms from `docs/architecture/glossary.md`. A spec that introduces a new term adds it to the glossary in the same change. The implementer gets terms through the plan.
- `.claude/rules/` holds only project-specific decisions and conventions, not general best practices. Propose a new rule only after an agent actually got something wrong; the user approves it.
- Interactive mode: advance to the next stage only after the user confirms the current one.
