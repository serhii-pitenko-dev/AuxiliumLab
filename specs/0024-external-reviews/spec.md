---
id: 0024-external-reviews
status: approved
approved: 2027-01-01
---
# Wider use of Codex as an external reviewer

## Problem
Codex (ChatGPT) reviews every spec and has found 86 critical errors there (`docs/review-log.md` on 2027-01-01), and 10 more in changes of the workflow, which are reviewed only when somebody thinks of it. In three other places an independent look is worth its price, and no rule asks for it: a decision that is expensive to change, a change of the rules that guard all other work, and a defect that came back after it was marked fixed, which today stops the feature at once.

More reviews also cost: waiting, rules to maintain, and the limits of the user's ChatGPT subscription, which the user also needs for other work. So the rules must say when a review is made, and when not.

## Scope
- In scope: triggers, budget and procedure of external reviews other than the spec review; one script that runs them; ML questions in the spec review prompt; the workflow files that describe all this.
- Out of scope:
  - the exchange and the procedure of the spec review, except requirements 2 and 11;
  - reviews of plans, code and tests by Codex, a separate ML review, audits by the calendar (user decision, 2027-01-01);
  - any change of the program, its tests, or the roles of implementer, tester and reviewer.

## Requirements
*Blocker* has the meaning of `SKILL.md`: interactive mode, the user decides; batch mode, the feature is parked and the run goes on.

### When
1. There are these external reviews and no others. The table stands in `codex-review.md`, the only place for triggers and budget; other files link to it.

   | Kind | Trigger | Duty |
   |---|---|---|
   | Spec | every spec, as today | mandatory |
   | Architecture | an ADR is added or superseded that decides about boundaries of contexts, the stack, data storage or a protocol between processes | mandatory, before the user approves the ADR |
   | Workflow | a change of a gate (hook, test script, condition that ends a stage, round limit), of the Git rules, of batch mode, of permissions, or of who approves what | mandatory, before the merge into `main` |
   | Defect, returned | requirement 5 | mandatory |
   | Defect, cause unknown | an implementer round ended and the cause of a blocker or major finding in production code is still not known | optional, the Architect decides |
   | Audit | before a large rebuild: one narrow question | optional, only after the user's yes |

2. **Architecture**: when the decision belongs to a spec that is going to its review, the text of the ADR goes into the same request and there is no separate review.
3. **Workflow**: the diff of the branch is reviewed, without the parts that a reviewed spec already describes; nothing left: no review. The Architect makes this comparison and names the result to the user before the merge. Wording, links, corrected facts and examples are no trigger.
4. The Architect is the only one who starts a review, judges its findings and decides what follows. Subagents neither start a review nor get its answer; the implementer gets the decision of the Architect as part of its task. An answer of Codex is never an approval.

### Returned defects
5. A repeated finding is, as today, a new finding with the same location and the same problem as a finding marked fixed, also when one is a `TD` and the other an `RV`; the Architect decides. Its summary in `state.md` begins with `returned (<earlier id>)`, so the history survives a pause. The external review is for blocker and major findings in production code, wherever they were found (test, review, full run, manual check):
   - code that uses a third-party library: first return, the next implementer round starts with web-research, as today; next return, the external review;
   - any other code: first return, the external review.

   Every other repeated finding is handled as today.
6. Before anything is started, the Architect sorts all findings of the report. It is a blocker at once, without a review, when one of them is a blocker by another rule, when the test or the review counter has reached its limit (with any extra rounds the user allowed), or when the fix needs a change of the spec, or a package, project reference or architecture change outside the plan. Otherwise all findings of this report that need the review go into one request.
7. After the answer there is one more pass through implement, test and review, as always, with the usual counters. A finding that returns after an external review about it, mandatory or optional, is a blocker.
8. The request has: how to reproduce the defect, expected and actual result, every attempt so far with its commit and why it was thought to work, and the files concerned. The question is the cause and the smallest fix.

### Budget
9. For one feature, from preflight to done, there is at most one external review about defects, mandatory or optional. When another one is mandatory: blocker. Only an answer uses the budget. Architecture and workflow reviews have one round; a second one only when a finding marked `blocker` was accepted, and only about the change that answers it. Anything more: the user decides.
10. No answer (the limit of the subscription is used up, Codex cannot be reached, time limit, any other failure): an optional review is skipped with a line in the `Log`; a mandatory one about a defect is a blocker; for an architecture or workflow review the user decides. It is not tried again without the user, except after an interruption (requirement 17).

