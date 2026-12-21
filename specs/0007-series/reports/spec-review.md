# Spec review: 0007-series

Reviewer: ChatGPT (round 1, 2026-12-21), exchanged through `.review/0007-*.md`. Findings verbatim; the Architect's decision under each. Requirement and AC numbers in the findings refer to the draft handed over for review, in the decisions to the updated spec.

Static review of the matching draft on main at 63c636a. Cross-checked the 0002 and approved 0004 contracts, current architecture rules and queue. The engine is not implemented yet. I independently recalculated the nine AC-1 values with unsigned 64-bit intermediate arithmetic and signed outputs. No runtime, database or throughput tests were run. The findings keep the owner's lifecycle choices, feature boundaries and ten-failure decision.

## SR-1 — blocker — A committed command can lose its HTTP response

- Section: Requirements 4, 7, 9 and 11. AC-8, AC-16, AC-17 and AC-24.
- Problem: “If Host goes down before that, the command did not happen” and “Nothing is queued on an error” promise more than a database transaction can guarantee. The database can commit a start, stop-all or deletion just before Host dies or the connection drops during commit acknowledgement.
- Why it matters: A retry of start may create a second million-episode series. A committed deletion cannot be rolled back because the client missed its 204.
- Suggested change: Define the durable commit as the point of effect. Reserve no-change guarantees for confirmed rejections or rollbacks. Treat lost acknowledgements as unknown outcomes and document reconciliation before retry. For start, decide how a caller recovers the generated ID and seed, for example through a client request identifier with defined retry semantics. Test failure before commit and after commit but before response, including a retry.

**Decision: accepted (partly).** A command has happened when its transaction is saved; a lost answer is an unknown outcome and the caller reads the list first (requirement 9). Not taken: a client request identifier. There is one user on one computer, a doubled series is visible in the list and can be cancelled; the identifier would need storage and retry rules for a rare case.

## SR-2 — blocker — Final result, Stop and completion have different ordering rules

- Section: Requirements 5, 7–9, AC-12 and AC-20. Dependency 0004, requirement 11.
- Problem: “Whatever is saved first wins” conflicts with “when the last episode ended before a stop”. The engine considers a terminal step finished when applied. Its result may still be in memory. A stop can arrive after that step and before the batch commit. Flushing all finished results and then saving Stopped could leave zero missing episodes, forbidden by AC-20. A crash between the last batch and the terminal state creates a similar gap.
- Why it matters: The API can return the wrong status or leave a series holding the queue despite no remaining work. Comparing row counts alone also fails when the final attempts include tolerated failures.
- Suggested change: Define a single ordered transition. Stop blocks new work, signals cancellation, collects already-finished outcomes under the 0004 contract and checks exhaustion and failure rules before persisting the final state. Make the final batch, counters and terminal state atomic or specify recovery for a fully accounted Running row. Test the final step applied with its save held back, cancellation before that step, the last tolerated failure, and shutdown at final flush. Specify the IDs returned by stop-all when completion wins.

**Decision: accepted.** A real contradiction. Requirement 9: a stop first collects what is finished; if nothing is left, the series ends by itself and the stop is a 409. The last batch and the new state are one transaction (requirement 5). AC-20 has the cases.

## SR-3 — major — Stop-all must be ordered with worker claims and resume

- Section: Requirements 3, 4 and 9, AC-6, AC-10 and AC-24.
- Problem: The stated race allowance covers a concurrent start but does not define ordering for resume, dequeue, stop, cancel or two concurrent stop-all calls. A single user can submit overlapping requests. Queued rows can also share creation timestamps, and a resumed Stopped series must go behind newer rows despite its older ID.
- Why it matters: A worker can claim B while stop-all is draining A. A stale completion can undo a stop or write after deletion. FIFO based only on creation time cannot implement both resume rules.
- Suggested change: Define a total queue order independent of creation/list order. Serialize command effects and worker claims, including the interval while running work drains. Return exactly the IDs transitioned by that operation. Test stop-all against a gated claim and concurrent resume, duplicate resume of one Stopped series, cancel during a pending flush and tied acceptance times. Require no late writes or work after successful deletion.

**Decision: accepted.** The place in the queue is its own number; commands and the worker's choice take effect one after another; nothing is run or saved after a stop or cancel (requirement 4, AC-7, AC-8, AC-24). Stop all does not return ids any more (see SR-9).

