# Spec review: 0005-ui

Reviewer: ChatGPT, carried by the user. Round 1, 2026-12-23, on the draft of commit 12d13c2. The findings are verbatim.

Reviewed the supplied draft against the local repository at 12d13c2, including the approved series and recording contracts and existing DTOs. This is a specification review. I did not repeat the browser trials or run implementation tests.

## SR-1 — blocker — A retry can replace a different live run

**Sections** 4, 6–7, 21, AC-4, AC-7. A starts with an empty seed, completes in milliseconds and loses its response. A retry generates a different episode. Worse, another tab can start and finish B in between, and A's retry then destroys B. A 409 followed by current also cannot prove that the displayed episode belongs to A.

**Change** Give each user start a stable operation ID and an expected current run ID (including none). Atomically replay the same result for a retained operation, refuse a stale replacement and distinguish “showing another run” from confirmation. Keep short-lived operation metadata through the bounded retry window even after replacement, without retaining old episodes. Prevent replay across Host restarts with a Host generation or require explicit reconciliation. Test all three interleavings with controlled responses.

**Decision: accepted (partly).** Right: an automatic repeat can replace an episode, also one of another tab. Taken: the UI never repeats a live start by itself; after a lost answer it reads `current` and shows what is there. Not taken: operation ids, expected run ids and a memory of replaced starts. A live run is not saved and costs milliseconds; without the repeat there is nothing left to protect. Requirements 4 and 7, AC-7.

## SR-2 — blocker — Save can report an unrelated series

**Sections** 9, 18, AC-11, AC-26. A public live ID doubles as an unrestricted series request key. A direct API start using that ID first makes Save return 200 for a different configuration because bodies are deliberately ignored. The owner sees a false success.

**Change** Scope uniqueness by server-assigned operation kind and key. Keep the public start and internal live-save namespaces separate. Capture the completed live ID, seed and settings atomically before queueing. Concurrent saves must return one series. Test a public key equal to the live ID, simultaneous saves, replacement during save and cancellation followed by a new save. Specify whether the last case creates a new series as implied by §18.

**Decision: accepted.** Internal keys have a prefix that a header value cannot have (only letters, digits and hyphens are allowed there). Settings and seed are taken when the save begins; a save after the series was cancelled creates a new one. Requirements 9 and 18, AC-11, AC-26.

## SR-3 — major — Stop, completion and expiry have no ordering rule

**Sections** 6–8, 12, AC-7–12. A stop can race the final step. If Host publishes Stopped before the runner exits, a replacement can start while the old worker is still writing. A long run without reads could expire immediately upon completion. During initialization a valid Running run can lack step zero.

**Change** Serialize admission and terminal transitions. Publish complete immutable step prefixes with consistent totals. Stop wins only before terminal publication and returns 204 after writes cease, otherwise 409. Bind callbacks to the original run. Start retention at the later of termination and last successful read, define qualifying reads, and recheck identity and deadline at eviction. Distinguish initializing, unavailable step and gone by code. Test simultaneous starts, stop versus completion, a read at expiry and setup still in progress.

**Decision: accepted.** One order of start, stop and end; stop answers when the episode has ended, and 409 when its last step was already applied (as in specs 0004 and 0007); the 10 minutes count from the end or the last read, whichever is later; own codes for *not played yet* and *gone*. Requirements 6, 7 and 12, AC-8, AC-12.

## SR-4 — major — A late cache fill can resurrect deleted data

**Sections** 12–13, 21, AC-15, AC-24. A load reads recording A, deletion commits and evicts it, then the pending load publishes A again. A slow A can also evict a newer B. Two open tabs can alternate A/B indefinitely, contradicting an unconditional “read once”. A cache hit during database loss conflicts with §21 unless an availability policy is explicit.

**Change** Key by series and episode, coalesce concurrent misses, invalidate pending fills as well as cached entries on committed bulk deletion and cancellation. Reject obsolete publications. Specify that once means per continuous residency. Define a cache-hit outage policy and revalidate after uncertain deletion before serving data. Test delayed fills with barriers, A/B/A, both deletion paths and database loss. Clarify “alone” as deletion of the series' recordings without deleting results, consistent with 0008 §8. No individual delete endpoint is listed.

**Decision: accepted.** A load that was under way during a deletion is not kept; two tabs with different recordings read again; a recording in memory can be viewed without a database; after a deletion with an unknown outcome it is dropped and read again. Requirement 12, AC-15.

