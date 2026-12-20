# Stage: plan

Goal: what to implement, test and review, so subagents do not guess.

1. Create the feature branch `feature/<id>` from `main`, or from `feature/<dependency>` if the spec `depends on` one.
2. Write `specs/<id>/plan.md` from `templates/plan.md`:
   - implementation tasks by layer (`T-1`...): files/areas, acceptance criteria served, dependencies;
   - test tasks mapped to acceptance criteria;
   - review focus: risky areas, ADRs that apply;
   - every new package, project reference or migration, named explicitly.
3. Interactive mode: review the plan with the user. Batch mode: no approval, but nothing outside the spec.
4. Commit, set `state.md` to `implement`.
