# Spec review: 0008-results

Reviewer: ChatGPT, carried by the user. Round 1, 2026-12-21. The findings are verbatim.

Static review of the matching draft on main at a2c4e18. Approved 0004 and 0007 were used only as dependency contracts. No runtime or database measurements were repeated.

## SR-1 — major — Recording quota after deletion

- Section: Requirements 4, 5, 8 and 9. AC-7, AC-8, AC-10 and AC-17.
- Problem: The maximum is described as applying across all runs and never being exceeded, but explicit deletion permits recording up to the maximum again. AC-10 can be read as requiring a replacement recording for a previously deleted result. Approved 0007 runs only missing episode numbers.
- Why it matters: A lifetime counter can prevent new recordings after deletion. Reconstructing deleted recordings would violate both the stated scope and resume behavior.
- Suggested change: Define the cap on currently retained recordings plus outstanding reservations. Stop, interruption and resume preserve committed usage. Successful explicit deletion releases all slots without backfilling previously saved episodes. The match count still covers all eligible saved results. Test a cap of two, stop after two matches with work left, delete, restart and resume. Expect two new recordings at most, none for the deleted numbers and a cumulative match count above two.

**Decision: accepted.** The maximum is for the recordings the series has now, saved or waiting; a deletion frees the places and nothing is recorded again for saved episodes. Requirements 5 and 8, AC-17 (the proposed test with a maximum of 2).

## SR-2 — major — Admission order and ambiguous database commits

- Section: Requirement 5, AC-6, AC-8 and AC-10. See 0007 requirements 5–7.
- Problem: “First to finish” has no observable ordering point when workers concurrently finish, serialize and enqueue. With four of five slots committed, a fifth recording in an unacknowledged save and more matches arriving, counting database rows alone admits too many. AC-10 checks only after recovery, which can hide a non-atomic first attempt.
- Why it matters: A delayed writer or lost commit acknowledgement can overfill the cap, waste the final slot or change which completed episode gets recorded.
- Suggested change: Define one ordered acceptance point for finished results, allow either ordering of simultaneous completions and reserve slots there. Include queued and in-flight reservations. Reconcile from committed rows before resumed work. In a gated test inspect the database before retry, covering rollback and commit followed by a lost acknowledgement. Assert the exact selected numbers for a controlled non-numeric completion order. Unmatched and over-cap results must still persist without recordings.

**Decision: accepted.** A place is taken when a result joins the results that wait to be saved, one after another; dropped results free their places, and the saved recordings are counted before a series runs on. Requirement 5, AC-8 (order 4, 2, 5, 1, 3), AC-10 (checked before a resume; a save reported as lost).

## SR-3 — major — The 16 MB trigger is not a memory bound

- Section: Requirement 5, AC-11, AC-19 and AC-20.
- Problem: The trigger counts waiting JSON only. Twelve active episodes of the draft's longest measured size represent roughly 132–144 MB of serialized payload before counting queued data, step objects and serialization copies. Several episodes can finish after dispatch stops. A 15 MB queue plus a 12 MB record also crosses the threshold in a single addition.
- Why it matters: Implementations may disagree on whether to split, reject, block or admit a large recording. Waiting for all workers to drain before freeing a buffer can stall shutdown. A filter matching nothing can still incur peak buffering until outcomes are known.
- Suggested change: Keep the agreed threshold. Define its unit and measurement point, such as UTF-8 bytes before database compression, plus whether one indivisible record may cross it. State the maximum overshoot from already-running producers, how the writer continues draining and how reservations affect active buffers. Apply both 0007 triggers and the byte trigger, whichever comes first. Test a held writer, multiple simultaneous crossings, a single oversized item, quota exhaustion and stop during backpressure. Record peak memory with concurrent long episodes as well as default ones.

**Decision: accepted (partly).** Taken: the unit (UTF-8 JSON before compression), whichever trigger comes first, no splitting or refusing, at most one more recording per thread, stop during the pause, the peak memory with the longest episodes (requirement 5, AC-11, AC-19). Not taken: places reserved by running episodes. It is not known before the end whether an episode matches, so a reservation would hold back places for episodes that never use them.

## SR-4 — major — Comparison semantics are not fully observable

