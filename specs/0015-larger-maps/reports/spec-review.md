# Spec review: 0015-larger-maps

Reviewer: ChatGPT in the Codex review session (gpt-6.3-astra, effort high, from its session record; it named itself GPT-6). Round 1, 2026-12-25. The findings are verbatim.

## Summary of the reviewer

**Summary** — The Python trainer declares an input ceiling below the new width value. Explicit stage defaults, delayed proposal responses and migration of waiting jobs need precise acceptance cases. The revised 0014 draft still conflicts with free stage order, the proposal defaults and the early-stop rule. These are findings from the supplied drafts and static repository inspection. The performance estimates below are unverified.

## SR-1 — major — §3, AC-3/12 — The trainer excludes legal inputs

**Problem.** `Decision/Domain/ModelInput.cs` is only one end of the change. `ml/trainer/games.py:32` declares a Gymnasium Box from 0 to 1 for every coordinate. Widths 101–150 produce 1.01–1.5 in the width slot. The conversion in `_to_inputs` checks length and reshapes floats. I found no clipping there, so a successful real training alone would not demonstrate a valid observation space.

**Impact.** A legal observation falls outside the trainer's declared contract. AC-3 can pass in Host while a range check in the trainer fails or a later normalization silently changes play.

**Change.** Include the trainer in scope. Keep input v1, the divisor 100 and the existing order. Require the declared space to contain every valid input and the actual value to reach the policy unchanged. Check widths 100, 101 and 150 in first, ordinary and terminal inputs, and compare Python and exported ONNX outputs for an input with width 1.5. Carry this invariant into 0014 §13 for both sides.

**Decision: accepted.** Checked: `ml/trainer/games.py` declares 0 to 1. Requirement 3, AC-13; 0014 requirement 13.

## SR-2 — major — §§4, 6–8, AC-5/6 — An explicit partial row has no defined defaults

**Problem.** Today only `side` is required in `StartTrainingStageDto`. `TrainingMapping.ToSettings` defaults episodes and turns, and `StartTrainingDtoValidator.CheckStagesTogether` independently checks omitted turns. §6 defines a proposal and §8 defines an omitted list. Neither states what happens to `{"actorSpeed":10,"stages":[{"width":150,"height":10}]}`. Straight multiplication gives 3,000 turns, while the capped proposal gives 2,000. The former violates the limit.

**Impact.** A preview can be valid while the equivalent submitted row is rejected or silently changed. An invalid speed of zero can reach division before validation. Defaults also currently exist in Simulation's `Training.Create`, so “only in Host” needs a clear owner.

**Change.** Require both dimensions on each explicit row. Preserve optional episodes and turns by applying the same single-row defaults and cap as the proposal, without expanding an explicit row into a curriculum. Reject an explicitly excessive value. Specify omitted versus null lists, null elements, missing query fields and zero-based error paths. Validate dimensions and speed before arithmetic, even with the trainer offline. Use one server-side calculation for proposal, validation and materialization. Check the example, explicit 2,001 turns, malformed requests, and removal or redefinition of `defaultTurnsPerSide` in options.

**Decision: accepted.** Requirement 8: size required, episodes and turns with the defaults of the proposal, one calculation on the server. AC-6.

## SR-3 — major — §§8, 10, AC-9 — A late proposal can erase edits

**Problem.** The form now depends on a GET both at initialization and when replacing the whole table. There is no rule for overlapping requests, edits during a request, an invalid proposal, or a request that fails. A response for 150×100 can arrive after a later 20×20 proposal or after the user has copied and edited a row.

**Impact.** Users can lose a custom curriculum or submit an unintended one. The existing `TrainingForm` also freezes an unconfirmed start and retries its original payload with the original key.

**Change.** Define when replacement commits. For example, accept only the latest successful response for an unchanged form revision, or lock conflicting actions while loading. Preserve rows on failure, provide an initial-load retry and prevent submission of an uninitialized list. Keep proposal-only inputs out of Start validation once a valid list exists. Test reversed responses, edits or a speed change while waiting, 400 and connection loss, and exact retry of an unconfirmed POST without recomputing rows.

