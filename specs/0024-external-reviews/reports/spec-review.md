# Spec review 0024

Reviewer: ChatGPT (Codex, `gpt-6.3-astra`, effort high), 2027-01-01, one round. Findings verbatim; requirement numbers in the findings are those of the first draft, in the decisions those of the revised spec.

Reviewed by: GPT-6

## SR-1 (blocker)
**SR-1 — blocker — Requirements 5–9, 23, AC-8. Optional review consumes the mandatory review.**

An unknown-cause defect gets an optional review, is marked fixed and returns. Requirement 5 mandates a review, requirement 7 mandates an immediate blocker if this was the additional round, and requirement 9 allows the user to decide. It is unclear whether requirement 7 applies to optional reviews at all.

**Suggested change.** Define the effect of an optional review on subsequent occurrences of the same finding. Specify the precedence of the immediate blocker, the per-finding rule and the feature budget. Add this sequence to AC-8 in both modes.

Decision: **accepted**: a real gap with two outcomes. Any return after an external review about the finding is now a blocker, whether that review was mandatory or optional (requirement 7); another finding after the budget is used is a blocker too (9). AC-7 d, e.

## SR-2 (blocker)
**SR-2 — blocker — Requirements 5–9, AC-8. Several findings in one round have no processing order.**

A report can contain two new repeated findings, or a repeated finding and an unrelated out-of-plan blocker. Processing them in report order can spend the budget before discovering that the feature must stop. Two mandatory reviews can also compete for the same unused budget.

**Suggested change.** Classify the entire report before starting a review. Resolve unconditional blockers first, then determine whether the required reviews fit the remaining budget. Define the outcome when multiple findings qualify simultaneously. Check that reversing their order produces the same result.

Decision: **accepted**: the result depended on the order of the report. The whole report is sorted first, and findings that qualify share one request (6). AC-7 f, g.

## SR-3 (major)
**SR-3 — major — Requirements 5, 7, 8, 26, AC-8. The round limit has more than one dimension.**

Committed `SKILL.md` counts test and review rounds separately. `stages/review.md` requires another test round after a review fix. A finding in review round 3 with six test rounds already consumed cannot be fixed through the normal procedure. Conversely, `stages/batch.md` allows the user to grant extra rounds, so AC-8(d) is not universally true. A first library recurrence also needs a remaining round for web research and the fix.

**Suggested change.** Check both counters against their effective limits before any further implementation, including library research. Test `(test, review)` values `(6,3)`, `(5,5)`, `(6,6)` and a user-authorized extension. Reconcile the unconditional round-7 checks in both stage files with extensions, expanding requirement 26 if necessary.

Decision: **accepted**: checked: `SKILL.md` counts both separately and the user can allow extra rounds (`stages/batch.md`, Unparking). Both counters are checked before anything starts (6). AC-7 h.

## SR-4 (major)
**SR-4 — major — Requirements 5–8, 23. The identity and history of a returned defect are insufficient.**

Committed `templates/state.md` records an ID, round, severity, summary and status. It has no explicit link between a new finding and an earlier fixed one, or record that library research has already occurred. A tester finding can return as a reviewer finding under another ID. A rebase can change commit hashes and line numbers. The Architect may repeat research, miss the mandatory review or grant a second fix.

**Suggested change.** Keep a stable recurrence link across TD/RV IDs, record the research and external-review outcomes against that identity, and define location matching after code moves. Treat missing fields in existing feature states as empty and reconstruct relevant history from existing reports. Add a resume and cross-stage recurrence case.

Decision: **accepted (partly)**: the link between the findings was missing: the summary begins with `returned (<earlier id>)`, also across TD and RV (5). Not taken: formal location matching after code moves; the Architect judges that today, and no case of it is known.

## SR-5 (major)
**SR-5 — major — Requirements 1, 5–8, 26. The defect procedure conflicts with existing routing.**