- Section: Requirements 3, 7, 9 and 11. AC-5 and AC-16.
- Problem: The comparison must detect equal ready maps, yet the API returns only provenance and requirement 11 mentions sums and medians. Two different recordings or a JSON input and a recording can represent the same map. Different seeds are intentionally allowed for equal ready maps. A generated map and a supplied map could also happen to share the same layout.
- Why it matters: Comparing source IDs, serialized JSON or seeds alone gives wrong answers. The flag also risks being interpreted as equality of the actual completed samples rather than the configured experiment.
- Suggested change: Define one boolean for the whole requested set, including a single series. Compare effective episode settings excluding brain, thread count and recording policy. For generated sources use the agreed seed rule. For ready sources use 0004 structural equality by size, object ID, kind and position independent of array order, unless the owner explicitly wants ID-insensitive geometry. Specify mixed generated/ready behavior. Expose the necessary comparison data through Simulation.Contracts. Test equal maps from different sources after source deletion, reordered objects, changed IDs, mixed modes and three series where only the third differs. Use fixtures for the brain-only case because 0004 ships only Random.

**Decision: accepted.** One value for the whole request; ready maps are equal by size, id, kind and position (ids count: the actor's id also selects the random numbers of its brain, spec 0004); generated and ready are never the same; threads and recording settings are not compared. Requirement 3, AC-5.

## SR-5 — major — Snapshot consistency and aggregate contract

- Section: Requirements 2, 9 and 11. AC-2 through AC-4.
- Problem: A held-back series with no concurrent commits does not test “same moment”. Counters, state, medians and sums read separately can straddle a batch commit or deletion. Also, sums and medians alone cannot supply extrema, outcome counts or the mean of per-episode ratios.
- Why it matters: A single response can report a win count incompatible with its median. Dividing total steps by total shortest distance computes a different statistic.
- Suggested change: Require a consistent per-series read across metadata, counters and aggregates. Permit one query or an equivalent consistent snapshot. Define sufficient aggregate inputs, including eligible path count and sum of per-win ratios. Gate a commit during the read and accept only a complete before or after snapshot. Include wins of 2/1 and 10/10 steps/distance. The required path figure is 1.5, not 12/11. Do not require a cross-series global snapshot unless intended.

**Decision: accepted.** One moment per series for state, counters and figures, none across series; the contract offers everything the figures need; the path figure is the mean of the ratios. Requirements 2 and 12, AC-2, AC-4.

## SR-6 — major — Numeric boundaries and empty results

- Section: Requirements 2 and 4, AC-2, AC-3, AC-7 and AC-18.
- Problem: A million episodes at 100,000 steps can total 100 billion steps. Integer division, narrow intermediate sums and independently rounded filter values can corrupt results. “Empty” does not specify the JSON shape or distinguish a zero count from an undefined rate.
- Why it matters: A valid ratio of 3/2 could be truncated to 1 or displayed as eligible while the record is excluded. Historical wins may have no shortest-path denominator.
- Suggested change: Require totals safe for the maximum inputs, fractional arithmetic, defined filter precision and comparison before presentation rounding. Specify zero for counts and JSON null for undefined derived figures. Test all wins missing distances, a fractional median, an exact fractional boundary, an aggregate exceeding 32-bit range and a fixture distinguishing weighted blocked share from the mean of episode percentages.

**Decision: accepted.** `null` for figures without episodes and 0 for counts, no overflow, unrounded values, an exact comparison and at most 2 decimals in the filter. Requirements 2 and 4, AC-2, AC-3, AC-7.

## SR-7 — major — Ready-source wire contract and validation

- Section: Requirements 6, 7 and 9. AC-13 through AC-15 and AC-18.
- Problem: The request table names three sources without defining how POST distinguishes them, omitted fields from explicit defaults, or a missing step from step zero. The illustrative JSON has no exit and starts at step 7, so it cannot be used as the valid round-trip fixture.
- Why it matters: Binding defaults before validation can reject all ready maps or silently accept forbidden fields. A missing step can unintentionally select the initial state.
- Suggested change: Provide compact valid request examples for each mode and identify partial illustrations as excerpts. Validate field presence before applying generated defaults. Specify omitted versus null recording, explicit zero block share, incomplete references, negative versus out-of-range steps and the applicable 400/404 distinction. Test an explicit default width, height or zero share with a ready source, and verify that no invalid request creates a series.

**Decision: accepted.** The example was indeed not a valid map (no exit, starts at step 7). It is complete now, the three requests are shown, the presence of a field is checked before defaults, a missing step is an error. Requirements 4, 6 and 7, AC-14.

## SR-8 — major — Starting from a recording during deletion

- Section: Requirements 7–9, AC-16 and AC-17.
- Problem: The draft covers deletion after a successful start but not a source deletion between reading the recording and durably accepting the new series. Deleting recordings also races a queued or resumed series entering Running.
- Why it matters: A dangling source reference can leave a newly accepted series unable to start after restart. A stale non-running check can delete records from an active run or invalidate quota accounting.
- Suggested change: Require durable acceptance of a self-contained snapshot and provenance together. For concurrent source deletion allow either a complete independent child or a 404 with no child. Serialize delete-all with the worker claim so deletion wins before dispatch or returns 409. Test both races with gates, including an Interrupted series, rollback on failed deletion and no success log on rollback.

**Decision: accepted.** The start saves the series with its copy of the map in one transaction; the deletion of recordings is one of the commands that spec 0007 runs one after another with the worker's choice. Requirements 7 and 8, AC-16, AC-17.

## SR-9 — major — Versioned ready maps lack a reader and failure policy

- Section: Requirements 6–7, AC-12, AC-15 and AC-16.
- Problem: Compatibility and error handling cover recordings only. A copied ready map has its own persisted version and can outlive its source. Its behavior on a future reader, unsupported version or damaged body is unspecified. The recording fixture also needs an example of a semantically invalid but syntactically valid jsonb value.
- Why it matters: A bad queued map can repeatedly prevent unrelated work from starting. Returning 400 for corrupt persisted data incorrectly attributes the fault to the caller.
- Suggested change: Define compatibility for both persisted formats. For unreadable stored recordings cover detail GET and POST-from-step, with a stable server error code and no child created. For an unreadable stored ready map define a series-local failure and continued queue processing consistent with 0007. Test a missing required field or broken step sequence, plus an unsupported version. Verify other recordings remain listable, readable and deletable.

**Decision: accepted.** The rule for versions also holds for the kept map; an unreadable recording is an error of the server also when a series starts from it; an unreadable kept map makes only its series `Failed`. Requirements 6 and 7, AC-12.

## SR-10 — major — Existing series need explicit upgrade defaults

- Section: Requirements 1–5, 7 and 9. AC-21.
- Problem: AC-21 preserves old result rows and missing shortest paths but does not check existing series metadata or resumed work. A partially completed 0007 series can have old results without distances and new results with distances.
- Why it matters: Migrating a missing recording policy to an empty enabled policy would silently start recording. Missing source metadata could break queued work or alter map generation.
- Suggested change: Map legacy series to generated source and recording disabled. Preserve settings, seeds, IDs, queue order and lifecycle semantics. Upgrade a partially complete stopped series, resume it and assert that only missing episodes execute, older distances remain absent, new ones are populated and only eligible wins contribute to the path figure. Verify no recordings are created and the second migration run is a no-op.

**Decision: accepted.** New requirement 10 and AC-22.

## SR-11 — minor — Recording list, error and logging coverage

- Section: Requirements 9–10, AC-7, AC-12, AC-17 and AC-18.
- Problem: No criterion verifies recording page boundaries, ordering, metadata-only responses, missing resources, or the prescribed logging fields. For disabled recording the maximum and match count are undefined. The detail endpoint's “same values” may include series-wide data unintentionally.
- Why it matters: Paging could load large bodies or omit matching results above the cap. A client cannot reliably distinguish disabled recording from enabled recording with zero matches.
- Suggested change: Define the disabled response and detail fields. Check sparse episode numbers over two pages, invalid paging, unknown series and missing recording, totals after deletion and absence of bodies from lists. Assert the acceptance and deletion event properties, the zero-row deletion policy and no per-recording events above Debug during successful processing. Keep the explicit corruption Error exception.

**Decision: accepted.** Requirement 9 (values of a series that does not record), AC-18 (pages, no bodies, missing ones), AC-23 (log messages).

## SR-12 — minor — Repeatable performance gates and regression coverage

- Section: AC-19 through AC-21, constraints and 0007 AC-25.
- Problem: AC-19 assumes 12 logical processors while 0007 caps explicit requests. A five-percent comparison against a historical run is sensitive to database state and run variance. AC-20 does not define whether the two seconds cover SQL or the API. The unchanged 0004 reference episode is listed only in constraints.
- Why it matters: A supported machine can fail at request validation. A fast SQL measurement can hide slow API materialization. A shortest-path change could accidentally alter generation or consume RNG draws.
- Suggested change: Match effective parallelism, fixed seed, warm-up, data reset and build configuration across both versions. Use repeated paired timings and a declared statistic. Measure the complete statistics endpoint for a defined million-result fixture with sufficient wins for medians. For the long recording verify returned step count and reconstructed final state. Make the 0004 golden comparison explicit, allowing only the added distance field.

**Decision: accepted.** Both builds run in turn, three times each, with the threads that the computer has; the 2 seconds are for the whole answer of the API; the reference episode is in AC-1. AC-1, AC-19, AC-20.
