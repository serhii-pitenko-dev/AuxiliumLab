# Spec review: 0011-diagonal-movement

Reviewer: ChatGPT, carried by the user. Round 1, 2026-12-23. The findings are verbatim.

## SR-1 — major — Requirement 9, upgrade procedure and acceptance

**Problem.** The new program cannot identify old series. The instruction to cancel them gives no check that the database is empty before the new worker starts. Under 0007 a queued series can start automatically, and cancelling an interrupted series can release the queue. None of AC-1–12 checks the cutover.

**Why it matters.** A missed queued series can run under the new rules before the user opens the UI. A missed completed series can silently enter a same-conditions comparison.

**Suggested change.** Make deletion a documented, one-off upgrade gate. On the old build, prevent new submissions, stop all work, cancel every remaining series through the existing command and verify zero series and dependent results, recordings and saved series maps in each database being upgraded. Keep writers quiescent through shutdown. Do not start the new worker if the check fails. Rehearse on a disposable database containing completed, stopped, interrupted and queued series. Verify unrelated presets survive. Keep v1 compatibility fixtures outside this cleanup.

**Decision: accepted, solved in another way.** The gap is real: `SeriesWorker` starts queued series by itself. Instead of a manual procedure with checks, a migration deletes all series; results, recordings and ready maps go with them (foreign keys with cascade, verified in the mappings), presets stay. This is what the user asked for: delete all earlier results. Host does not check for pending migrations, so it could run an old series before the migration; the migration then deletes that one too, so nothing old can stay. Requirement 9, AC-15 with the proposed states.

## SR-2 — major — Requirement 7, AC-9 and AC-10, recording version boundaries

**Problem.** “Version 1 can still be read” leaves the action vocabulary of v1 implicit. The current RecordingFormat checks equality with a single version and shares one action table. Simply raising the version rejects v1. Accepting both versions with an expanded shared table also accepts a diagonal action in a v1 body. The all-actions test misses a writer that emits v1 whenever a new episode happens to contain no diagonal.

**Why it matters.** The version would cease to define which payloads are valid. A mislabeled recording could play or seed a series despite violating the old format.

**Suggested change.** Require every new recording to be v2, including cardinal-only episodes. Keep v1 restricted to the original five names and v2 to the nine specified names. Test a genuine pre-change v1 fixture, a v1 body containing `up-right`, an unknown action in v2 and an unsupported version. For invalid bodies check the 0008 §6 typed 500 and error log on both viewing and starting from a recording, with no new series created. Verify the independent ready-map codec still writes and reads v1.

**Decision: accepted.** `RecordingFormat.CheckVersion` compares with one version, as the finding says. Requirement 7 and AC-9: always version 2, own actions per version, the bad bodies. The typed error, the log line and *no series created* are requirements of spec 0008 with tests; they are not repeated here. The format of the ready map is unchanged, its tests exist.

## SR-3 — major — Requirements 5–7, AC-7–10, downstream use of shortest path

**Problem.** AC-7 stops at the episode distance. The distance also determines recording selection, later matching counts and the path figure (0008 §§1, 2, 4). AC-8 does not explicitly cover starting from a step of a recording, where a different actor position changes the distance.

**Why it matters.** The engine could return the correct distance while persisted results, filters or a resumed series use the original or four-direction distance. The filter can silently discard the recording needed to diagnose the discrepancy.

**Suggested change.** Use an open 3×3 ready map from (0,0) to (2,2). For a winning trace of right, up, up-right, assert stored distance 2, ratio 1.5, inclusion at an upper bound of 1.5 and exclusion at 1.49, both at capture and in the later matching count. Check the API figure. Start a new series at step 2 of that recording and verify its saved v1 ready map starts at (1,1) and its new distance is 1. Include a second case where reaching the exit requires crossing between two blocked side cells.

**Decision: accepted.** The code has one value for all uses (`EpisodeResult.ShortestPath`, column `shortest_path`), so the risk is small, but one example through all of them is cheap. AC-14 with the proposed numbers; the way between two blocks is in AC-7.

## SR-4 — major — Requirements 2 and 8, AC-11, trail geometry and journal coordinates

**Problem.** A line through both centres and an arrow ending at the actor's edge describe different endpoints for the visible final segment. A blocked move outside the grid has no target cell to mark. The blocked journal example gives no starting position. JournalTexts currently reports the actor's unchanged cell. The example alone cannot distinguish that convention from reporting the attempted destination.