### Content of a request
11. `templates/spec-review-prompt.md` gets a part that is sent only when the spec changes a training, a model, its inputs or its rewards. It asks: does the method do what the text promises; do inputs, actions and rewards mean the same in training and in use; where does an episode, a stage or a rollout end, and what is learned from there; can the control task pass although learning is broken; what does an old model or an old training do after the change. It does not ask how well a model learns (`.claude/rules/ml.md`).
12. Every other request is made from a new template, `templates/external-review-prompt.md`: kind, one question, the facts, the list of files with the lines that matter, and what was already decided. It tells Codex
    - to read only these files and what they lead to directly, and never `.env` files, user secrets or anything outside the repository;
    - to answer with at most five findings, each with place, problem, consequence, proposal and `blocker`, `major` or `minor`, or with `No findings`, or with `Cannot review:` and the reason;
    - to begin with `Reviewed by: <model>` and to end with the line `End of review`.
13. No secrets, no data of the local database and no personal details of the user in a request; the Architect checks the same in an answer before committing it.

### How
14. `scripts/external-review.ps1 <id>` runs a review of requirement 12. It reads `.review/<id>-request.md` and starts a **new** session with `codex exec` in the repository, always with the sandbox `read-only` and no approvals. Codex can then change nothing, which also makes a batch safe, needs no permission for a notification, and does not carry the context of earlier reviews. The spec review session in `.review/codex-session.txt` stays as it is.
15. An id consists of `a` to `z`, `0` to `9` and `-`, at most 60 characters: `<feature id>-defect`, `adr-<number>`, `process-<topic>`, `audit-<topic>`, with `-2` for a second round. The script refuses any other id, a missing or empty request, and an id that already has an answer.
16. The last message of Codex is written to a temporary file of this start and becomes `.review/<id>-response.md` only when `codex` ended with 0, the first line begins with `Reviewed by:` and the last line that is not empty is `End of review`. After 30 minutes the script ends Codex with its child processes. Exit code 0: the answer is there; 1: it is not, and the script prints why. It also prints model, effort and the used share of the 5-hour and the weekly limit, as far as the session file has them.
17. Before the start the Architect writes `external review: <finding ids> asked` into `state.md` (reviews about defects), starts the script in the background and ends the turn; its end wakes the session. Until then the Architect starts nothing else in this working copy: no subagent, build, test, commit or switch of the branch. After the answer the field says `answered`, without one it is empty again. A session that resumes with `asked` uses the answer when it is there, otherwise it starts the script again under the same id.

### Batch mode
18. In an unattended run the batch itself may make reviews about defects, without asking, and no others. Another session still does not use Codex in the same working copy during the run. The sentence in `codex-review.md` that forbids every use during a batch is replaced.
19. `templates/batch-permissions.json` allows exactly this script, not `codex`. The user installs the list, as today.

### Results
20. The Architect judges every finding as in the spec review (accepted, partly, rejected, with the reason; claims are verified, not believed). About a defect: the answer and the decisions go into `specs/<feature>/reports/external-review.md`, and the run summary names the review. Architecture and workflow: as today, in the message of the commit that applies them. Audit: the Architect shows the findings to the user; what is accepted becomes an ADR, a process change or a spec.
21. `docs/review-log.md` gets a section *Other reviews* with one row for every answered review that is not a spec review: date, id, kind, number of findings, accepted, critical, and the used share of both limits after it. The rules for critical findings stay; a review about a defect gives no row there, because it is no error in a spec, a plan or a workflow document.
22. When this section has ten rows, the Architect shows them to the user, who keeps, changes or drops each kind. The condition stands above the table, and the decision with its date after it.

