# Spec review: 0014-enemies

Reviewer: ChatGPT in the Codex review session (gpt-6.3-astra, effort high, from its session record; it named itself GPT-6). Round 1, 2026-12-25. The findings are verbatim.

## Summary of the reviewer

**Summary** — Three blockers affect training progress, recording compatibility and the meaning of a PPO update. Valid configurations can keep the shared queue occupied indefinitely. Recording version 2 already means diagonal actions. The rollout rules leave ownership of pending decisions and simultaneous updates unresolved. The remaining findings cover observable behavior and acceptance gaps. Repository evidence is from static inspection. The examples below are deductions from the rules, without running builds or tests.

## SR-1 — blocker — §§3, 15–19, AC-2/14/15/23 — A stage can run forever

A 10×10 stage with distance 10 (default largest-map curriculum, legal distance) has maximum possible separation 9. It always places zero enemies. In `Enemies` there can never be 8,192 enemy decisions, even after millions of ended episodes. In `BothInTurns` the same problem occurs in an enemy phase. Even with placements, the hero can finish before any enemy acts. The episode target alone cannot end the stage under §19 and 0013 §3. Trainer heartbeats do not detect this. The single queue then cannot advance.

**Change** — Require a positive configured count in all three modes that learn enemies. Preserve §3 for individual maps. Check each enemy-learning stage for geometrically impossible placement before enqueueing. Define how zero-enemy games count towards progress and success. Specify a finite no-progress rule for an active learner, with an explicit failure reason, last valid checkpoint retained and queue released. Cover impossible placement, mixed games, a scripted hero always ending first, cancellation and the following queue item. In Hero mode tie the input version to configuration even if every draw places zero.

**Decision: accepted, with another solution.** The three modes need at least one enemy, the distance must be smaller than the width of every stage with enemies. Instead of a rule for "no progress" every stage ends with its number of episodes, and the sides learn once more from what they have, if it is at least 256 decisions (requirement 19). So a stage always ends. The input has version 2 in all stages of a training with enemies.

## SR-2 — blocker — §22, AC-18/19 — Recording version collision

0011 §7 and `Simulation/Application/Recordings/RecordingFormat.cs` lines 19–20 already assign **2** to recordings and **1** to ready maps. 0008 §6 requires a version bump on a format change. Reusing 2 would give the same identifier two accepted vocabularies and leave the actual pre-migration recording population out of AC-18.

**Change** — Write recording v3 and ready map v2. Read recording v1 with five actions, v2 with nine and no enemies, v3 with enemies, and ready maps v1/v2. Test frozen diagonal v2 data through migration, replay and start-from-step, plus invalid enemy tags in old bodies and the existing unreadable-data behavior. Preserve old bodies and their version numbers.

**Decision: accepted.** Checked: `RecordingFormat.RecordingVersion` is 2, `ReadyMapVersion` is 1. Recordings get version 3, ready maps 2 (requirement 22, AC-18).

## SR-3 — blocker — §§15, 18, 19, 21, AC-14/15 — The rollout boundary has no unique result

With 8,191 completed enemy decisions, a single catch can finalize the last actions of several enemies at once. §18 moves *incomplete* decisions forward but says nothing about excess complete ones. Other actions sampled before learning can return after an update or a phase switch. In `BothAtOnce` both sides can fill on the same terminal event that reaches the stage target. "First learning" can then discard a full rollout or update both depending on processing order. Those choices change the policies, the hand-computed returns and the exported pair.

**Change** — Specify a deterministic order for a batch, the exact cutoff, overflow ownership and the policy version for each decision. Keep its original action probability and value. Define the bootstrap observation/value for each continuing actor at a cut, zero continuation at true terminals, and where advantage recursion stops across cuts, episodes and inactive phases. Specify whether pending old-phase decisions are dropped or finalized and how a tie at stage end is resolved. Count phase changes by completed updates. Extend AC-15 with a terminal burst, a pending action across a switch, simultaneous fills at the stage target and a partial opposite buffer. Require expected update counts, retained samples and returns per actor.

**Decision: accepted.** Requirement 18 defines completed and pending decisions, the moment of the check, what happens to decisions above 8,192, the value at a cut, the change of the sides; requirement 19 the end of a stage. AC-15 has the cases.

## SR-4 — major — §§4, 6, 17, 21, AC-13/14 — A terminal reward can have no owner