**Why it matters.** Live and recorded playback can disagree, arrows can extend inside the actor and a border collision can disappear outside the SVG. With multiple actions in a turn, the actor may have moved again since the collision.

**Suggested change.** Define the centre-to-centre vector as the direction. End the last visible arrow at its intersection with the actor circle. Anchor the red mark at the attempted corner of the source cell of that step, perpendicular to the vector and visible at grid boundaries. State that “blocked at” reports the unchanged source position. Test each direction against a block and the boundary, including movement followed by a block and a later move in one turn. Check the same geometry after seeking and stepping back, with Y inverted only by the map.

**Decision: accepted (partly).** Taken: the tip touches the circle of the actor (today's `TrailDrawing.GetTip` would end too early on a diagonal, because it does not normalize the direction), the mark is in the actor's own cell, *blocked at* names the unchanged cell, a blocked step followed by a move. Not taken: the same geometry after a jump and a step back. Spec 0005, requirement 11, already demands it for every step, and this feature does not touch how a step is reached.

## SR-5 — major — Requirements 4–6, AC-6 and AC-7, generation invariant

**Problem.** The list of old maps is unspecified. Matching selected maps and independently checking eight-way distance does not establish that generated maps still have a four-way solution. MapGenerator, EpisodeSetupValidator and World share PathSearch, so an accidental switch to eight directions at all call sites can pass both tests on easy fixtures.

**Why it matters.** The change could alter the benchmark population even if every generated episode remains solvable.

**Suggested change.** Capture immutable pre-change fixtures before editing the search. Include a seed where a candidate block would leave only a diagonal route and was therefore skipped, a narrow grid and a high block share. Pin settings, seeds and expected objects by id, kind and position. Independently assert four-way reachability over a deterministic generated sample. Separately accept the diagonal-only layout as a ready map and assert eight-way distance. Preserve all other invalid-state checks in 0004 §10.

**Decision: accepted.** One shared `PathSearch` is the main risk of the feature. AC-6: maps stored before the change, with the three proposed kinds, and a search with four directions over many seeds. Requirement 6 names the other checks of a ready map.

## SR-6 — minor — Requirements 2–3, AC-1–4 and AC-9, turn accounting

**Problem.** AC-2 checks position and changes but not consumption of a blocked step. AC-4 can pass at speed 1 even if the engine would continue after a mid-turn exit. “All nine actions, moved and blocked” could also be read as requiring stay to move or block.

**Why it matters.** A wrong turn boundary changes the number of brain calls, statistics and playback even when final positions are correct.

**Suggested change.** With speed 2, script a blocked diagonal, a legal move and then a diagonal exit as the first step of turn 2. Assert three decisions, three steps, one blocked step, two turns and no fourth decision. Verify the recorded step deltas reconstruct each state. In AC-9 require moved and blocked examples for the eight moves and only stayed for stay, including early turn termination.

**Decision: accepted.** AC-2 (one step used), AC-4 (the proposed script), AC-9 (*stay* apart from the eight moves).

## SR-7 — minor — Requirement 3, AC-5 and AC-12, reproducibility

**Problem.** A different action set does not guarantee a different episode for every seed. Frequency bands alone cannot detect a deterministic cycle or a brain that rerolls blocked choices. AC-5 names no seed or actor stream and AC-12 gives no series seed or treatment of failed episodes. The approved success rate excludes failed episodes.

**Why it matters.** A biased or broken implementation can pass an aggregate check, and reviewers cannot reproduce a marginal result.

**Suggested change.** Say seeded trajectories may change across versions. Pin the PCG32 seed, actor id, bounded-nine mapping and a short expected action sequence. Repeat with different obstacle observations and require the same choices, including blocked targets. Pin the one-off series seed and settings, require 10,000 won plus lost and zero failed, and record the measured rate. Keep the JavaScript estimate separate from the deterministic regression checks.

**Decision: accepted (partly).** Taken: *can give another episode*, a stored reference episode, the series seed and no failed episode in AC-12. Not taken: a new test with other obstacles. `RandomBrainDoesNotLookAtTheMap` in `DecisionServiceTests` already gives the brain another map and a blocked step and expects the same actions; it stays.
