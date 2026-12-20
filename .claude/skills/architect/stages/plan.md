# Stage: plan

Goal: an ordered task list the implementer and tester can follow without guessing.

1. Write `specs/<id>/plan.md` from `templates/plan.md`.
2. Split work by layer (Domain, Application, Infrastructure, Integrations, Web, ML). Each task: id `T-1`..., layer, files/areas, acceptance criteria it serves, dependencies.
3. List test tasks separately (owner: tester), each mapped to acceptance criteria.
4. Name any new package or migration explicitly; the implementer may not add unlisted ones.
5. Review the plan with the user; propose an ADR for decisions with long-term impact.
6. Update `state.md` and move to stage `implement`.