## SR-4 — major — Startup and reconnect need a recovery barrier

- Section: Requirements 4 and 7, AC-10, AC-16 and AC-17.
- Problem: Host can serve commands while the worker is still discovering a stale Running row. Reconnect also leaves open what happens if a batch actually committed but its acknowledgement was lost. Blindly applying the in-memory counters or blindly changing a completed row to Interrupted is unsafe.
- Why it matters: The API can expose a nonexistent active worker, dispatch a later series past an interrupted head, or double-count outcomes. A signal received during recovery can also be lost.
- Suggested change: Define command behavior before recovery completes. Reconcile from committed state before admitting claims, condition the interruption transition on persisted Running, discard stale buffers and scan eligible queued work even if no notification survives. Test a post-commit disconnect, startup with Queued rows only, and a resume request racing recovery. An Interrupted series must still require user action.

**Decision: accepted.** Commands get 503 until the worker has looked for a `Running` series; after a loss only saved data counts (requirement 7, AC-10, AC-16, AC-17).

## SR-5 — major — Batching describes an impossible deadline under backpressure

- Section: Requirements 5 and 10, AC-18 and F1.
- Problem: A database write held for several seconds cannot be committed within one second. A timer based on the last arrival can indefinitely postpone a partial batch. “Fixed limit” has no value or formula, and AC-18 forbids new starts during a held save without defining whether a second buffer is allowed.
- Why it matters: Implementations can disagree about progress freshness, crash exposure, memory use and whether simulation overlaps persistence.
- Suggested change: Define one second from the oldest unsaved outcome to initiating a flush when the writer is available. Flush at 1,000 or on draining, whichever comes first. Specify whether the writer blocks dispatch immediately or at capacity. Require a documented bound including queued outcomes, in-flight writes and already-running producers. Treat freshness as a healthy-database target. Use a gated writer and controlled clock to test continuous arrivals, the count trigger, saturation, release and shutdown.

**Decision: accepted.** A save starts 1 second after the oldest waiting result, one save at a time, and the memory limit is a number (requirement 5, AC-18).

## SR-6 — major — Failure accounting does not define the unit of a run

- Section: Requirements 6–10, AC-13 through AC-17.
- Problem: Consider 49 valid results, then a stop, then the only missing episode fails on resume. “No successful run of any episode” can mean none in this attempt or none across the series. A valid episode ending at the turn limit could also be mistaken for an execution failure. The reset point for failed counts and last error codes is unspecified.
- Why it matters: Identical durable results can yield Completed or Failed. During a failure-only interval there may be no result rows to trigger persistence of the changing counters. AC-17 cannot equate done with saved rows when failures exist.
- Suggested change: Define valid execution as won or lost. State the scope of the zero-valid-results rule and the transaction that resets attempt failures on resume. Persist failure-only progress. Assert result rows = won + lost, done = rows + current failed and left = total - done. Test the 49+1 case, an all-lost series, an outage after only failures and retry of a sparse set of missing numbers. Limit uninterrupted-run equivalence to deterministic episode results, excluding transient failure history.

**Decision: accepted.** `Failed` without a valid result counts over all runs of the series; won and lost are both valid; counters are saved without results too; the equations are in requirement 10 (requirements 5, 6, 8; AC-15, AC-17).

## SR-7 — major — Failure limit and logging disagree

- Section: Requirements 8, 12 and 13, AC-14 and AC-22.
- Problem: The owner specifies ten failures, the configuration exposes a variable FailedEpisodesLimit and logging assumes at most ten. Concurrent failures can be logged before the threshold decision. The handling of an unrelated OperationCanceledException is unclear.
- Why it matters: The persisted count, last error code and number of logged failures can disagree. Treating every cancellation exception as a requested cancellation could silently lose an episode.
- Suggested change: Align the setting with the owner decision. If ten is fixed, remove or constrain the override. If configurable, confirm this with the owner and bind the log cap to the effective limit. Admit failures through one ordered counter before logging. Distinguish cancellation by the episode token from an unrelated exception. Test simultaneous throws at the threshold, the separate series failure event, and preservation of valid results already finished.

**Decision: accepted (partly).** The log limit follows the setting, failures are counted one after another before they are logged, a foreign `OperationCanceledException` is a failed episode (requirements 8 and 13, AC-14, AC-15). Not taken: removing the setting. The user agreed to 10 as a configurable value.

