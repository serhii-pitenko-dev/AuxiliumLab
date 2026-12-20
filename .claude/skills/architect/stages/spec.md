# Stage: spec

Goal: a spec the user agrees with, ready for external review.

1. Read `docs/architecture/overview.md`, `docs/architecture/layers.md` and relevant ADRs.
2. Discuss the feature with the user: problem, users, scope, out of scope, constraints. Ask, do not guess.
3. Write `specs/<id>/spec.md` from `templates/spec.md` with `status: draft`.
4. Acceptance criteria must be testable: given / when / then, one behavior each, numbered `AC-1`, `AC-2`...
5. Walk the user through the draft; iterate until they agree.
6. Update `state.md` and move to stage `spec-review`.
