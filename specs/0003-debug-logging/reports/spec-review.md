# Spec review: 0003-debug-logging

Reviewer: ChatGPT (round 1, 2026-12-21), exchanged through `.review/0003-*.md`. Findings verbatim; the Architect's decision under each. "Verified" and "reproduced" refer to runs of Host in a scratch copy on 2026-12-21.

## SR-1 — major — Define which events may reach the console

- Section: Owner decisions, requirements 1, 3 and 5, ADR 0003:33–36.
- Problem: The owner reserves errors and debug details for the file. “Console, as today” leaves the existing unrestricted Console sink in place. A category override enabling Debug can therefore send detailed events to both sinks. A console minimum of Information alone would still allow errors and warnings carrying exceptions.
- Why it matters: The implementation could pass every file assertion while printing the very details intended to stay in the file. High-volume console output also undermines targeted diagnosis.
- Suggested change: Define the console contract explicitly, including the treatment of Warning events carrying exceptions and failed HTTP summaries. Keep the existing file-only decision. Add a one-off check capturing both sinks during a debug reproduction and a failed request. Verify the allowed routing with configuration alone before approving the plan. If it cannot be expressed with the installed components, use the escalation in requirement 5.

**Decision: accepted (partly).** Taken: `Debug` lines do not go to the console, only to the file; verified that a minimum level on the console sink does this with configuration alone (requirement 1, AC-3). Not taken: keeping errors out of the console. The owner's decision was file instead of database; it said nothing against the console, which the skeleton already uses and which stays useful when the file cannot be written (SR-8).

## SR-2 — major — A handled 500 can legitimately produce two Error events

- Section: Requirements 2–3 and AC-2. See src/AiSandBox.Host/Program.cs and ErrorHandling/ApiExceptionHandler.cs.
- Problem: ApiExceptionHandler logs the unexpected exception at Error. UseSerilogRequestLogging wraps UseExceptionHandler and observes the resulting 500. The installed Serilog.AspNetCore 11.0.1 DefaultGetLevel selects Error for status codes above 499 even when no exception escapes. The request summary is a second event with the same trace.
- Why it matters: Counting all Error lines for the trace rejects correct behavior. A minimum level of Information does not force the request summary to Information.
- Suggested change: Require exactly one exception-bearing Error event from ApiExceptionHandler for the request, including the thrown exception and a known stack frame. Separately require one HTTP completion event with the same TraceId and status 500. Describe Information as the minimum level for request logs. Count events rather than physical lines. If all summaries must be Information, flag that separately under requirement 5.

**Decision: accepted.** Reproduced in a scratch copy: a failed request gives two `Error` events with the same TraceId, one from `ApiExceptionHandler` with the exception and one request line with status 500. AC-2 now expects exactly these two. No other component logs the exception.

## SR-3 — major — Cleanup can erase unrelated evidence

- Section: Requirement 6.4, AC-7 and the multi-Host observation.
- Problem: Deleting every host-*.log after a fix removes historical logs and closed files belonging to other runs. A second Host may write a suffixed file. The skill does not say what to do when a cause is known but the fix is unverified, the user declines a stop, or reproduction fails.
- Why it matters: A successful investigation can destroy evidence for another failure. Consent to stop a Host does not establish ownership of all files in its folder.
- Suggested change: Prefer a disposable reproduction directory. Record the initial file inventory and the process started by the agent. Delete only files exclusively owned by the verified reproduction. Preserve mixed, pre-existing, locked and unrelated files, and report their paths. Keep evidence until a fix is verified. Extend AC-7 with a pre-existing sentinel log and an unresolved case. The empty-folder assertion applies only to a clean isolated run.

**Decision: accepted (partly).** Taken: files are deleted only after the fix is verified; before that the agent looks for errors with another cause and, if there are any, keeps the files and reports them; files locked by another Host are skipped and reported. Not taken: a file inventory, ownership per run and a disposable reproduction folder. The owner decided that logs are disposable and simply deleted after the fix; retention removes them anyway.

**Changed after the review (user decision, 2026-12-21):** the agent deletes no log files at all; only Serilog's limit removes old ones. The finding no longer applies.

## SR-4 — major — Restore the original configuration safely

