# Stage: plan

Goal: what to implement, test and review, so subagents do not guess.

1. Interactive mode: on `main`, set the feature's status in `specs/queue.md` to `in-progress` and commit it. Then create the feature branch (see Git in SKILL.md).
2. Write `specs/<id>/plan.md` from `templates/plan.md`:
   - implementation tasks by context and layer (see `docs/architecture/overview.md`) (`T-1`...): files, acceptance criteria served, dependencies;
   - test tasks mapped to acceptance criteria;
   - review focus: risky areas, ADRs that apply;
   - every new package, project reference or migration, named explicitly.
   - every integration with its protocol and contract, chosen per the integration policy ADR. A case the policy does not cover: interactive mode, ask the user; batch mode, blocker.
3. Interactive mode: review the plan with the user. Batch mode: no approval, but nothing outside the spec.
4. Commit, set `state.md` to `implement`.