At speed 10 on an open 10×10 map a hero can exit on its first turn. It can also step onto enemy 2 before that enemy ever decides. §17 awards every enemy a terminal amount and the captor a bonus, but no earlier decision exists for those actors. Conversely, an enemy with a previous decision may never be asked for another action. A contract returning rewards only for current deciders loses those ends or attaches them to the replacement game.

**Change** — Separate action requests from completion records. Correlate by game, episode generation, actor and decision, including actors off turn. Close each outstanding decision exactly once before reusing a slot. Define team outcome accounting separately from learning for an actor with no decision, e.g. count the outcome with no synthetic action or sample. Test both examples, an early enemy catching before later enemies act again, and immediate slot reuse with identical actor IDs. Require rejection of duplicate, stale, wrong-side or missing replies before applying the affected actions.

**Decision: accepted.** The message of Host reports completed decisions apart from the actors that decide now (requirement 21); an actor without a decision has nothing to complete, the outcome counts. AC-13, AC-14.

## SR-5 — major — §§15, 19, 20, AC-15/17/23 — A saved side can have zero updates

A one-stage `BothInTurns` run with 100 requested episodes and 100 rollouts per phase can end during the first hero phase. Under `BothAtOnce` the slower side can lose its partial rollout at every stage. Both cases can export initial weights as a learned enemy. Separately, AC-17 says both models can be chosen when a stage ends, while 0013 §15 and AC-18 explicitly exclude a still-running training, even with a checkpoint.

**Change** — State how the waiting policy is initialized and sampled, and whether a never-updated side is selectable. Preserve the two-model save and stage-end rule by exposing per-side update counts and clearly marking zero-update outputs if selectable. Distinguish checkpoint persistence from publication. Test the short run, an intermediate running checkpoint, completion and failure after a previous good pair. AC-23 should report how often each side actually learned.

**Decision: accepted.** The page shows how often each side has learned; a side that never learned has no model to choose. The moment of the choice stays that of spec 0013; AC-17 says so now.

## SR-6 — major — §§16, 18, 19, 23, 27, AC-16/26 — Stage configuration and progress are underdefined

The optional preliminary stage duplicates 10×10. `TrainingSettingsValidator.CheckStages` expects exactly largest side / 10 stages with unique successive sizes. 0013 §5 gives 16,384 decisions for the default 10×10 stage, §18 here gives 8,192 for training with enemies. The preliminary stage fits both readings. Its threshold may or may not count as the first consecutive failure. `TrainingStage.IsFinished` recognizes only Reached and NotReached, neither suitable for a joint stage without a threshold.

**Change** — Identify stages by ordinal and kind. Specify preliminary turns, editable limits, threshold and rollout rule and whether a miss there counts toward early termination. Keep the fixed user decisions on full stages and default thresholds. Define a finished ungraded state, per-side progress, the replacement for “steps per game” and the meaning of average winning steps. Specify the ordering of simultaneous game ends for seed assignment and the last 1,000, including overshoot. Test two distinct 10×10 rows, preliminary miss followed by a miss, and ungraded completion after reload.

**Decision: accepted.** The first stage without enemies is a normal row of the stages with the mark *with enemies*; one rollout rule for all stages of such a training; its miss does not count for the early end; joint stages end as *finished*. The rows themselves come from spec 0015.

## SR-7 — major — §§2, 15–17, 23, 27, AC-3/13/21 — Validation has several incompatible readings

The 100,000 cap initially lists live runs, series and presets. Training imports the settings and adds 20,000 per learning side. At 1,000 turns, hero speed 3 and 50 enemies of speed 2, the products are 3,000, 2,000 per enemy, 100,000 collectively for enemies and 103,000 overall. Acceptance depends on which apply. A fixed GoRight hero also inherits a possible radius of 1–10 from training or −1–100 from play. 0013 §2 gives ranges for two fields only, leaving the mapping of the new win, loss, cost and bonus fields implicit.

**Change** — Give a per-mode validation table covering configured versus actual count, per-stage limits, fixed/learning radii, forbidden brain/model fields, absent versus zero, and inactive settings. State each reward's sign, range, precision and default, including whether the bonus is independent. Add the example above, a count reduced by placement, nondefault asymmetric rewards and a stay with unused steps to AC-3/13. Check the same rules in options, forms and direct requests.

**Decision: accepted.** Requirement 16 has the table per side, requirement 2 the sum with the set number of enemies, also for trainings; requirement 17 the ranges. Settings of enemies with the number 0 are saved as the defaults.

## SR-8 — major — §§1, 5–8, 22, AC-5/6/18 — Occupancy and ready-state invariants diverge