`stages/test.md` sends defects in tests back to the tester in the same round and sends minor defects to the summary. `stages/review.md` also creates TD findings after full-run failures. Requirement 5 covers any repeated finding, while requirement 7 requires an implementer round. A repeated test defect could therefore trigger an excluded test review or be assigned to the wrong agent. `stages/implement.md` also permits another implementer dispatch after failed verification.

**Suggested change.** Limit the trigger explicitly to blocker/major production defects eligible for implementation. State whether full-run and manual-check defects qualify, whether verification retries consume the extra round, and what happens if the implementer returns without fixing the finding. Cover these routes in AC-8.

Decision: **accepted**: the trigger is limited to blocker and major findings in production code, from every stage; all others as today (5).

## SR-6 (blocker)
**SR-6 — blocker — Requirements 11, 16, 20–21. A dirty repository can produce incompatible batch instructions.**

Suppose another process leaves an unrelated tracked change while the review is being prepared. The script refuses with 2. Requirement 21 says to park and continue. Committed `SKILL.md`, `stages/batch.md` and `scripts/batch.ps1` prohibit switching with a dirty tree. Committing only the feature's files cannot resolve that condition. An optional review encountering the same refusal has no specified outcome under requirement 11.

**Suggested change.** Give repository integrity and inability to restore a safe working state precedence over continuation. End the run with the files untouched in that case. Define handling for every exit code in both modes, including optional refusal, permission denial and failure to launch. Test an unrelated dirty file remaining after refusal.

Decision: **accepted (another solution)**: the contradiction is real. Codex is read-only, so the script needs no clean working copy: this refusal is gone, and with it the case. Every failure has one outcome (10).

## SR-7 (blocker)
**SR-7 — blocker — Requirements 15–19, AC-1–5. Interrupted output and concurrent retries are unsafe.**