## SR-5 — major — The retry policy can create unbounded command traffic

**Sections** 3–4, 14, AC-2–4, AC-25–26. “Like a read” includes five-second polling forever, whereas AC-4 prohibits any repeat. One unavailable row could block every later row. A timeout is both 10 and 60 seconds under plausible readings. DatabaseNotReady on a later attempt does not prove that an earlier timed-out attempt failed.

**Change** Specify one command deadline and at most three retries for the two protected starts only. Never include POST in continuing polling. Handle connection refusal, lost response and timeout explicitly. Preserve uncertainty across attempts, show it until reconciled, then continue the batch. Scope AC-4 to ordinary commands. Test exact timings, attempt counts, permanent outage and a lost committed response followed by 503. Say “reloaded” only after successful refresh.

**Decision: accepted (partly).** Taken: at most three repeats, only for the start of a series; an attempt whose outcome is unknown stays unknown when a later one gets `DatabaseNotReady`; AC-4 is about the other commands. Not taken: going on with the batch after an unconfirmed row. When Host does not answer, the next rows would only wait as well, and the order of the queue would change. *Run* stops there. Requirements 4 and 14, AC-4, AC-25.

## SR-6 — major — An unresolved row can silently become a second start

**Sections** 14, 18, AC-25–26. Row 1 commits but all replies are lost. Editing the shared filter to correct row 2 changes row 1's key. Run now submits a second series. Concurrent clicks, duplication and navigation during submission also lack ownership rules. Cancellation removes the key, so retry after cancellation can recreate work.

**Change** Freeze each submitted payload and key, serialize Run, give duplicates fresh keys, and preserve locked rows' actual submitted values. Retry unknown rows only with their original snapshot. Require an explicit decision before abandoning an unknown attempt or creating a replacement. Define the reload boundary and warn before discarding unresolved attempts. Document that deduplication ends at cancellation or retain a short-lived cancellation marker if automatic recreation is unacceptable. Add these cases to AC-25.

**Decision: accepted (partly).** Taken: an unconfirmed row is locked with what it sent and its key; the user tries it again or removes it; a duplicate gets its own key; one *Run* at a time; a warning before leaving the page. Not taken: a marker for cancelled series. The key protects the start only; that it ends with the series is now stated. Requirements 14 and 18, AC-25.

## SR-7 — major — Seek and eviction invalidate the receive cursor

**Sections** 11–12, AC-16–19. After receiving 1–200, seek to 550 while a previous fetch is pending, then step back past retained history. A global last-received cursor leaves gaps. An empty response requires repeating the same from value, contrary to a literal AC-19. Waiting only while Running can strand the final steps if completion arrives before the last fetch.

**Change** Track episode identity, seek generation, shown index and contiguous buffered range separately. Ignore stale responses, reset the forward cursor on seek, refetch evicted history, and rebuild the turn only through the shown step. Keep journal ranges independent. Drain through the final published total even after termination. Restrict duplicate prevention to outstanding identical requests and buffered steps within one forward traversal. Test stale responses, reverse travel across eviction, empty then terminal data, step zero and a terminal line only at the end.

**Decision: accepted.** Answers for a place the player has left are dropped, steps that are gone from the browser are read again, playing goes on until all steps of an ended live run are shown. Requirement 12, AC-17, AC-19.

## SR-8 — major — Page polling and player reads have incompatible schedules

**Sections** 3–4, 7, 12, 17, AC-2, AC-19. A five-second page loop cannot also schedule half-second empty-buffer retries under a literal single schedule. A long figures read can block immediate command refresh. A read started during a command can return old state even though it began after the command started.

**Change** Separate periodic metadata refresh from on-demand state, playback and journal requests. Define serialization per resource, coalesce refreshes and invalidate old reads at command completion. Cancel timers and disregard late callbacks on navigation. Do not retry deliberate cancellation. Test blocked reads, command overlap and navigation with a controlled clock. Preserve the live-run heartbeat while playback is paused.

**Decision: accepted.** Polling is for the lists, states and figures; the player reads on its own. Dropped is every polled answer whose read began before the command answered. Requirement 3, AC-2.

## SR-9 — major — A failed figures refresh can leave stale values indefinitely

**Sections** 17, AC-32. The list advances from 99 to 100 and the figures call fails. If the last list read becomes the comparison baseline, the completed series never changes again. A selected series deleted on another page can also keep comparison returning 404.

