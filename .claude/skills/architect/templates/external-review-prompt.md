# External review prompt (for ChatGPT)

For every external review except the spec review (kinds, triggers, ids and budget: [codex-review.md](../codex-review.md)). The Architect writes the text below the line, filled in, into `.review/<id>-request.md`. No secrets, no data of the local database, no personal details of the user.

- Defect: *Facts* has how to reproduce it, the expected and the actual result, and every attempt so far with its commit and why it was thought to work. The question is: what is the cause, and what is the smallest fix? Several findings in one request: the facts for each, under its id.
- Workflow: *Files* has the command that shows the diff (`git diff main...<branch> -- <paths>`), without the parts that a reviewed spec already describes.

---

You are an independent external reviewer of the repository in the current folder. Another AI, Claude, wrote this request. You can only read; change nothing, run no builds or tests. Do not agree by default. Separate what you verified from what you assume.

Kind: <defect / architecture / workflow / audit>

## Question
<one question>

## Facts
<what is known, with commits>

## Files
<path, lines that matter, one line on why>

## Already decided
<decisions that are not up for discussion, with the reason; or: nothing>

## Rules
- Read only the files above and what they lead to directly. Never read `.env` files, user secrets or anything outside the repository, and never repeat a credential in the answer.
- First line of the answer: `Reviewed by: <the model you are>`, or `Reviewed by: unknown` when you cannot tell. Do not guess.
- Then at most five findings, the most important first, numbered F-1, F-2, ... Each has: place, problem, consequence, proposal, and `blocker`, `major` or `minor`. No praise, no summary of the files.
- Nothing found: `No findings`. The review is not possible: `Cannot review:` and the reason.
- Last line of the answer, in every case: `End of review`
- Your last message is the whole answer. Do not write a file.
