# Stage: spec

Goal: a spec the user agrees with, ready for external review. Several features may be specced in one session.

1. Read `docs/architecture/overview.md`, `docs/architecture/glossary.md` and relevant ADRs.
2. Per feature: pick the next free id `NNNN-short-name` (4 digits, kebab-case, after the highest in `specs/`),
   create `specs/<id>/reports/`, copy `templates/state.md` to `specs/<id>/state.md`.
3. Discuss with the user: problem, scope, out of scope, constraints, dependencies on other features. Ask, do not guess.
4. Write `specs/<id>/spec.md` from `templates/spec.md`, `status: draft`. Fill `depends_on` with feature ids this one needs.
5. Acceptance criteria must be testable: given / when / then, one behavior each, `AC-1`, `AC-2`...
6. Iterate until the user agrees. Add the feature to the queue in `specs/README.md`, set `state.md` to `spec-review`.