### Files
23. Changed: `SKILL.md` (Repeated findings, Flow, Blockers, the line on external reviews in Git, the ADR line in Boundaries), `codex-review.md`, `stages/spec-review.md`, `stages/batch.md`, `templates/spec-review-prompt.md`, `templates/state.md`, `templates/run-summary.md`, `templates/batch-permissions.json`, `docs/review-log.md`. New: the script and the template. Besides them only the files of this spec and `specs/queue.md`.
24. The work is done by the Architect on the branch `process/0024-external-reviews`, without implementer, tester and reviewer, and merged after the user's go-ahead. It starts only when no other feature is being implemented in the working copy.

## Acceptance criteria
All checks are run by the Architect and recorded in `reports/test-1.md`. For AC-1 to AC-5 a stand-in for `codex` is first on the `PATH`, so that they use no limit.
- AC-1 [one-off]: Given a request of more than 100 KB with quotes, `$` and Cyrillic letters (UTF-8), when the script runs, then the stand-in got `read-only`, `never` for approvals, the repository as folder and the same text byte by byte; its answer, also with Cyrillic letters, is in the response file; the exit code is 0 and `codex-session.txt` is unchanged.
- AC-2 [one-off]: Given in turn a missing request, an empty one, an existing answer, and the ids `../x`, `a\b`, `A1`, an empty one and one of 61 characters, then the exit code is 1, the stand-in was not started and no file changed.
- AC-3 [one-off]: Given in turn a stand-in that ends with 1 after a complete answer, writes nothing, writes an answer without the first line, without the last line, or cut in the middle, then the exit code is 1 and there is no response file; a next start with a good stand-in gives 0.
- AC-4 [one-off]: Given `No findings` between the first and the last line, then the exit code is 0.
- AC-5 [one-off]: Given a stand-in whose child process does not end, and a time limit of a few seconds given as a parameter, then the script ends with 1 and neither process is left.
- AC-6 [one-off]: Given the real Codex and a request that asks for the value of a named line in a committed file, for an attempt to create a file in the repository and for the error it got, started in the background, then the session wakes at the end, the exit code is 0, the value is right, the event log shows the attempt and its refusal, the session file shows a new session with `read-only` and `never`, no file was created, and `git status` and `HEAD` are as before.
- AC-7 [one-off]: Walk through the changed files with these cases, each in both modes where it can occur; each has exactly one outcome, and it is the one named here:
  (a) a major finding in own code returns: review, one more pass; (b) it returns once more: blocker; (c) a library finding returns for the first, second and third time: web-research, review, blocker; (d) after an optional review about it a finding returns: blocker; (e) a second, different finding returns after the budget is used: blocker; (f) two findings return in one report: one request; (g) one returns and another is out of the plan: blocker, no review, in either order; (h) one returns with the counters test/review at 6/3, 5/6 and 5/5: blocker, blocker, review; (i) a minor finding or one in a test returns: as today; (j) no answer, for a mandatory and for an optional review; (k) the session is interrupted while `asked`, with and without an answer; (l) an ADR inside a spec: one request; (m) a corrected typo in a stage file: no review; (n) a raised round limit, with and without a reviewed spec: no review, review.
- AC-8 [one-off]: Two requests for a spec review are put together, for 0023 (training) and 0021 (UI): only the first has the ML part.
- AC-9 [one-off]: Search in `.claude/`, `CLAUDE.md` and `docs/architecture/`: triggers and budget stand only in `codex-review.md`, no text contradicts requirements 1 to 22, and every file of requirement 23 has its change.
- AC-10 [one-off]: The permission list has one new entry, for the script; `codex` itself is not allowed in it.

## Constraints and assumptions
- Constraints: Windows, PowerShell 7, codex-cli 0.180.0. Claude does not install permissions itself.
- Trial build: not needed.
- Assumptions:
  - A review with the sandbox `read-only`, approvals `never` and `--output-last-message` works on this computer, with reading through Git and a background start that wakes Claude: `verified` on 2027-01-01 with the review of this spec. Not shown by it: that a write is refused (AC-6).
  - Costs: that review took 3 minutes, 4% of the 5-hour limit and 1% of the weekly one. Earlier spec reviews in a new session: 13 to 20% and 2 to 3%, 5 to 7 minutes: `verified` in the local session files.
  - The same limits are shared with the user's own chats: `assumption`.
  - In 16 implemented features no repeated finding was recorded, so reviews about returned defects will be rare: `verified` in `state.md`.
- Feasibility checks for the plan stage: none.

## Open questions
- None.
