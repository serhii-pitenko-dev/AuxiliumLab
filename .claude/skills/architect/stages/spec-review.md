# Stage: spec-review

Goal: an independent review of the spec by ChatGPT, done manually by the user.

1. Tell the user: take `specs/<id>/spec.md` and the prompt in `templates/spec-review-prompt.md` to ChatGPT, then paste the answer back here.
2. Set `state.md` to `stage: spec-review, status: waiting for external review`. The user may resume later with `/architect <id>`.
3. When the answer arrives, save it to `specs/<id>/reports/spec-review.md`: one section per finding, verbatim, numbered `R-1`, `R-2`...
4. For each finding add your assessment: `Decision: accepted | rejected | needs user` and a one-line reason. Verify claims; do not accept by default.
5. Discuss `needs user` items with the user, then apply accepted changes to `spec.md`.
6. Ask the user to approve. On approval set `status: approved` and `approved: <date>` in the spec front matter.
7. Update `state.md` and move to stage `plan`.