**Change** Associate cached figures with the counters of the last successfully populated snapshot per ID. Retry missing or stale entries even when list counters stop moving. Refresh row state independently. Bound 404 reconciliation, identify missing selections and let the user remove them. Test failure on the final update, cancellation between requests and off-page cancellation.

**Decision: accepted.** Figures are compared with the counters they came with, so a failed read is made up for; ticked series that no longer exist are taken out and named. Requirement 17, AC-32.

## SR-10 — major — Recording limits and repeatability contradict 0008

**Sections** 14, 20, AC-25, AC-28. Approved 0008 §4 defines maximum recordings as 1–1,000 with default 100. “Empty means no limit” cannot apply to that field. Under 0008's recording allocation rule, two equal multithreaded series can retain different matching episodes when the cap binds. Timing figures also vary.

**Change** Apply open bounds only to optional range endpoints. Resolve an empty maximum to 100 or require a value. Promise identical generated maps and deterministic per-episode outcomes under identical inputs, excluding timing and the retained subset. Test blank, 0, 1, 1,000 and 1,001.

**Decision: accepted.** An empty maximum is 100; equal rows give equal results of the episodes, but not always the same recordings. Requirement 14, AC-25.

## SR-11 — major — Preset limits are unsafe under concurrent writes

**Sections** 15, 21–22, AC-27, AC-36. At 99 presets two independent inserts can both pass. Two tabs deleting different presets at count two can leave none. Case-insensitive uniqueness also needs consistent comparison across the validator and database.

**Change** Enforce normalized uniqueness in the database and serialize count-changing operations in one transaction. Map conflicts to the defined 409 codes. Test simultaneous inserts, deletes and case variants. Verify migration with existing unkeyed series, multiple future unkeyed starts and preserved recordings. Default is deletable under the current wording, so specify initial selection after its deletion.

**Decision: accepted.** Uniqueness by the database, count and change in one transaction, the start of the forms without *Default*. Requirement 15, AC-27, AC-36.

## SR-12 — major — Database and worker requirements need an endpoint matrix

**Sections** 6, 9, 15, 21, AC-10–11, AC-28–29. Approved 0007 §9 gates series commands during worker startup. Save creates a series but the table mentions only database availability. A readable database with a worker still initializing differs from an offline database. A cached recording and an unavailable presets request can also produce conflicting page-wide availability signals.

**Change** Explicitly apply the normal series readiness gate to Save and keyed starts. Keep live start, stop, reads and options independent. Define preset fallback without blocking live controls and scope warnings to failing resources. Test Host with no database and separately with a reachable database and a held worker. Verify Save creates nothing on pre-transaction refusal and remains retryable.

**Decision: accepted.** What needs the database and what also needs the worker is listed under the table; the presets do not hold back a live run. Requirement 21, AC-11.

## SR-13 — minor — The paging transition needs explicit compatibility coverage

**Sections** 19, 21, AC-30. Existing RecordingListDto.Recordings is a count and Page is the collection. SeriesDto.Recordings is a separate count used by the card. Renaming every occurrence breaks the card. Static list tests do not establish that total and items share a snapshot during cancellation.

**Change** Specify the wire mapping Page → items, Recordings → total only on the list envelope. Preserve SeriesDto.Recordings and maximum/matching including nulls. Update affected consumers and contract tests. Test simultaneous deletion and a transition to zero items, with no request for a negative page.

**Decision: accepted.** Only the list of recordings changes its names; `recordings` of a series stays. Requirement 19, AC-30.

## SR-14 — minor — The memory requirement has no observable pass condition

**Sections** 11–12, AC-22, constraints. A short episode fits in one response. “Never holds a whole episode” is impossible literally there. A virtualized list can still retain every fetched page while passing the timing exercise.

**Change** Define bounded playback and journal caches independent of total length. Instrument retained ranges in a deterministic test across repeated seeks and full scrolling. Keep browser timings informational. Distinguish serialized bytes from managed memory and include simultaneous live and recording residency in the observation.

**Decision: accepted.** At most 1,000 steps for the player and 1,000 lines for the journal, tested; AC-22 stays informational. Requirement 12, AC-17, AC-22.

## Recommendation

Revise before approval. Resolve SR-1 and SR-2 first because they determine public operation identity and storage. The remaining major findings need explicit outcomes and tests before implementation.
