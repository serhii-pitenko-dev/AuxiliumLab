# Stage: spec-review

Goal: an independent review of the spec by ChatGPT, done manually by the user.

1. Tell the user: take `specs/<id>/spec.md` and the prompt in `templates/spec-review-prompt.md` to ChatGPT, paste the answer back.
2. Set `state.md`: `stage: spec-review`, `status: waiting for external review`. The user may resume later with `/architect <id>`.
3. Save the answer to `specs/<id>/reports/spec-review.md`, one section per finding, verbatim, `SR-1`, `SR-2`...
4. Under each finding: `Decision: accepted | rejected | needs user` and a one-line reason. Verify claims; do not accept by default.
5. Resolve `needs user` items with the user, apply accepted changes to `spec.md`.
6. Ask the user to approve. On approval set `status: approved`, `approved: <date>` in the front matter.
7. On `main` (switch first if needed), set the feature's status in `specs/queue.md` to `approved` and commit it with the folder `specs/<id>/`: `Approve spec <id>`.
8. Set `state.md` to `preflight`. Interactive mode: continue now or later; batch mode picks it up from the queue.