0004 §§2, 5 and 8 give each kind one passability flag and allow at most one impassable object per cell. Here the exit admits only the hero, an enemy admits only the hero, and a catch leaves two actors together. `EpisodeSetupValidator.CopyValid` currently uses a single closed mask for overlaps and reachability. Treating enemies as walls rejects a valid ready corridor with an enemy between hero and exit. Treating them as freely passable can admit stacked spawns. 0008 AC-13 allows restarting from the last step of a loss, which now includes a forbidden caught state.

**Change** — Define what `VisibleObject.Passable` means for each observer, separate movement permission from static pathfinding, and specify a capture as a recorded move with both IDs retained at the destination. Require distinct enemy starts off blocks, hero and exit. State whether disconnected enemies in supplied maps are allowed. Validate count and step budget from the resolved JSON or recording state. Allow replay of the caught frame but return 400 on starting from it, while retaining restart from a turn-limit loss. Test sparse unordered IDs, overlaps, the corridor, 51 enemies and both capture directions.

**Decision: accepted.** Requirement 5: who may enter which cell is a rule of its own. Requirement 6: a catch is a normal move. Requirement 22: enemies in ready maps, the caught step is no start.

## SR-9 — major — §§7, 23, 26, AC-6/18/20 — Replay length and trails reuse hero-only data

`RecordingSummary.Steps` is a result count. `RecordingsPage.razor:376` passes it to `EpisodeProgress` as the playback end. A hero stay followed by enemy 1 staying and enemy 2 catching gives one result step and three playback steps. `StepWindow.GetTurnUpTo` groups by turn alone and `Trail.From` draws a single path, so jumps between actors can produce fictitious moves. A full round can span 510 steps, beyond the player's 30-step jump lookback.

**Change** — Expose a distinct global step total for summaries, live progress, paging, jumps and start-from-step. Backfill old totals from hero steps or derive them. Carry the captor's identity independently of who acted last. Define trails per acting actor and turn, pause semantics, and a journal-only filter that preserves global numbering across pages. Test the three-step case, a hero-initiated capture, a jump into a long round, backward navigation and a page with no hero decisions. Check filter counts against hero steps.

**Decision: accepted.** Checked: `RecordingsPage.razor:376` and `StepWindow.GetTurnUpTo` work as described. A value *all steps*, the enemy that caught in the result, the trail of one actor (requirements 6, 7, 26; AC-6, AC-20).

## SR-10 — major — §§8, 10, 11, AC-7–9 — Partial vision contradicts the brain examples

§10 promises the next observation shows an unseen obstruction. Under 0009 §§2–3 a radius-0 enemy sees only itself and at radius 1 a diagonal target is invisible. A blocked attempt can be an unseen mate that moves away before the next observation. Inheriting 0012 §2 literally records a permanent block until seen again. AC-8 also expects random actions whenever the hero is invisible, including pursuit of a remembered hero. An unrestricted random draw can attempt the exit. For GoRight, 0012 §4 can try an unknown neighbour on its target, which may be inside the closed zone even when the target is outside.

**Change** — Limit feedback to the actor's own blocked result and normal visibility. Specify how an unidentified obstruction is remembered and cleared, when an unreachable or visibly empty last sighting is forgotten, and which fallback draws consume RNG. Restrict AC-8's random case to no usable pursuit target and distinguish an attempted move from entry. Define zone exclusion for unknown probes and frontier detection, and retention of GoRight's target during retreat. Give expected actions on small radius-0/1 fixtures including a departing mate, a hidden remembered hero, a tie and a frontier with only forbidden probes.

**Decision: accepted.** Requirement 10: a cell that blocked without being visible is closed for the rest of the turn; only rule 3 uses random numbers. Requirement 11: unknown cells in the zone are not tried, the target is kept during a retreat. AC-8, AC-9.

## SR-11 — major — §§8, 13, 23, 25, AC-7/11/20/25 — Historical visibility and full sight need separate cases

0009 §§3–4 require immutable observations even on delayed first read and lazy visibility. `World` currently shares stationary cells, and `ViewedEpisode.WithVisible` knows the moving actor's position. With multiple movers a delayed read of current positions can expose future information to a brain. A page starting mid-episode needs all actors' historical positions. AC-20 demands exactly the union tinted, while §25 suppresses full-map tint. With zero placed enemies and radius −1 there is no observer. A finite union can also cover the map.