- Section: Requirements 4 and 6.2–3, AC-4 and AC-7.
- Problem: Resetting to Information assumes the original effective value and file were clean. An agent could overwrite a user's Debug or Warning setting or concurrent edits. A clean git diff is not a valid invariant when the file already had local changes. A process interruption can also leave the committed file at Debug.
- Why it matters: The skill can discard user work, change all running instances sharing the file or leave verbose logging enabled.
- Suggested change: Capture the starting value and existing diff. Prefer an isolated copy when settings are dirty or shared. Verify a known marker after reload before reproducing. Restore only the value changed by this investigation if still owned, preserve unrelated edits, then verify the effective level and original diff. Document recovery after interruption and report restoration failures. Exercise an unsuccessful reproduction and an initially modified file.

**Decision: accepted (partly).** Taken: the agent notes the starting level and restores that value, not always `Information`; it changes only this one value; the check compares the diff before and after; if `Debug` was already on, it stays on. Not taken: an isolated copy of the settings and a recovery procedure after an interruption. A leftover `Debug` is visible in `git status`, and the workflow's start check shows it.

## SR-5 — major — Isolate every test Host and avoid false-positive reload tests

- Section: Requirements 1 and 4, AC-2 through AC-4, AC-8 and F1.
- Problem: Existing ClientRoutingTests, ErrorHandlingTests, HealthEndpointTests and TelemetryTests construct WebApplicationFactory instances. A relative file sink can write under the test process working directory, outside the single folder checked by AC-8. Existing factories can also contaminate each other's events. A separate listening configuration file may not be the one read by the test Host.
- Why it matters: AC-8 can pass with leaked logs, and stale events can satisfy AC-2 or AC-4. Removing files after a test does not demonstrate that no real Host logs were touched.
- Suggested change: Apply isolation to all existing and new factories, with unique temporary sink paths and cleanup after disposal. Preserve the committed logging settings except for test paths and deliberate level changes. Avoid process-wide working-directory changes. For AC-4 use one Host, a private reloadable copy and distinct markers before, during and after the switch. Wait for bounded evidence of each transition and use a positive control for phases that assert absence. Check for artifacts in the test working directory too.

**Decision: accepted.** Confirmed: four test classes start Host eight times, in parallel, and with a file sink each would write to `logs/` in the test process folder. Every test Host now writes to its own temporary folder (requirement 9, AC-8), and AC-4 has markers in all three phases.

## SR-6 — major — The intended debugging agent cannot invoke the skill

