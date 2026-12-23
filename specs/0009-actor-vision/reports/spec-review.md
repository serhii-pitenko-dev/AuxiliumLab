# Spec review: 0009-actor-vision

Reviewer: ChatGPT, carried by the user. Round 1, 2026-12-23. The findings are verbatim.

## SR-1 — major — §2, AC-1–3: occlusion and boundary cases

**Problem.** “Cells with an object that is not transparent … are visible themselves” conflicts with the hidden block `x` in the second diagram. The external algorithm is referenced without fixing how opaque cells on a shadow boundary are treated relative to the centre-distance cutoff. Symmetry and empty-map coverage alone cannot distinguish different corner and wall rules.

**Why it matters.** A port can reveal a hidden wall, include a wall outside the circle, or lose a valid diagonal sightline while passing the general properties in AC-2. This changes the input to a trained brain.

**Suggested change.** State that an opaque cell is revealed only if reached by the symmetric shadowcasting scan and its centre passes the inclusive radius test. Specify the reference boundary/tie rules in the spec or pin a reference revision and its expected masks. Add exact fixtures for two collinear blocks with the farther hidden, an opaque cell on and just outside the circle, and a free diagonal target between two opaque neighbours at radii 1 and 2. At radius 1 that target is unseen but the move remains legal under 0011. Rotate and reflect the corner fixture.

**Decision: accepted.** The sentence did contradict the picture. Requirement 2 now has the rule for opaque cells and the rounding of the reference. AC-1 has the proposed maps with their expected cells, calculated with the prototype and checked by hand.

## SR-2 — major — §3, AC-1, AC-3–4: limited observation contract

**Problem.** The current VisibleCells implements IReadOnlyList over the entire grid. Most tests concern which coordinates are enumerated. They do not prove that Count, indexed access and enumeration expose the same filtered snapshot. “Nothing else tells the brain what is there” also leaves the required previous step result from 0004 §8 in doubt when a blind move is blocked.

**Why it matters.** Filtering only the enumerator can leave hidden objects readable through the indexer. A retained observation could also expose the actor at its newer position. Suppressing the previous result would break the existing decision contract.

**Suggested change.** Require Count to equal the number of distinct visible cells and indices 0 through Count−1 to yield exactly the enumerated entries, with no hidden slots or duplicates. Preserve PreviousResult even when the target is unseen. Test a radius-0 blocked move and a later successful move. Read the original observation after both, checking positions, object contents, empty cells, indexed bounds and repeated reads. Use an exit occluded in one snapshot and visible in the next.

**Decision: accepted.** `VisibleCells` gives `Count` and the index over the whole grid today, so a filter only in the enumeration would leak. Requirement 3, AC-3 and AC-4, with the previous result.

## SR-3 — major — §§4, 9–10, AC-7: lazy calculation versus viewing

**Problem.** §4 permits calculation only when a brain reads cells. §§9–10 require it for playback even though Random never reads cells. Equal allocation per step cannot prove laziness. An eager scan using reusable storage could pass AC-7, and precomputing vision in ViewedEpisode.Append would escape an engine-only benchmark.

**Why it matters.** ViewedEpisode retains the steps of an entire episode. Computing and retaining a visibility list for each of up to 100,000 steps would charge even unviewed runs for playback and could dominate memory. The browser's 1,000-step limit does not bound Host storage.

**Suggested change.** Separate the observation and viewing triggers. With no cell reads and no viewing requests, require zero field-of-view scans, including during live capture and recording load. Allow calculation for requested states and returned steps without materializing the whole history. Add an instrumented test on a long episode: open it, request a late page of 100 steps and one state, and verify no visibility scans for the intervening prefix. Keep AC-7 as a separate measurement with a stated warm-up, step count and allocation scope.

**Decision: accepted (partly).** Taken: viewing is a second reason to calculate, only for the asked steps; nothing for a whole episode in memory (requirement 4, AC-7). Not taken: a counter of the calculations. It would be code of the product only for a test. AC-7 shows the same from outside: a calculation of 50 µs in a step of 0.12 µs cannot be overlooked, also when it reuses its memory.

## SR-4 — major — §§8–10, AC-9–10 and AC-13: radius lifetime in playback

**Problem.** RecordingKeeper currently constructs ViewedEpisode from the initial state and steps. Neither contains the radius. The draft identifies the owning series as the source but omits the requirement to retain that setting with the cached episode. Under 0005 §12 an already loaded recording must remain viewable during a database outage and be evicted on deletion, including deletion racing a load.

**Why it matters.** Looking up the radius on every page breaks offline viewing. Falling back to 5 silently changes migrated whole-map recordings. A late settings lookup could pair the wrong radius with the currently displayed episode.

**Suggested change.** Require the owning radius and recording to be loaded as one consistent cache entry, with the same expiry and deletion rules. Test two series with identical maps and different radii in alternating tabs, a warm-cache database outage, eviction and reload, and deletion during load. Check both state and step responses. A deleted entry must return the existing 404. A migrated recording must give explicit null visibility even when replayed offline from cache.

**Decision: accepted.** Verified in `RecordingKeeper`: it builds the episode from the initial state and the steps, without settings. Requirement 9, AC-16.

## SR-5 — major — §10, AC-10: endpoint-specific JSON contract

**Problem.** MapDto currently serves the viewing state endpoint, the map in StartSeriesDto and RecordingBodyDto.InitialState. The draft requires explicit `"visible": null` for unlimited viewing but no such member in the other maps. A single optional property with one global null-serialization policy cannot express both cases. “The map of a request” also leaves incoming client-supplied visibility unspecified.

