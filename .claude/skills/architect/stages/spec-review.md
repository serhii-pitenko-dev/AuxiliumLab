# Stage: spec-review

Goal: an independent review of the spec by ChatGPT, carried by the user. The exchange goes through files in `.review/` (git-ignored, temporary); the outcome is recorded in `specs/<feature>/reports/spec-review.md` (committed).

1. Write `.review/<id>-request.md`: the prompt from `templates/spec-review-prompt.md` (stack line filled in), then the full current `spec.md`. Tell the user to give this file to ChatGPT and to put ChatGPT's whole answer into `.review/<id>-response.md`.
2. Set `state.md`: `stage: spec-review`, `status: waiting for external review`. The user may resume later with `/architect <id>`.
3. Read `.review/<id>-response.md` (or the answer pasted in chat). Save it to `specs/<feature>/reports/spec-review.md`, one section per finding, verbatim, `SR-1`, `SR-2`...
4. Under each finding: `Decision: accepted | rejected | needs user` and a one-line reason. Verify claims; do not accept by default.
5. Resolve `needs user` items with the user, one question at a time; apply accepted changes to `spec.md`.
6. Optional further round, when a rejection or a large change should be checked by ChatGPT: rewrite `.review/<id>-request.md` with the decisions and reasons per finding and the updated `spec.md`, and ask ChatGPT to answer only on disputed points. Record the new answers in `reports/spec-review.md` under their findings (new findings continue the numbering).
7. Ask the user to approve. On approval set `status: approved`, `approved: <date>` in the front matter.
8. Commit the folder `specs/<feature>/` on `main` (switch to `main` first if needed), with `specs/queue.md` if it changed: `Approve spec <id>`. Delete `.review/<id>-*.md`.
9. Set `state.md` to `preflight`. Interactive mode: continue now or later; batch mode picks it up from the queue.