The [0.180.0 launcher](https://raw.githubusercontent.com/openai/codex/rust-v0.180.0/codex-rs/exec/src/lib.rs) binds the output destination before starting the agent. A direct `-o` destination can therefore exist before a successful review. A crash can leave an empty or partial response that requirement 16 refuses to overwrite, while requirement 19 requires restarting under the same ID. The original process may also still be running when the Architect resumes.

**Suggested change.** Acquire an exclusive working-copy lock, write to a unique temporary output, validate after successful process completion, then publish the response atomically. Define recovery for a live owner, abandoned lock, partial output and completed response. Bind the response to the request and reviewed commit. Test two simultaneous starts, interruption during writing, and resume after `HEAD` changes.

Decision: **accepted (partly)**: checked: with a direct `-o` file an interrupted review could never be started again. Now a temporary file per start that becomes the answer only when complete (16), and a rule for resuming (17). Not taken: a lock; only the Architect starts reviews, one at a time, and a second process could waste some limit but change nothing.

## SR-8 (major)
**SR-8 — major — Requirements 13, 16, 19, AC-1, AC-4. The completeness check accepts a broken review.**

`Reviewed by:` alone passes. So do a header followed by a refusal, a truncated finding, or a valid-looking response produced by a process that exits unsuccessfully. AC-4 does not explicitly combine valid output with a nonzero exit. An empty set of findings has no defined representation.

**Suggested change.** Require successful CLI completion, a nonempty model or `unknown`, and an explicit review outcome with either complete findings or a no-findings declaration. Distinguish inability to review from no findings. Add malformed, truncated, header-only, zero-finding and nonzero-with-valid-output cases.

Decision: **accepted (partly)**: the answer needs exit code 0, the first line and the closing line `End of review` (12, 16); `No findings` and `Cannot review` are defined. Not taken: checking the content by the script; the Architect reads every answer.

## SR-9 (major)
**SR-9 — major — Requirements 15, 17, AC-1, AC-7. The real integration check can pass without exercising the sandbox.**

The pinned CLI's [output writer](https://raw.githubusercontent.com/openai/codex/rust-v0.180.0/codex-rs/exec/src/event_processor.rs) writes the final message from the host process. This supports `read-only` with `-o`. AC-7 nevertheless passes if Codex simply declines to attempt the write, or cannot run any command. The draft review also reads committed `main` while another feature is in progress, so it cannot establish that the proposed clean-tree wrapper and background wake-up work.

**Suggested change.** Require evidence of a successful Git read of a known committed value, an attempted and denied harmless write, the effective sandbox and approval policy, a new thread, an unchanged spec-session ID and actual background completion in Claude Code. Record the Windows result separately from the source-based feasibility conclusion.

Decision: **accepted**: AC-6 now needs a value that was read, a refused write in the event log, the settings in the session file and the wake-up.

## SR-10 (major)
**SR-10 — major — Requirements 16–17, AC-5. The timeout does not establish process-tree termination.**

On Windows, [.NET documents](https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.process.kill?view=net-11.0) that waiting for a killed parent does not establish that its descendants exited. A launcher can exit before a child, and a child can retain redirected streams. AC-5 misses both cases. In some [unattended Claude Code execution modes](https://code.claude.com/docs/en/tools-reference), the outer background timeout can also expire before 60 minutes.

**Suggested change.** Define the deadline from launch through input and output handling. Require containment of the launched process tree, for example a compatible [Windows Job Object](https://learn.microsoft.com/en-us/windows/win32/procthread/job-objects), and verification of cleanup before releasing the working copy. Test an early-exiting parent, grandchild, full output pipes, wrapper termination and unrelated Codex process survival. Set the outer timeout above the wrapper deadline where applicable.

Decision: **accepted (partly)**: the limit is 30 minutes instead of 60 (the longest review so far took 7), and the child processes are ended too. Not taken: Windows Job Objects; a process that is left over is read-only.

## SR-11 (major)
**SR-11 — major — Requirement 16, AC-3, feasibility checks. Exit code 3 costs more than it brings.**

The pinned [JSON event schema](https://raw.githubusercontent.com/openai/codex/rust-v0.180.0/codex-rs/exec/src/exec_events.rs) exposes the failed-turn error as a message string. The [error formatter](https://raw.githubusercontent.com/openai/codex/rust-v0.180.0/codex-rs/protocol/src/error.rs) has several usage-limit messages. A stand-in emitting the string chosen by the implementation proves little. Matching arbitrary output can also classify a review discussing subscription limits as a quota failure.

**Suggested change.** Drop exit code 3 and AC-3 as a separate classification. Preserve a sanitized failure diagnostic under exit 4. Requirement 11 already gives both failures the same operational outcome. If retained, recognize only a terminal failure using verified fixtures, including ordinary rate limiting, authentication failure and successful output mentioning exhaustion.

Decision: **accepted**: exit code 3 and its criterion are gone; the script has only 0 and 1 (16).

## SR-12 (blocker)
**SR-12 — blocker — Requirements 13–16, 18, 22–23, AC-2, AC-10. The unattended entry point lacks input and disclosure boundaries.**

The ID is used to construct paths, but no validation is required. A process topic can contain path separators or collide with another review kind. Read-only execution still permits reading sensitive files. Requirement 14 covers the request, while directly referenced files and the committed answer can also contain secrets. AC-10 checks the permission entry without checking what the allowed script accepts.

**Suggested change.** Define disjoint, restricted ID formats and enforce containment under `.review/`, including Windows path aliases and redirected paths. Restrict review material to appropriate repository files, exclude credentials and local data, and sanitize answers before committing them. Test invalid IDs, collisions, redirected paths and synthetic sensitive content. Verify the actual permission pattern permits only the intended invocation.

Decision: **accepted (partly)**: ids are restricted (15, AC-2); the request forbids `.env`, user secrets and everything outside the repository (12), and answers are checked before the commit (13). Not taken: a technical barrier for reading; the spec review has had the same access since it exists.

## SR-13 (major)
**SR-13 — major — Requirements 9, 11, 19, 23. Budget accounting is undefined across failures and resumes.**

An optional review may time out after consuming subscription capacity. A mandatory review can be waived by the user. An interrupted review may have completed before `state.md` was updated. The proposed field cannot distinguish these states reliably. A second user-authorized review also has the same filename and single finding field as the first.

**Suggested change.** Define precisely when the feature budget is reserved, consumed and released. Record pending, completed, failed, skipped and waived outcomes with finding and attempt identity. Preserve earlier decisions on authorized exceptions. Test interruption before launch, after response publication and before recording the decision, plus optional failure followed by mandatory recurrence.

Decision: **accepted**: only an answer uses the budget (9); `asked` and `answered` in `state.md` cover interruptions (17).

## SR-14 (major)
**SR-14 — major — Requirements 1–3, 10–11, 20–21, AC-8. Document review exceptions leave approval paths undefined.**

An ADR may change materially after the combined spec review. A workflow branch may contain both reviewed changes and an unrelated gate change. AC-8(i) requires review for a raised round limit even when that exact change was already covered by a reviewed spec. Mandatory ADR or workflow review failure in batch mode has no obvious feature to park for a standalone document. A rejected or partly accepted blocker also has unclear second-round consequences.

**Suggested change.** Identify the reviewed revision and the rule for material changes before approval or merge. Define who compares the final diff with the reviewed scope, whether a second round is required or discretionary, and what happens after unresolved findings in that round. Limit unattended starts explicitly to eligible defect reviews. Add combined, changed and mixed-scope cases.

Decision: **accepted (partly)**: only the part not described by a reviewed spec is reviewed (3), a batch makes only reviews about defects (18), anything beyond the second round is decided by the user (9). Not taken: recording revisions; the user approves the final text in any case.

## SR-15 (major)
**SR-15 — major — Requirements 16, 23–25, AC-9. The trial results cannot be reconstructed.**

`docs/review-log.md` records only critical findings and only blockers in its Workflow section. Defect reviews add no rows. Requirement 23 gives audits no recording destination and gives architecture/workflow reviews no durable usage record or record of zero findings. Subscription percentages are cumulative window readings. Concurrent use or a reset can invalidate an inferred per-review cost.

**Suggested change.** Define a durable, minimal record for every completed review, including zero findings and audits. Specify the start of the trial, whether second rounds count, how five completed features are counted, and how the checkpoint is marked delivered. Record window readings with timestamps and reset boundaries, labeling unavailable or unattributable costs accordingly. Test the threshold with both zero-finding reviews and missing telemetry.

Decision: **accepted (partly)**: one row per answered review in `docs/review-log.md`, also with zero findings (21), and the trial simply ends at ten rows (22). Not taken: reset times of the windows; the numbers are for orientation.

## SR-16 (major)
**SR-16 — major — Requirements 12–13, 23–27, AC-6, AC-9. Several deliverables have no behavioral acceptance check.**

AC-9 can pass with a missing ML prompt, a prompt sent for every spec, no actual decision recording, or no checkpoint report. AC-6 checks bytes delivered to a stand-in but leaves encoding, empty input, line endings and the response round trip unspecified. Requirement 26 says nothing else changes while the acceptance section requires a committed test report, and existing Git rules can require review-log updates.

**Suggested change.** Add paired ML and non-ML request inspections, a defect and document review recording walkthrough, and a checkpoint example. Specify UTF-8 input and output behavior, including empty requests, BOM, CRLF and no final newline. Clarify that the file list covers workflow implementation and explicitly identify permitted evidence and review records. Narrow AC-9 to actionable contradictions and authoritative definitions, allowing links and stage-specific routing.

Decision: **accepted (partly)**: AC-8 for the ML part, AC-9 covers every file, UTF-8 in AC-1, an empty request in AC-2, the file list names the exceptions (23). Not taken: cases for BOM and line ends; the text is passed on unchanged.