- Section: Requirement 6 and AC-7, .claude/agents/implementer.md:4–5.
- Problem: Implementer has an explicit tools list without Skill and preloads only web-research. Tester has Skill. An AC run performed by the main session would not establish that the normal defect-fixing agent can invoke debug-logs.
- Why it matters: The intended workflow can fail precisely when a finding returns to Implementer.
- Suggested change: Name the role expected to reproduce a defect. If it is Implementer, allow Skill and add a concise invocation condition to its instructions. Keep debug-logs on demand. Run AC-7 through the actual role and verify that it can read ignored log files and restore the configuration within its permissions.
- Reference: [Claude Code subagent tools and skill preloading](https://code.claude.com/docs/en/sub-agents#preload-skills-into-subagents).

**Decision: accepted.** Confirmed in `.claude/agents/implementer.md`: no `Skill` tool, only `web-research` is preloaded. The implementer gets the `Skill` tool and one line on when to use `debug-logs`; AC-7 runs through the implementer.

## SR-7 — major — Full exceptions and secret-free output need a defined boundary

- Section: Requirements 2, 5 and 7, AC-2.
- Problem: Raw exception messages, inner exceptions and structured properties can contain sensitive values even when the log template itself contains no secrets. Existing ErrorHandlingTests deliberately propagate a supplied message into a test exception. A file template cannot infer which arbitrary substrings are sensitive.
- Why it matters: A blanket “no secrets at any level” guarantee is not established by formatting alone. An investigating agent could also copy raw sensitive content into versioned reports.
- Suggested change: Specify which values must never enter logging calls and how exception-producing boundaries handle sensitive data. Use a synthetic marker to check a representative sensitive path in both sinks. Prohibit copying raw credentials into reports. If arbitrary exception redaction is required, resolve feasibility against requirement 5 before implementation. Keep diagnostic exception type and safe stack details.

**Decision: accepted (partly).** The blanket sentence promised too much. The rule now says what our code must not do: pass secrets to log calls or into exception messages, or copy them from a log into reports. Not taken: redaction of arbitrary exceptions and a marker test here. The only secret today is the connection string, and spec 0002 (requirement 7, AC-5, AC-7) already covers and tests it.

## SR-8 — minor — Missing or failed file sink can look like missing evidence

- Section: Requirements 1, 5 and 6, AC-1 and AC-7.
- Problem: No outcome is defined for an unwritable directory, a conflicting file named logs, or a switch that never becomes effective. Searching only the unsuffixed daily file can also miss the active writer.
- Why it matters: An agent may reproduce repeatedly or report that no error occurred when it was reading the wrong file or no file was written.
- Suggested change: Specify expected Host behavior for unavailable file logging. Have the skill verify a fresh correlated event across current and rolled files, use bounded waits, report unavailable evidence and restore settings. Test the failure path in a disposable copy. Escalate any required production code under requirement 5.

**Decision: accepted.** Verified: with a file named `logs` in the way, Host starts, serves requests and logs to the console, without any message about the missing file. This is the wanted behavior (logging must not stop Host) and is now stated and tested (AC-9). The skill first checks that a fresh line reached the newest file.

## SR-9 — minor — Make retention and size checks reproducible

- Section: Requirement 1, AC-5 and AC-6.
- Problem: The date format, roll suffix, byte value of 100 MB and age ordering for seeded files are unspecified. Arbitrary names matching the wildcard need not match the rolling sink's filename pattern. Ten files do not establish a hard byte ceiling.
- Why it matters: A fixture can report false failures or imply a disk quota the stated settings do not enforce. Running AC-5 in the normal log directory can trigger automatic deletion of real logs.
- Suggested change: Use a disposable folder, valid dated and numbered names, a known rollover order and an unrelated sentinel. State the exact configured byte count and describe total size as approximate. Assert the newest recognized files survive, including multiple rolls on one date.

**Decision: accepted.** Exact byte count, a disposable folder and valid file names in AC-5; the total size is called approximate.

## SR-10 — minor — Cover the full formatting and level contract

- Section: Requirements 2–4 and AC-1 through AC-4.
- Problem: The current checks omit the timestamp offset, source category and JSON remainder. A generic Microsoft category does not test the lifetime exception, a third-party category or the HTTP summary during Debug. Startup and non-request events may have no active TraceId.
- Why it matters: A format that cannot support reliable searching or a broad framework override may still pass.
- Suggested change: Emit an event with a known category and an extra structured property, parse the JSON remainder and verify the offset. Define the absent TraceId representation. Check a third-party category, normal startup/shutdown and HTTP summaries before and during the level switch. Define “source class” as the logger category when a concrete class is unavailable.

**Decision: accepted (partly).** Taken: AC-2 checks the whole line format; AC-3 adds a third-party category and the exceptions of requirement 3; an absent TraceId is an empty field `[]`; "source class" is now "logger category". Not taken: repeating all of this during the level switch, because the switch changes only the `AiSandBox` level.

## SR-11 — minor — Distinguish the rule from the simulation implementation

- Section: Requirements 5 and 7, scope exclusions for 0004.
- Problem: “Costs nothing noticeable” has no measurable threshold. Structured templates alone do not defer expensive observation formatting. “Except a failure” could be interpreted to include ordinary game losses or invalid moves.
- Why it matters: A seemingly compliant implementation can allocate on every disabled Debug call or emit millions of Warning events.
- Suggested change: For 0003 verify the rule text only. Require expensive diagnostic-only argument construction to be skipped when Debug is disabled. Preserve the existing distinction between game outcomes and operational failures. Defer a representative disabled-path test or benchmark to 0004. Clarify that the no-code restriction concerns production logging changes and permits test fixtures.

**Decision: accepted.** The unmeasurable phrase is replaced by a rule that can be reviewed, game outcomes are excluded from "failure", a measurement is left to 0004, and requirement 5 says it is about production code.