**Why it matters.** Ordinary DTO round trips can make an omitted property and explicit null look identical. Existing recording exports could acquire a new field or clients could accidentally reuse a previous overlay.

**Suggested change.** Specify the wire shape for each endpoint, keeping the existing state fields at their current level. Use a distinct viewing-state response or equivalent serialization boundary. Test raw JSON for both live and recorded steps and states, including step 0. Require explicit null for −1, a singleton run for 0 and sorted, maximal, inclusive runs for finite radii, even if a finite radius covers the whole map. Assert absence from the complete recording and persisted ready map. Define how unsolicited request fields follow the existing input policy and ensure they never determine sight.

**Decision: accepted.** Verified: `MapDto` is used for the state, the request and the recording. Requirement 10: an answer type of its own for the state; unknown fields of a request are ignored today, so no new rule. AC-10 on the raw JSON.

## SR-6 — major — §§9–11, AC-10–11: step zero, reverse navigation and concurrent reads

**Problem.** Steps contain post-step visibility only. EpisodePlayer can move backward through its local window without a state request. At step 0 there is no corresponding step DTO. Reversing an object's movement cannot recover sight behind a wall. AC-10 checks the server's initial state but AC-11 starts with a step that already has visibility.

**Why it matters.** Stepping back from 1 to 0 can show the right actor position with the wrong tint. The same issue arises at the first cached step after eviction or when an old live read completes after a jump.

**Suggested change.** Require the map and its visibility to be displayed together for the same episode and step. Keep or fetch the initial mask and fetch a missing destination mask by state when needed. Test 0 → 1 → 0 across an occlusion change, reverse across the window boundary, a delayed response after a jump, and a live host several steps ahead of the player. Include stay, blocked, diagonal and terminal moves. Confirm that no previous visible area accumulates.

**Decision: accepted.** Verified in `EpisodePlayer`: a step back reverses the moves of the kept steps and reads nothing. Requirement 11 demands the pair of map and tint; how the first area is kept is for the plan. AC-11 with the proposed ways.

## SR-7 — major — §§1, 7–8, AC-5, AC-9 and AC-13: settings on copied maps and migration defaults

**Problem.** The draft does not distinguish saving a live run from starting a fresh series from a recording step. The former preserves the radius. The latter copies only the map under 0008 §7. The migration test also stops at backfill and does not check new inserts. A persistent database default of −1 or an ORM treating 0 as unset could override the requested value.

**Why it matters.** The same map could silently inherit a source series' vision, or a zero-radius actor could see the whole map after a database round trip. This also invalidates same-conditions comparisons.

**Suggested change.** Specify that a fresh JSON or startFrom series takes its own requested radius, default 5, regardless of source. Test starting from a radius-7 recording with omitted radius and explicit 0, then reload, resume and compare. Seed AC-13 after the 0011 deletion migration with a recorded series and a stopped series. Verify −1 on both, 5 on surviving presets, and 5 on newly created series with omitted radius. Ensure deleting Default before upgrade does not recreate it. Test explicit JSON null separately from omission and document its treatment.

**Decision: accepted.** Requirement 7 (own radius of a series from a ready map; `null` as omitted, like the other settings), requirement 8 (no default in the database), AC-9 and AC-13.

## SR-8 — minor — §2, AC-1–3 and AC-10: reproducible visibility oracles

**Problem.** AC-1 gives no actor coordinates, obstacles or expected cells for the corner and 100×1 cases. AC-2's “several radii” can include −1, for which the circle and occlusion assertions are false. Testing from every free cell through a scripted episode also includes starts on the exit or disconnected from it, rejected by 0004 §10. AC-10 refers to a hypothetical observation after termination.

**Why it matters.** Implementers can silently skip invalid starts or use the function under test to generate both expected and actual output.

**Suggested change.** Define fixed test seeds, sample sizes and finite radii for the geometry properties. Use a pure visibility test fixture for arbitrary origins and valid ready states for brain tests. For example, on a 100×1 grid with origin x=0, radius 5 and a block at x=3, expect exactly x=0…3. For an exit reached at (1,1) on an open 3×3 grid with radius 1, assert rows 0 and 2 contain x=1 and row 1 contains x=0…2 without asking the brain for another decision.

**Decision: accepted.** AC-2 tests the calculation alone with a fixed seed and only limited radii. AC-10 compares the last step with a map written by hand.

## SR-9 — minor — §§7, 11–12, AC-11–15: presentation and traceability

**Problem.** The tooltip rule does not say whether hiding the tint hides the visibility annotation. The acceptance criteria also omit initial switch state, the −1 form hint, the episode-start log field and the requested documentation changes.

**Why it matters.** Two players can disagree on what the switch controls. An operator cannot reconstruct which radius an episode used from a start log missing the setting.

**Suggested change.** Define the switch as controlling the tint only, state whether it resets when opening another episode, and test the tooltip with tint on, off and unlimited vision. Require the initial enabled state for finite radii, the whole-map hint on both forms and the effective numeric radius in a captured start log. Add a documentation checklist covering the three files in §12.

**Decision: accepted (partly).** Taken: the switch controls only the tint, is on again when a page is opened, the tooltip stays; the hint and the log line are tested (requirement 11, AC-9, AC-11, AC-12). Not taken: an own criterion for the documents. Requirement 12 lists them, and the reviewer checks the requirements.