**Decision: accepted.** Requirement 10: locked while a proposal is read, rows stay on an error. AC-9.

## SR-4 — major — §§4, 8, 10–11, AC-7/9/10 — Duplicate rows invalidate the existing error mapping

**Problem.** `TrainingForm.GetStageRefusal` computes an index from the side. Equal sizes, arbitrary order and insertions break that relationship. Even switching to the current index can move a server error to the wrong row after removal. AC-9 checks a copy and an error separately.

**Impact.** Two identical stages can share edits or display each other's validation failures. The submitted order and the displayed stage number can diverge.

**Change.** Treat a copy as independent. Map zero-based errors to the submitted row snapshot and invalidate stale messages on replacement, removal or correction. Persist one-based ordinals as today. Test two identical rectangles, edit only the second, reject only the second, remove the first, and verify field values, numbering, errors and submitted order. Include per-row episode overrides followed by a global edit and another override, as intended in 0010 W-7.

**Decision: accepted.** Requirement 10: a copy is a row of its own, errors stay with the row that was sent. AC-9.

## SR-5 — major — §§5, 10, AC-8/9 — Proposal dimensions and the name can disagree

**Problem.** §10 calls the proposal inputs the “largest map”, while §5 derives the name from the first maximum-area row. A user can change the inputs to 150×100 without proposing, leave a 30×30 table, or remove the largest row. The proposed 0010 W-9 behavior follows an edited largest map. W-9 is still a draft. The existing `TrainingForm.NameOfHost` reads the separate size setting.

**Impact.** The visible name may describe a map never used. Sending a generated preview as a custom name also loses the server ID suffix and can cause duplicate-name failures.

**Change.** Label these as proposal dimensions. Derive the untouched preview and server default from the submitted rows, including unplayed rows, with the first area tie winning. Only a user-edited name overrides the server default. Check changing proposal inputs alone, removing the first of 10×50 and 50×10, editing a custom name, clearing it and starting. Preserve existing stored names.

**Decision: accepted.** The size is only for the proposal, the name follows the rows (requirements 5 and 10).

## SR-6 — major — §§4, 9, AC-7/8 — Migration can silently shorten a queued training

**Problem.** AC-8 migrates only 10, 20, 30, which also happens to be the new default proposal. A converter that reconstructs that sample from the new defaults could pass. An old 100×100 training has ten stages. Re-proposing it gives four. `TrainingStageMapping` keys by training ID and stage number, and `Training.FinishStage` relies on ordered consecutive ordinals.

**Impact.** A queued job could execute different maps, durations and seeds. A failed job's last usable model could point to a different stage. A completed three-row example would miss both.

**Change.** Require direct backfill from each stored side, preserving ordinals, per-row overrides, rollout parameters, progress, queue position, seed, request key, names and model references. Migrate a queued ten-row job with nondefault values, execute it with the scripted trainer, and check a failed training with a usable checkpoint and a running one under the existing 0013 interruption rule. Verify an old model remains selectable and a retry returns the prior ID. Test a new non-monotone list after a database reload as well.

**Decision: accepted.** Requirement 9 and AC-8 with a waiting training of ten stages, a failed and a running one.

## SR-7 — major — §§2, 4, 7, AC-2/4/7/12 — Regression checks lack independent expected results

**Problem.** AC-2 gives no block share or pre-change reference for its 2,000 maps. `MapGenerationTests.StoredMaps` covers a small selection including 30×30, without 100×100. AC-4 leaves movement of the independent search implicit. The generator preserves a four-direction route, whereas the result uses eight directions. AC-7's scripted trainer returns a prepared model, so it cannot prove that the real PPO model and optimizer survived a stage change. AC-12 only checks completion and playability.

**Impact.** Comparing two executions of changed code can miss a deterministic regression. A reinitialized model can satisfy both end-to-end checks.