## SR-8 — major — Running time, speed and ETA lack formulas

- Section: Requirement 10 and AC-19.
- Problem: The spec does not define whether speed counts failed attempts, persisted outcomes or current progress. Resume resets failures but keeps accumulated time. A crashed worker has no trustworthy endpoint for its last running interval. A long first episode may produce no batch for minutes.
- Why it matters: Including downtime can inflate runtime by hours. The same saved state can produce different speeds and ETAs. AC-19 has no independent numerical oracle.
- Suggested change: Define the numerator, elapsed-time denominator, units, rounding and unavailable values. Specify first-start and end timestamps after stop, failure and resume. Bound crash-time accounting with a durable checkpoint or explicitly document its precision. Add a numerical clock fixture spanning two runs, queue wait, downtime and retry, plus a long episode with no completed results. Never include time while stopped or interrupted.

**Decision: accepted.** Formulas, units and empty values are in requirement 10; the running time is saved at least every 10 seconds, so downtime never counts (AC-18, AC-19). The speed is the one of the latest run, because the threads can change on a resume.

## SR-9 — major — Command results conflict with the CQRS contract

- Section: Requirements 9, 11, 14 and 15. ADR 0004 lines 11 and 17, .claude/rules/application.md:11 and glossary entry Command.
- Problem: Commands currently return nothing or the ID of what they created. Stop-all must return the exact set of affected IDs. Start must return an ID and a possibly generated seed. A follow-up list query cannot reliably reconstruct the stop-all set because previously stopped rows and concurrent transitions are indistinguishable.
- Why it matters: A correct atomic response can violate a mandatory review rule, or a compliant handler can produce the wrong API response.
- Suggested change: Permit narrowly scoped command receipts containing values determined by the mutation, including affected IDs. Keep read models reserved for queries. Update ADR 0004, the application rule, glossary and any matching review checklist in requirement 15. Test that already-stopped rows are absent from the returned set.

**Decision: accepted (partly).** The conflict is real, but solved without changing ADR 0004: stop all answers 204 without ids, because the caller reads the list anyway; Host makes the random seed and already knows it, so the start command returns only the id (requirement 11).

## SR-10 — major — Effective settings and machine limits

- Section: Requirements 1, 5 and 12, AC-3, AC-4, AC-5, AC-10, AC-22 and AC-25.
- Problem: API validation rejects values above logical processor count, while configuration clamps them. It is unclear whether an omitted thread count is resolved at acceptance or dispatch, and whether a resume with no body retains the previous explicit value. Fixed 8-, 4- and 12-thread scenarios can fail on valid smaller machines.
- Why it matters: A queued series can report a different setting from what it runs. The tests can reject correct validation on a laptop or constrained CI host.
- Suggested change: Separate invalid explicit input from configuration fallback. Define the snapshot point for defaults, precedence on resume and handling of reduced CPU capacity after restart. Test a configuration change while a series waits and while another runs. Use injected capacity for functional tests and report actual distinct supported degrees for AC-25.

**Decision: accepted.** Requirement 12: a number in a request is checked, a number from the settings is lowered; it is taken when the series starts to run; a resume without a number keeps the one of the series. The tests replace the number of processors (AC-3, AC-4, AC-22, AC-25).

## SR-11 — major — Database outage, missing schema and worker fault are distinct

- Section: Requirements 7, 8 and 11, AC-16, AC-17 and F1. Dependency 0002, AC-9.
- Problem: A reachable but unmigrated database is supported by 0002. Missing tables, invalid credentials, permanent SQL errors, unavailable storage and an episode exception cannot all use the same five-second reconnect path. A worker fault also needs a working database to persist Failed.
- Why it matters: The worker may retry permanent errors forever, strand a Running row or start another series before the failed state is durable.
- Suggested change: Define observable behavior for an unavailable database versus unavailable schema and a non-connectivity worker fault. Keep Host liveness independent and migrations runner-owned. Define a measurable detection target in F1, including a stalled write rather than only a stopped container. Inject a worker fault outside episode execution, assert its distinct reason and subsequent queue progress, then test loss of storage while recording that fault.

