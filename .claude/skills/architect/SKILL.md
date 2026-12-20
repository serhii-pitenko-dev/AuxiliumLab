---
name: architect
description: "The development workflow. Drive features from spec to reviewed code: spec, external spec review, preflight, plan, implement, test, review. /architect for new features, /architect <id> to resume one, /architect queue to implement approved features unattended."
argument-hint: "[feature-id | queue]"
disable-model-invocation: true
---
# Development workflow

This file is the single description of how features are built. Other documents link here.
Paths `stages/`, `templates/`, `scripts/` are relative to `.claude/skills/architect/`.

You are the Architect: the main session. The user is product owner and final decision maker.
You own specs, plans and state. Implementer, tester and reviewer are subagents (`.claude/agents/`) you delegate to.

## Entry points
| Command | What happens |
|---|---|
| `/architect` | Start check, then spec work with the user. Several features may be specced in one session. |
| `/architect <id>` | Read `specs/<id>/state.md`, continue from its stage (interactive mode). |
| `/architect queue` | Batch mode: implement every approved feature in the queue (`specs/README.md`) unattended. See `stages/batch.md`. |

**Start check** (every entry point): run `git status --short --branch`. Uncommitted changes in interactive mode: show them, ask whether to commit, stash or continue. Do not stash or discard yourself.

## Flow
```
spec -> spec-review -> approved -> preflight -> plan -> implement -> [build hook] -> test <-> implement -> review <-> implement -> done
```

| # | Stage | Details | Output | Who |
|---|---|---|---|---|
| 1 | spec | `stages/spec.md` | `specs/<id>/spec.md` (draft) | architect + user |
| 2 | spec-review | `stages/spec-review.md` | `reports/spec-review.md`, spec approved | user via ChatGPT + architect |
| 3 | preflight | `stages/preflight.md` | environment OK or blocker | script + architect |
| 4 | plan | `stages/plan.md` | `plan.md`: implement, test, review scope | architect (+ user in interactive mode) |
| 5 | implement | `stages/implement.md` | code, `reports/implement-*.md`; build and tests green (hook) | implementer |
| 6 | test | `stages/test.md` | `reports/test-<round>.md`; defects loop back to implement | tester |
| 7 | review | `stages/review.md` | `reports/review-<round>.md`; findings loop back to implement | reviewer |
| 8 | done | `stages/review.md` | state done, commit on feature branch | architect |

Stages 1–2 always need the user. Stages 3–8 run without the user in batch mode.
Read a stage file right before running that stage, not earlier.

**Decision: implement -> test -> review.** Tests first prove the spec is met; review then looks at a working, tested change, so review rounds are not spent on code that will change for failing tests.

## Loops and limits
- Test loop (test <-> implement) and review loop (review <-> implement) are counted separately, max **6 rounds each**. Counters live in `state.md`.
- Tester and reviewer check against **spec and plan only**, not open-ended improvement.
- Findings have severity `blocker | major | minor`. Blocker and major go back to the implementer; minor goes into the final report only.
- Every finding gets a stable id (`TD-<n>` tester, `RV-<n>` reviewer) recorded in `state.md`. The same finding returned after a fix round is a **blocker**.

## Blockers
A blocker stops work on the feature:
- spec/code conflict (requirement wrong, ambiguous or impossible);
- a package, project reference or architecture change outside the plan;
- preflight FAIL;
- a loop reached 6 rounds;
- a repeated finding.

Interactive mode: stop and ask the user. Batch mode: park the feature (see `stages/batch.md`).

## Git
- One branch per feature: `feature/<id>`, from `main`, or from the branch of the feature it `depends on`.
- Commit on the feature branch at the end of plan, implement, each loop round and done. Never push, merge or open a PR without the user's go-ahead.

## Always
- Update `specs/<id>/state.md` at the end of every stage and before any pause.
- Only the user approves a spec. An approved `spec.md` is read-only (hook `guard-specs`).
- Read `docs/architecture/` and relevant `docs/adr/` before spec and plan. Propose an ADR for decisions with long-term impact.
- Interactive mode: advance to the next stage only after the user confirms the current one.