**Change.** Pin the old revision, shares and canonical ordered object data or frozen digests before implementation. Check the two path properties separately and require replayed positions to match the measured episode. Split AC-7 into an all-stages script and an early-stop script with explicit pass/fail sequences, including a pass resetting the streak. Check episode seed continuity and stage-local counts. Extend the existing state comparison in `ml/tests/test_stages.py` to increasing as well as decreasing game counts. Verify two differently shaped rows with identical speed and turns have identical rollout and cost values.

**Decision: accepted (partly).** Taken: stored hashes made before the change, results of stages in a fixed order. Not taken as a criterion: the state of the optimizer over stages, tested since 0013 AC-28; the plan adds a growing number of games.

## SR-8 — major — §§1–3, AC-1/3/4 — The new boundary needs cases beyond accepting a width

**Problem.** The new width exceeds the largest finite radius. A row can now contain cells 100 and 101 columns from an observer. The 150×100 size scalars alone say nothing about indexing the rightmost columns. A generated 50% map also cannot exercise the full ready-map object limit. `MapDtoValidator` derives its abuse guard from maximum area, while `SeriesMapsApiTests` explicitly expects 10,001 objects to fail.

**Impact.** Incorrect column strides or a whole-map shortcut can corrupt observations, paths or playback. The object-count regression test will retain an obsolete boundary unless deliberately revised.

**Change.** Use an open 150×1 map to check that radius 100 at x=0 includes x=100 and excludes x=101, while −1 includes x=149. Check a right-edge model window, raw viewing runs and a backward jump. Exercise a valid 150×100 ready map with adjacent hero and exit and 14,998 blocks through save, reload and start-from-recording. Verify 15,001 entries produce one bounded list error and a malformed in-range object still names its index. Check preset application and resumed series on the new width.

**Decision: accepted.** AC-1, AC-3 and AC-4 have the borders of the radius, the right edge and the largest ready map.

## SR-9 — major — §§4, 6, 8 and 0014 §§2, 16, 19, AC-3 — Proposals can be invalid for the very settings being proposed

**Problem.** In the revised 0014, minimum distance must be smaller than each enemy stage's width. Its proposed-stage request adds learner, count and speed, omitting distance. A 150×100 goal with distance 50 passes the final width check but the first proposed enemy row is 38×25. The optional enemy-free row does not fix that. Also, a 10×50 open map can place an enemy at distance 10 vertically under the Chebyshev rule, although the width-only rule rejects it. This is a conservative training restriction, not a geometric necessity.

**Impact.** A proposal or an omitted-list POST can fail for otherwise supported settings. The 0015 assertion that proposals are acceptable cannot be carried forward unqualified.

**Change.** Keep enemy logic in 0014. Specify whether the width restriction is intentional, or use the actual geometric bound if impossibility is the only reason. Include distance in proposal validation and define the result for incompatible rows, for example a field-specific conflict before replacing the list. Use the same rule for omitted stages. Specify the exact turn cap per row, applying 20,000 per learning actor and 100,000 overall with zero enemy steps on an unmarked row. Cover the two examples and a 150×100 enemy row with 50 enemies at speeds 3 and 2, where the overall cap is 970 turns.

**Decision: accepted.** In 0014: the restriction to the width is on purpose and has its reason; the proposal gets the distance and the exact limit of the turns.

## SR-10 — major — §§4, 6, 10 and 0010 W-7/W-8, 0014 §§14, 18–19 — The three drafts give competing defaults

**Problem.** Applying the global 10,000 after every proposal overwrites the optional 3,000-episode first stage and the 30,000 default in Enemies mode. The proposed 0010 explanation about finishing a rollout becomes false for enemy training, which ends at a message boundary. For Hero with zero enemies, 0014 §19's generic Hero wording could also add an extra stage or select input v2 despite §14.

**Impact.** Untouched form defaults can differ from direct POST. Adding the first row automatically to ten explicit rows breaks the stage limit. Replacing rows on a mode change would undermine manual editing.

**Change.** In 0014, scope the extra row to a proposal for Hero with enemies. Count it within the ten, and never prepend it to an explicit list. Define untouched versus explicitly edited bulk episode values and precedence on re-proposal, preserving the user's per-row overrides until an explicit bulk edit or proposal. Retain the ordinary zero-enemy defaults and v1. Make the ending explanation conditional. Compare GET, omitted-list POST and untouched form for each mode, then exercise a bulk override, copy, removal and a ten-row manual submission.