**Change** — Retain the user’s two default layers. Define empty union, unlimited sight and finite full coverage in both wire and display terms, plus how the user knows the hero is seen when tint is absent. Test delayed first reads after several actors move, same-turn freshness across multiple decisions, and raw live/recorded pages starting late against independent state snapshots. Check zero observers, overlap, both switches and the final shared cell. Add a bounded-cost check at 50 enemies on 100×100 with a late 100-step page and Random actors. Preserve 0009's no eager episode-wide visibility. The step cap bounds event count alone, not encoded bytes or sight calculation cost.

**Decision: accepted.** Observations keep the positions of their moment (requirement 8); tint and the text *Seen by an enemy* (requirement 25); AC-22 limits the time of a late page with 50 enemies.

## SR-12 — major — §§12, 20–23, AC-12/17/19 — Pair identity and dependency races lack failure criteria

A joint training ID can be used on both sides of one run, possibly with different radii. `trainer.proto` currently has one input size and one ONNX payload. At equal radii an accidental side swap passes shape checks. §20 adds queued/running opponent references but AC-17 covers a waiting training only. It leaves concurrent enqueue versus deletion, dependent training history after deletion, and failure of just one export untested.

**Change** — Use (training ID, side) consistently in model metadata, loading, caching and reference checks. Identify each export by side, require exactly the expected set and validate both before committing the pair with stage results. Test unequal radii, same-shaped distinct policies from one ID in one game, and a missing, duplicated or invalid second export retaining the previous pair and releasing the queue. Extend 0013 §§11–12 to opponent selection, rename and deletion. Race Cancel against enqueue and live Save, verify either a valid reference or refusal, 409 naming a running dependent, and retained identity/name for ended dependents. Include a queued legacy training and an old selectable model in migration coverage.

**Decision: accepted.** A model is the id of the training and the side; the pair is checked and saved together; opponents are in use; AC-17.

## SR-13 — major — §§22, 23, 27, AC-3/18/21 — Ready-map forms cannot use the generated count toggle

§27 hides enemy controls unless the number is nonzero. §22 forbids sending that number or distance for a ready map. The user can therefore lose the ability to select an enemy model for a recording or trigger 400 by submitting the inferred count.

**Change** — Specify how the form learns the actual count from JSON or a selected recording step. Show it read-only when known, expose applicable speed, radius and brain controls, and omit both generation fields. Define transitions back to generated maps and behavior for zero actors of that side. Test both sources with a locked model radius, switching sources and explicitly supplied zero or distance. Include preset round-trip and live-save preservation of both sides.

**Decision: accepted.** Requirement 27, AC-21: with a ready map the number is shown and not sent.

## SR-14 — major — §24, AC-18 — Pairwise comparison can give order-dependent results

0008 §3 returns one answer for up to ten series. `Statistics/Application/Queries/CompareSeries/SameConditions.cs` compares each to the first. With (Random, Random), (GoRight, Random), (Random, Chaser), each differs from the first on only one side, yet the set varies both. Changing the first entry could change the answer. Model-only substitutions and unused settings at zero count are also unspecified.

**Change** — Check common non-brain conditions across the set, then require a single distinct hero choice **or** a single distinct enemy choice across all rows. Include model ID in a choice, retain radius as a condition, and define canonical inactive settings. Test all permutations, identical rows, one row and different models of the same kind on either or both sides. Add mixed exit/caught/timeout totals, a no-win series and an invalid caught-plus-path filter to pin down inherited 0008 statistics.

**Decision: accepted.** Checked: `SameConditions.AreMet` compares each series with the first one. Requirement 24 defines it over all series, AC-18 has the example in every order.

## SR-15 — minor — §§28–29, Constraints F1, AC-22–24 — Delivery boundaries are unverifiable

The single migration and coordinated contract change span four independently usable increments. The spec does not place v2 inference, schema preparation or feature exposure at a particular increment. F1 checks engine driving only. The reported Python experiment omitted Host, and AC-23 can finish without exercising a phase change or both updates.

**Change** — Assign shared schema and reader changes to a named increment, list supported modes per increment in options and UI, and require unsupported modes to be rejected until available. Extend the plan check with a short Host/trainer trace exercising mixed actors, non-acting terminal recipients, unequal input sizes and one update per side. Record seeds, stage settings, update counts, paired checkpoints and elapsed time for AC-22/23 so the reports can be repeated without introducing a win-rate target. Add a log example checking actor/side and the requested documentation changes to the completion checklist.

**Decision: accepted (partly).** Taken: each part has its own migration and offers only its modes, F2 checks the exchange, AC-23 needs at least two learnings per side. Not taken: seeds and settings of comparisons in the reports, because the user does not want comparisons of brains or models in this feature; the old AC-22 is dropped for the same reason.
