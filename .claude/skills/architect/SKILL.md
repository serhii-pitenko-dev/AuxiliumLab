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
```mermaid
flowchart TD
    S["1. spec<br/>Architect + user"] --> SR["2. spec-review<br/>user via ChatGPT + Architect"]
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
    RV -- "approve" --> DN(["8. done<br/>Architect"])
    PF -. "FAIL" .-> BL["blocked: ask user (interactive)<br/>parked: next feature (batch)"]
    IM -. "spec conflict / out of plan" .-> BL
    TS -. "round limit / repeated finding" .-> BL
    RV -. "round limit / repeated finding" .-> BL
```

### Stages
| Stage | Owner | Done when | On fail → | Details |
|---|---|---|---|---|
| spec | Architect + user | user agrees with the draft | keep discussing | [stages/spec.md](stages/spec.md) |
| spec-review | user (ChatGPT) + Architect | every finding decided, user sets approved | back to spec | [stages/spec-review.md](stages/spec-review.md) |
| preflight | Architect + script | no FAIL | blocker | [stages/preflight.md](stages/preflight.md) |
| plan | Architect (+ user in interactive mode) | tasks, tests and review focus written; branch created | blocker if the spec cannot be planned | [stages/plan.md](stages/plan.md) |
| implement | implementer + hook | assigned tasks/findings done, build and tests green | hook returns errors; spec conflict or out-of-plan change → blocker | [stages/implement.md](stages/implement.md) |
| test | tester | no blocker/major defects (minor go to the final report only) | back to implement; round 7 → blocker; repeated finding → see Repeated findings | [stages/test.md](stages/test.md) |
| review | reviewer | no blocker/major findings (minor go to the final report only) | back to implement, then test again; round 7 → blocker; repeated finding → see Repeated findings | [stages/review.md](stages/review.md) |
| done | Architect | state done, committed on the feature branch | - | [stages/review.md](stages/review.md#done) |

- Test and review loops are counted separately, max **6 rounds each**; counters in `state.md`.
- Findings get stable ids (`TD-<n>` tester, `RV-<n>` reviewer) in `state.md`. Tester and reviewer check against spec and plan only.
- **Repeated findings** (a finding marked fixed comes back):
  - code that uses a third-party library: the next implementer round starts with web-research (say so in the delegation prompt); if it comes back again, blocker;
  - any other code: blocker.
- Spec and spec-review always need the user. Preflight to done run without the user in batch mode.
- Read a stage file right before running that stage, not earlier.

**Decision: implement -> test -> review.** Tests first prove the spec is met; review then looks at a working, tested change, so review rounds are not spent on code that will change for failing tests.

## Blockers
A blocker stops work on the feature:
- spec/code conflict (requirement wrong, ambiguous or impossible);
- a package, project reference or architecture change outside the plan;
- preflight FAIL;
- a test or review loop needs a 7th round;
- a repeated finding (see Repeated findings).

Interactive mode: stop and ask the user. Batch mode: park the feature (see `stages/batch.md`).

## Git
- One branch per feature: `feature/<id>`, from `main`, or from the branch of the feature it `depends on`.
- Commit on the feature branch at the end of plan, implement, each loop round and done. Never push, merge or open a PR without the user's go-ahead.

## Always
- Update `specs/<id>/state.md` at the end of every stage and before any pause.
- Only the user approves a spec. An approved `spec.md` is read-only (hook `guard-specs`).
- Read `docs/architecture/` and relevant `docs/adr/` before spec and plan. Propose an ADR for decisions with long-term impact.
- Interactive mode: advance to the next stage only after the user confirms the current one.