**Decision: accepted.** 0015: a proposal has its own episodes unless the user has set the common field. 0014: the first stage belongs to the proposal only; the remark about the rollout is only there without enemies.

## SR-11 — major — §4, AC-7 and 0014 §§18–20, AC-16/26 — Free ordering exposes unresolved stopping rules

**Problem.** 0014 makes enemy presence a row flag. Only the proposed first row is described in detail. A Hero list can plausibly be enemy miss, enemy-free pass, enemy miss. “Does not count” can mean ignore the middle row or reset the streak. A positive configured count with every row unmarked also leaves input version, rollout and threshold selection ambiguous. Separately, 0014 AC-16 expects an Enemies training whose hero always wins to finish all stages. With three marked rows it has 0% twice and must stop after row two under §19.

**Impact.** The same ordered list can run a different number of stages and save a different checkpoint. Playing all episodes of an active stage is a fixed decision distinct from starting the next one.

**Change.** Preserve repeated and decreasing sizes. Specify allowed flag sequences and classification of an all-unmarked list. Define explicitly whether an unmarked row preserves or resets the streak and which termination rule governs that row in mixed training. Test both pass and miss between marked misses. For the zero-decision AC use three marked stages and assert two fully played misses, no selectable model and queue advancement, or scope the “all stages” example to at most two rows.

**Decision: accepted.** 0014: a stage without enemies neither counts nor sets back; a list without any stage with enemies is refused; AC-16 corrected (it did contradict the early end).

## SR-12 — major — Constraints, §11, AC-4/5/11 — The scaling assumption has no measurable check

**Problem.** `MapGenerator.ChooseBlocks` reruns path search when a candidate intersects the current path. `GoRightActor.Choose` computes distances per decision. On an open map with full sight the shortest crossing grows from 99 to 149 moves while the grid also grows by 50%. Cell count alone cannot bound elapsed time by 1.5×. AC-11 says “does not fall behind” without a duration, tolerance or workload. AC-5 covers 25,662 size/speed pairs. Interpreting “accepted” as enqueueing every proposal would exercise the shared queue on a very different scale.

**Impact.** The check can pass on a tiny sample while generation dominates real series or training. Two reviewers cannot reproduce the playback verdict.

**Change.** Treat 1.5× as a hypothesis. Record matched Release measurements for generation, GoRight, visibility and peak memory on fixed 100×100 and 150×100 seeds and block shares. For AC-11 fix the recording, browser viewport and zoom, vision radius, zero turn pause, step count and permitted drift, e.g. 300 steps at 5/s within 63 seconds after loading. Require the whole grid, correct aspect and reachable corner cells. Run exhaustive proposal checks against the server calculator and validator in memory, with representative HTTP round trips and no mass enqueue.

**Decision: accepted (partly).** Taken: the check of the player has numbers, the exhaustive check runs in memory, the factor 1.5 is no longer promised. Not taken: measurements of generation, GoRight and memory, because there is no limit that they could fail.

## SR-13 — minor — §§11–12, AC-10 — “Wherever” may require a trainer protocol change

**Problem.** AC-10 omits logs. `TrainingLog.StageEnded` repeats the square side, failure logging carries a nullable stage number, and `ml/trainer/training.py` logs stage numbers. The current `contracts/trainer.proto` StartStage has no explicit dimensions. Failure before the first stage has no stage at all under 0013 §12.

**Impact.** A literal reading adds Python and gRPC work for a display requirement. Deriving map labels by decoding policy inputs would couple the trainer to their layout.

**Change.** Identify the log surfaces in scope. For Host logs, check the ordinal and both dimensions on completion and failure in the second of two equal rectangles, plus a pre-stage failure without an invented size. If trainer logs also require dimensions, specify metadata transport and its coverage. Include a glossary and overview check for the replaced square limits and stage terminology.

**Decision: accepted.** Only the lines of Host; the contract of the trainer does not change for it.
