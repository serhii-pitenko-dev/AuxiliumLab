# Stage: spec

Goal: a spec the user agrees with, ready for external review. Several features may be specced in one session.

1. Read the architecture docs (see Boundaries in SKILL.md).
2. Per feature: take its id from `specs/queue.md` if it is `planned` there; otherwise the next free id after the highest in `specs/queue.md`. Folder `NNNN-short-name` (4 digits, kebab-case);
   create `specs/<id>/reports/`, copy `templates/state.md` to `specs/<id>/state.md`.
3. Discuss with the user: problem, scope, out of scope, constraints, dependencies on other features. Ask, do not guess.
4. Write `specs/<id>/spec.md` from `templates/spec.md`, `status: draft`. Fill `depends_on` with feature ids this one needs.
5. Acceptance criteria must be testable: given / when / then, one behavior each, `AC-1`, `AC-2`...
6. Iterate until the user agrees. In `specs/queue.md` on `main`, add the feature at its place in the order (or find it) with status `specced` and its `depends_on`; set `state.md` to `spec-review`.