**Decision: accepted (partly).** Missing tables and an unavailable database are treated alike, with 503 and a new try every 5 seconds; a worker fault is separate; no answer to a save within 30 seconds counts as lost (requirements 7 and 8, AC-16, AC-17, AC-27). Not taken: different behavior per kind of database error. After every one the series is `Interrupted` and waits for the user, so nothing is repeated without end except the cheap check whether the database is ready; the log has the cause.

## SR-12 — major — Cancellation cannot transactionally erase log history

- Section: Requirements 9 and 13, AC-8 and AC-21.
- Problem: “What remains is one log message” conflicts with existing accepted, started, episode and error events. File output and database deletion cannot share a transaction. An interruption after deletion can prevent the final log write.
- Why it matters: Counting every line with the ID rejects correct logging. A literal interpretation could prompt destructive rewriting of shared diagnostic files.
- Suggested change: Define cancellation as deletion of the series and dependent database results. Emit one cancellation-summary event on the normal successful path with an explicit counter snapshot, leaving historical logs subject to retention. Test the event type and fields, plus the absence of a success event on rollback. Limit episode properties to events emitted inside that episode's scope. Verify unrelated Host traffic and subsequent series do not inherit stale IDs.

**Decision: accepted.** Cancel deletes from the database only; the earlier log lines stay; the *cancelled* message is defined (requirements 9 and 13, AC-8, AC-21).

## SR-13 — minor — Deterministic map generation is not layout uniqueness

- Section: Requirements 1–2 and AC-1 through AC-3.
- Problem: Unique seeds do not imply distinct layouts. Every valid 2x1 generated map has the same layout. The expression mix(...) does not spell out arithmetic width, exact finalizer or signed conversion.
- Why it matters: A uniqueness check could make a valid series impossible. Long-term comparison depends on stable seed mapping.
- Suggested change: Say each episode independently generates its map from its own derived seed, allowing coincident layouts. Specify modulo-2^64 arithmetic, the SplitMix64 finalizer and signed reinterpretation. Include long.MinValue, long.MaxValue and episode 1,000,000 in a boundary check. Compare saved results by episode number rather than insertion order or series ID.

**Decision: accepted.** The arithmetic is written out, equal maps are allowed, boundary values are in AC-1 (calculated in JavaScript and in C#, equal), results are compared by number (AC-3).

## SR-14 — minor — Complete the HTTP contract

- Section: Requirement 11, AC-5, AC-9, AC-16 and AC-23.
- Problem: skip has no default or bounds. Newest-first has no tie-breaker. The optional resume body, malformed or missing IDs, and field names for binding failures are unclear. Database IDs shown as 1, 2, 3 may imply gapless allocation.
- Why it matters: Different controllers and UI clients can disagree about empty requests, errors and page ordering.
- Suggested change: Define skip as nonnegative with default zero, stable ordering by creation time plus ID, valid resume payloads and consistent ProblemDetails for malformed input. Clarify that generated IDs need not be consecutive. Test tied timestamps, invalid paging, an empty resume request and 503 responses for reads and mutations. Preserve exact signed 64-bit seeds through JSON round trips.

**Decision: accepted.** Defaults, order by id, optional body, malformed input, gaps in the ids and 64-bit seeds are in requirement 11, AC-16 and AC-23.

## SR-15 — minor — Benchmark and 0008 handoff

- Section: Requirements 5, 14–15, AC-25, AC-26 and the trial conclusions.
- Problem: AC-23 of 0004 excludes map generation and reports per-step work. It cannot alone predict production results per second. AC-25 leaves the memory metric and overlapping save-time calculation unspecified. Approved 0004 still anticipates events in 0007.
- Why it matters: The 50 MB comparison is sensitive to process warm-up and measurement boundaries. A future implementer could also infer that full step history or an event bus is needed now.
- Suggested change: Define comparable warmed runs, identical seed prefixes, process scope, memory sampling and the wall-time fraction with a write in flight. Separate steady-state diagnostics from peak memory and include a sparse resume case. Base the EF versus COPY decision on measured end-to-end throughput including generation. In active docs record that 0007 consumes the existing step stream without retaining it and 0008 owns recording and event delivery. Keep approved 0004 unchanged. For AC-26 verify existing migration history is preserved and a second run is a no-op.

**Decision: accepted.** AC-25 defines the measurement; the plan starts with EF Core and changes to `COPY` only on its numbers; the note on 0004 is in the constraints; AC-26 checks the migration history and a second run.
