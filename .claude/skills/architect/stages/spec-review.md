# Stage: spec-review

Goal: an independent review of the spec by ChatGPT, in the Codex session that the user prepared. The exchange goes through files in `.review/` (git-ignored, temporary), sent and received as described in [codex-review.md](../codex-review.md); the outcome is recorded in `specs/<feature>/reports/spec-review.md` (committed).

1. Write `.review/<id>-request.md`: the prompt from `templates/spec-review-prompt.md` (stack line filled in), then the full current `spec.md`. Write the model and effort of this session (your system prompt names the model, the environment variable `CLAUDE_EFFORT` the effort) into the `Log` of `state.md`.
2. Set `state.md`: `stage: spec-review`, `status: waiting for external review`; commit the spec folder on `main` (`Draft spec <id>`). Then send the request to the review session ([codex-review.md](../codex-review.md)) and end the turn; the answer wakes this session. The user may resume later with `/architect <id>`.
3. Read `.review/<id>-response.md` (or the answer pasted in chat). Save it to `specs/<feature>/reports/spec-review.md`, one section per finding, verbatim, `SR-1`, `SR-2`...
4. Under each finding: `Decision: accepted | accepted (partly) | rejected | deferred | needs user` and the reason. Verify claims against the repository and primary sources; do not accept by default. For `accepted (partly)`, say which part is taken and which is not, and why. For `deferred`, say until when and where it is recorded (the "Still open" table of ADR 0003 for architecture, `stages/batch.md` for the workflow).
5. Resolve `needs user` items with the user, one question at a time; apply accepted changes to `spec.md`.
6. Optional further round, when a rejection or a large change should be checked by ChatGPT: rewrite `.review/<id>-request.md` with the decisions and reasons per finding and the updated `spec.md`, and ask ChatGPT, in the same review session, to answer only on disputed points. Record the new answers in `reports/spec-review.md` under their findings (new findings continue the numbering).
7. Ask the user to approve. In the same message name the findings that will get a row in `docs/review-log.md` and the accepted blocker and major findings that will not, with the reason. On approval:
   1. set `status: approved` and `approved: <date>` in the front matter of `spec.md`;
   2. set `state.md`: `stage: preflight`, `status: in progress`;
   3. switch to `main` if needed. Add the critical findings of all rounds to `docs/review-log.md`, by the rules at its top. *Written by*: Claude's model and effort from step 1; *Reviewed by*: ChatGPT's from the review session (see codex-review.md). None: no row;
   4. commit the folder `specs/<feature>/`, with `specs/queue.md` if it changed, `docs/architecture/glossary.md` if the spec added a term and `docs/review-log.md` if it got rows: `Approve spec <id>`. The working tree must be clean afterwards;
   5. delete `.review/<id>-*.md`.
8. Interactive mode: do not continue with preflight here. Ask the user to start a new session (a new chat thread) and type `/architect <id>` there (see One session per feature in SKILL.md); this session stays for further specs. Batch mode picks the feature up from the queue.
