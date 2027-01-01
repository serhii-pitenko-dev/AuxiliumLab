# Spec review 0017, round 1

Two rounds on 2027-01-01 by gpt-6.3-astra, effort high (Codex session 01a2d12e-2e6e-7442-83ae-96ec3e7a104c). Findings verbatim; decisions by the Architect (Claude, effort medium). The changes after round 2 were not reviewed again.

Reviewed by: GPT-6 (Codex)

Three blockers affect ordinary use. An experiment cannot compare running off with running on under the proposed stage rules. An inactive running price can change a trained enemy’s decisions. The player lacks the data to show an individual enemy’s vision and the recipients of a shout. The other findings cover engine behavior, learning, saved data and checks that can pass with wrong results. AC-9 also requires two impossible grid distances.

I reviewed the draft against the approved dependency specs, including 0023 and 0022 as specified, and inspected the existing engine, trainer and player. This is a static review. I ran no builds or tests. The examples below are deductions from those contracts. Suggested resolutions are proposals for the architect and owner.

### SR-1 — blocker — §§18, 19, 21, 28, 31 and AC-19, AC-23. Mixed experiments have no legal stage list

Take two hero-only variants, one with running off and one with it on, no other ability. Spec 0022 §§5, 6, 9 resolves one list including marks, using variant 1 for omissions, and validates every variant as an ordinary training. §21 forbids the mark for the first and requires at least one true for the second. Reversing the columns cannot fix this. No AC starts an experiment.

Define when the common column exists across the experiment, how it is proposed even when variant 1 has no abilities, and how to project the marks into each ordinary training. For example, keep a common schedule if any variant needs it, omit the field for an inactive training and compute limits and model version from each variant’s effective settings. Preserve the schedule for the experiment page and copy after variant deletion (0022 §§16, 21–22 currently rely on a surviving training). Test both orders with explicit and omitted stages, nondefault marks, deletion and a restart. Compare each actual training with its standalone equivalent. Reject a common turn count that only some variants can use, naming them, without queuing any.

**Decision:** accepted. Every stage has the mark also without abilities (no effect, not shown), so an experiment has one list; AC-28. Turns that fit only some variants refuse the start, as spec 0022 does today.

### SR-2 — blocker — §§5, 11, 13, 22, 25–26, 29, 31 and AC-1, AC-14, AC-22. A disabled price can change play

An enemy with running off and paid shouting on has stock. At stock 2 and speed 2, the literal second added input is 2/4 for running price 1 and 1/4 for price 3. Both prices are accepted, hidden and supposed to be ignored. The same model can now play differently under “same conditions”. Also, stock and recovery still matter in this case, and the enemy can start a turn exhausted despite running being off.

Define one rule for effective settings shared by input construction, comparisons, experiment warnings, statistics and forms. For example, stock exists for running or enabled paid shouting, running capacity is 0 when running is off, and stock/recovery controls and exhaustion statistics follow stock availability. Preserve inactive settings for copies. Test paid shout only, free shout only, disabled shouting with a saved nonzero price, and an unmarked stage. Vary only the hidden price and require equal inputs and play, then change effective recovery and require different conditions.

**Decision:** accepted. Terms *effective* and *stock*; running capacity 0 when running is off; AC-14, AC-22.

### SR-3 — blocker — §§27–30 and AC-21, AC-23. The player cannot recover individual visibility or shout recipients from the specified answer

Spec 0014 §23 and `Simulation/Contracts/EnemyView.cs` give the union for enemies. Two enemies looking in opposite directions cannot be separated from that union. §28 adds directions and sound cells but no individual vision. A set of heard directions also loses repeated events. If a second shout comes from the same direction the set does not change, yet that shout needs its own “heard by” list. A filtered journal can skip the intervening positions entirely (0023 §16).

Require Host to supply the selected actor’s actual view at the shown step, the union for All, the identities of active shouters, and actual hearer IDs per shout in journal reads, including filtered pages. Derive these from the history in Simulation. Specify how selection works for cached steps, whole-map vision and old recordings, and keep the global “seen by an enemy” indicator independent. Test two disjoint views, repeated directions, moving hearers, a never-acting enemy, and selection changes while paused with a late answer from the previous selection.

**Decision:** accepted. Requirement 28: cells of the chosen actor, shouters, hearers per shout; AC-21, AC-23.

### SR-4 — major — §§2–4, 28–30 and AC-2–4, AC-21. A blocked turn can leave visibility and exploration stale

`Simulation/Domain/ActorViews.cs` reuses a view by cell. `ExploredCells.cs` permanently skips a cell the hero has stood on. A hero looking right who tries to move up over the top edge turns in place. The newly visible cells can be missing from the view and from exploration forever. AC-3 checks the direction, and AC-21 never checks exploration. Separately, `World.HeroWouldEnterVisibleEnemy` checks the target before the move for 0021 §12. Turning first, using radius alone or counting a remembered enemy would inflate that figure.

Require current views and first discoveries to account for facing, including a return to the same cell. Test step 0, a blocked rotation exposing a previously unseen cell, revisits, backward undo, jumps and overlapping reads. Check count, indexing and enumeration of the lazy observation (0009 §3). For the collision statistic, enter an adjacent enemy behind the old cone and one on its boundary. Only the latter counts even though both are visible after the move.

**Decision:** accepted. Verified: `ActorViews` keeps views per cell. Requirement 3, AC-3.

### SR-5 — major — §§7–10, 13–14, 20, 27 and AC-6–7, AC-11–12, AC-15. Recovery can hide a turn ended by a shout

With running off, speed 3, stock 1, shout price 1 and recovery 1 every turn, a walk plus shout can empty the stock and bring it back to 1 in the same step. Looking only at the saved stock would allow another decision, undercharge the first one or mislabel the journal. “Without running every step pays what it pays today” also conflicts with charging all six half-steps here. §14 does not settle a shout on the last action at the turn limit as clearly as it does a catch.

Specify the order of movement, terminal checks including the limit, running debit, shout emission and debit, ending the turn on zero, recovery and publication. Distinguish reaching zero from beginning a turn exhausted. Limit the old charge guarantee to turns unaffected by abilities. Check exact and insufficient shout funds, simultaneous prices, M=1 and M=2, a paid shout with stay, and a final blocked move at the limit. Check stock, next decider, emitted sound and reward together. In AC-7 specify the depletion prefix and duration relative to recovery. In AC-12 qualify “exactly” by affordability and suppression, including a visible hero caught on this step.

**Decision:** accepted. Order within a step in requirement 8, turn ended by 0 as a value of the step; AC-6, AC-7, AC-12.

### SR-6 — major — §§9, 20, 22 and AC-14–16. Skipped turns still age a model’s memory

Spec 0014 §13 ages sightings by the observing actor’s turns. `Decision/Domain/SeenActors.cs` infers a turn from an observation with steps left equal to speed. Exhausted turns produce no observation. A sighting in turn 1, two exhausted turns and a first decision in turn 4 require freshness 0.7, not 0.9. A running turn can also reach the old sentinel midway. Training and play share this code and can agree on the wrong input.

Pass an unambiguous own-turn number or elapsed count through the observation without exposing the turn limit. Specify whether unseen exhausted turns add any memories and what previous result follows an automatic stay. Check hand-written freshness for opponents and mates over several running decisions, 2 and 10 skipped turns, previous blocked status and a new episode with the same IDs. Keep legacy inputs unchanged.

**Decision:** accepted. Verified in `SeenActors.cs`. The observation gets the number of the own turn; requirement 9, AC-14.

### SR-7 — major — §§6–9, 14, 20, 23, 27, 30 and AC-5, AC-15–17, AC-20, AC-23. The chosen action and the step can differ

With one half-step left a sampled left move with run=no becomes stay. The nine probabilities belong to the sampled action. Marking stay as the model’s choice may show a virtually impossible choice. A stay with run=yes and a shout suppressed by the move give similar discrepancies. Conversely an exhausted stay has no distribution at all. Spec 0023 §§17–20 expects the made action highlighted and the first subsequent step, even one with no data, in the panel.

Define the sampled tuple separately from the applied step. PPO must retain the sampled tuple and its original joint log probability. Apply facing, hits, stamina, counters and playback to the actual event. Decide what the journal marks and save the information required to explain a conversion or suppression. Give automatic stays an explicit no-decision state, with no draw, probabilities or extra trainer completion. Test each case through a real buffer and through Save, model deletion, a filtered journal and the next-step panel without skipping ahead.

**Decision:** accepted. *Decision* and *applied step*; requirements 7, 27, 30; AC-16, AC-23.

### SR-8 — major — §§19–20 and AC-15–16, AC-19, AC-24. The reward and rollout checks stop on either side of the hardest boundary

A blocked run can exhaust an enemy, leave its decision pending through automatic turns, and be followed by the hero entering that enemy’s cell before it next acts. The hit, consumed half-steps, whole exhausted turns, catch reward and individual bonus all belong to one decision. A rollout or a BothInTurns phase change can intervene. A scripted reward test and a trainer fed prepared messages can both pass with dropped, duplicated or misattributed rewards between them. Also the total with a hit penalty is not exactly the step penalty, and the wire reward is a float.

Retain 0014 §§17–21, 0019 §2 and 0023 AC-18 explicitly. Check by game, actor, episode and decision through the gRPC boundary into the buffer, including two games with reused IDs, a rollout cut, a phase switch dropping a pending sample, and an episode ending during exhaustion. The point still gets the full undiscounted reward. Check the step component separately, round once per transmitted reward and use a stated tolerance for sums. For solo play count actual decisions towards the rollout, never automatic stays. Test a real solo v3 stage through its full rollout and a stage without enemies inside a training with them that retains the 8-game/8,192-decision rule. AC-24 always has an enemy in the training.

**Decision:** accepted. Requirement 20; AC-15, AC-19, AC-24.

### SR-9 — major — §23, F1 and AC-16, AC-24. The existing randomness metric can exceed 100%

Spec 0019 §3 and `ml/trainer/learner.py` take the negative logged entropy loss divided by ln 9. In the pinned SB3 2.9.2, [MultiCategoricalDistribution](https://stable-baselines3.readthedocs.io/en/v2.9.2/_modules/stable_baselines3/common/distributions.html#MultiCategoricalDistribution.entropy) sums component entropies and [PPO.train](https://stable-baselines3.readthedocs.io/en/v2.9.2/_modules/stable_baselines3/ppo/ppo.html#PPO.train) logs the mean over minibatches. Uniform enemy outputs with both choices enabled would give ln 36 / ln 9, about 163%. Correct joint entropy in AC-16 can coexist with a broken chart.

Specify a separate nine-action measurement at the same policy evaluations, with the existing batch, epoch and point weighting. Keep the joint probability and entropy for PPO. Check unequal final batches, uniform movement with two uniform binary choices, nearly certain movement with random abilities, and unchanged action entropy when only binary logits vary at a fixed evaluation. Verify the reported value through a saved point and that collecting it leaves learning unchanged.

**Decision:** accepted. Randomness is measured for the nine actions alone; requirement 23, AC-16.

### SR-10 — major — §§22–24, F1 and AC-16–18. Output presence, masking and artifact validation have conflicting interpretations

AC-17 expects three choices for both sides and fails a missing or unavailable choice. A hero has only two heads and an unavailable run is required to be no. The current `contracts/trainer.proto` carries a list of movement numbers and one nine-logit output. `TrainedModelFile` has no side. Equal-radius v3 models have equal input sizes but different legal output widths. Accepting either width can admit a swapped model. The current trainer only logs the input version, so an old image can accept a new start if the message remains wire-compatible.

Define a versioned per-decider reply with exact component count/order, presence distinct from false, and rules for disabled components, e.g. explicit no, yes rejected, hero shout absent. Validate against the corresponding input flags, before any move. Define the ONNX tensor as finite logits or probabilities, its order, where masking happens, and side-specific widths at save and load. Require a clear failure for incompatible trainer replies. Test mixed-side batches, enabled and disabled heads, wrong widths and sides, nonfinite output, and a bad second model preserving the previous pair and releasing the queue. Use a representation where the malformed cases in AC-17 are actually detectable.

**Decision:** accepted. Contract with *no answer*, *no*, *yes*, a confirmed version and sizes per side; requirement 23, AC-17.

### SR-11 — major — §§22–24 and AC-14, AC-16–18, AC-24. A movement-only learner could pass the control

The ML rule asks for a small known-answer task but gives no v3 case or pass threshold. For example, `ml/toy_game.py` rewards only the movement. A trainer can sample both bits correctly yet ignore their gradients. `ml/trainer/rollout.py` currently writes only action component 0. Advantages depend on values and rewards and cannot show that the other components reach training. Nor does an off-to-on transition exercise masking after a head has learned.

Add a bounded control where changing each enabled bit independently changes the known correct answer. Inspect actual stored components and old log probabilities, reevaluation during train, and a measurable update in each enabled head. Check unavailable components contribute zero log probability, entropy and gradient, including on→off→on. Specify what must remain invariant when weights differ. Raw weights need not be equal. Include cone-only v3, an ability only on the opponent, asymmetric radii, joint promotion and the unchanged legacy version when only the nonlearning side has a narrow cone.

**Decision:** accepted. AC-16 and the control task AC-29. Gradients are checked for choices that are not available; that every head learns is shown by AC-29.

### SR-12 — major — §§12, 17, 23, 27 and AC-1, AC-13, AC-17–18. Single draws and repeatability miss wrong RNG consumption

Two identical runs can consume the same extra numbers. AC-17 supplies random numbers externally and AC-1 covers the old versions. A v3 hero that draws a dummy shout or an enemy that skips a draw when its move will suppress a shout can therefore diverge on the next step. Recording the rounded percentages before drawing can also change the game.

Specify consumption by available choice at decision time, including stay, a blocked or exhausting move and suppressed shouts. Check a multi-decision reference sequence from an independent actor RNG for each mask, two interleaved enemies and a recovery gap. Include draws on either side of a known cutoff where whole percents would change the result. Compare real live play, Save and probability recording on/off. Test Chaser’s next random fallback after following sound too.

**Decision:** accepted. Numbers are drawn by what is available, not by what the step can use; requirements 12, 23; AC-13, AC-17, AC-21.

### SR-13 — major — §§18–21, 28, 31 and AC-19, AC-23. Proposal order and manual marks affect legality

Spec 0023 §§1–3, 5 can omit candidate maps, add a typed enemy count or leave turns for Host to resolve. Spec 0014 §19 can prepend a hero-only stage. Assigning marks before filtering can leave the only surviving stage off. Computing turns before marks can return an invalid proposal. With 50 enemies at speed 2 and a hero at speed 3, both running, 150×100 permits 485 turns by the total limit, versus 970 when unmarked. A stage marked only for enemy abilities but without enemies can satisfy the lone true mark while no ability ever operates.

Define proposal inputs for both sides, the final row order before marks, default marks for manually supplied rows with omitted fields, and effective caps after marks and typed counts. Decide whether an enabled stage must contain an enabled side. Apply 0021 §28 normalization at zero enemies before inferring marks/version, or specify an exception. Test proposal, omitted list, omitted turns, explicit turns at and over both caps, ready maps, and a late automatic proposal after a user toggles a mark. Never silently lower explicit turns.

**Decision:** accepted. Order rows, marks, turns; a marked stage must have a side with an ability; requirement 21, AC-19. Checked: 485 turns.

### SR-14 — major — §§19–21, 31 and AC-19, AC-23. Stage launch and cost displays can contradict actual play

0021 §32 fills Run and Start series from a finished stage. Copying global running into an unmarked stage can make a previously legal 970-turn game fail, or test the model under different rules. Start similar of a training instead needs the original switches and row marks. Also 0023 §13 takes the stage with most turns for the wall-cost display. At speed 3, 200 unmarked turns allow 600 hits by the old bound, while 150 marked turns have a bound of 900. With low stamina even that bound can be unreachable. A single “penalty per step” no longer describes both move types.

Specify effective settings for both stage launch buttons, including latest finished, typed enemies and no enemies. Retain the full schedule for training copies. Maximize the bound over applicable stages per side and variant, label it an upper bound, and show walking/running costs and the effect of forfeited half-steps. Test the crossing example and copied requests through the actual API.

**Decision:** accepted. Requirements 19, 20, 24; AC-23.

### SR-15 — major — §§16, 29 and AC-22. “Catches after a shout” has no unique reference turn

In round T, enemy 1 can shout after the hero but before enemy 2, or enemy 2 can shout after enemy 1 has finished. The latter is heard immediately but appears in enemy 1’s next observation in T+1. The hero can walk into enemy 1 before that observation, even before its first turn. Using round of emission, turn of consumption or last completed enemy turn shifts the 9/10 boundary. The observation set is also cleared on an exhausted turn.

Define the index at receipt and at capture for both entry directions and whether pending and exhausted hearing counts. One simple rule is physical receipt in global rounds T−9 through T inclusive, before the catch, by the actual catcher. Keep the latest receipt independently of observation clearing. Test a later enemy shouting to an earlier one, the hero moving into the hearer before it acts, and both sides of the cutoff using real episode events. Hand-written result flags alone cannot verify the counter.

**Decision:** accepted, with the proposed rule of the moment of the shout; requirement 29, AC-22.

### SR-16 — major — §§26, 29, 31 and AC-22. Results need actor-turn counters even without recording

Two enemies can begin different numbers of turns when the first ends the episode. Placed enemies can also differ from configured enemies. `SeriesEpisodeResult` has global turns and step counts. Neither gives the number of enemy turns actually begun. A result-only test allows correct arithmetic over invented data while a series with recording off produces no data.

Specify new raw counts saved with every valid result regardless of recording, with the 0021 §12 rules for pooled 64-bit sums, failed episodes and absent denominators. Count each started actor-turn once, including a partial final turn. Decide explicitly whether zero placements contribute zero shouts per enabled episode. Name the API and series views showing the figures. Verify an unrecorded series across restart, early catches, no enemy action, no catches, and a genuine zero. Check the 0019 §21 chart warning and 0022 §18 experiment warning for effective changes and ignored values, independently of the comparison table.

**Decision:** accepted. Requirement 29, AC-22.

### SR-17 — major — §§15–16 and AC-9–10. Two required distances are impossible and overflow can reverse hearing

Squared distances 28 and 12 are the floors of bounds, not sums of two integer squares. At radius 8 use these realizable cases, placing the indicated number of blocks strictly across the line.

| Blocks | Heard offset and d² | Unheard offset and d² |
|---|---|---|
| 0 | (8,0) = 64 | (8,1) = 65 |
| 1 | (5,1) = 26 | (5,2) = 29 |
| 2 | (3,1) = 10 | (3,2) = 13 |

For three blocks the bound is below 6 and offsets that close cross at most two intermediate cell interiors. Use a negative case at (3,2) and a positive one at radius 13 there with three blocks. Exclude (0,0) from AC-10 since it has no direction. Require wide integer products and the cutoff before exponentiation. With radius 100, offset (10,0) and eight intervening blocks, 4,304,672,100 exceeds 655,360,000 but wraps below it in 32 bits. Check 11, 12 and many more blocks too.

**Decision:** accepted. The distances 28 and 12 do not exist; the cases were recalculated. AC-9, AC-10, requirement 15.

### SR-18 — major — §§4, 8, 12, 17 and AC-4, AC-8, AC-12–13. The safety rule and the running phase need a priority

The user’s “never to 0” under brains without learning conflicts with unconditional Random draws at stock 1, for running and for paid shouting. A Chaser at exactly half with a running price equal to the stock meets the start rule but cannot safely run. A running phase can lose its reason for one decision, then regain it below half. A sticky phase flag would pass a simple continuation test. For GoRight the reason “reachable with running” depends on how many runs the phase permits, which itself depends on having a reason.

Clarify the scope of the owner’s safety rule, especially Random. Define eligibility before choosing a move, e.g. for the two safe brains require a continuing phase or twice stock at least capacity, then cap r by h and floor((stock−1)/price) with running enabled. Evaluate the exit distance using that potential budget. Define phase reset and run versus shout priority. Test odd capacity, price ≥ stock, a lost and regained reason across turns, a shout that would spend the reserve, and a new episode. For Random distinguish draws from execution.

**Decision:** accepted. Requirement 12 has the calculation and the end of a phase. The rule *never to 0* of the user was about Chaser and GoRight; Random can reach 0.

### SR-19 — major — §§14–17, 27–30 and AC-11, AC-21, AC-23. Sound history is needed even on a one-step read

A shout on step n can still be the shouter’s latest action hundreds of steps later. A moving receiver retains the original direction until its own turn ends, even if it leaves the area. Conversely, its arrow can disappear while the shouter’s arcs remain. A set rebuilt from current positions or just the returned steps is wrong. On a growing live run, inferring the end of a turn from the next actor also makes the last published step change after a later append. AC-21 asks for what brains received, but brains never receive an area, have no exhausted observation and need not decide again after a displayed state.

Require an immutable post-step state including recovery and hearing resets before publication. Permit reconstruction from earlier events or an index while computing expensive overlays only for requested states. Retain the needed series settings with the recording as in 0009 §9. Use independent expected states for step 0, mid-turn, last step, terminal step and a jump into a long gap. Hold the live writer after the last step of a turn, read it twice across the next append and compare. Include reverse paging, a read while the database is unavailable after caching, and a ready-map restart with cleared hearing, recovery and phase history.

**Decision:** accepted. Requirements 8 (7), 16, 27; AC-21.

### SR-20 — major — Scope A–D, §§26–28, 30 and AC-20. Intermediate recordings need a durable format

The draft promises usable parts with migrations and a single new recording version. B can save runs and stock before C adds shouts. If each part writes its current fields under version 5, a strict final reader can reject a valid B recording. If A still writes version 4, hiding all new information on old recordings can hide a nondefault cone. The version-before and final round trip never exercise either upgrade.

Define a stable v5 schema from the first part that needs it, with explicit defaults or absence rules for later fields, or allocate distinct versions. Test a saved recording and stopped series from each usable part against the final reader and resume path. Include a queued training and an existing experiment with nondefault common stages and variant settings. Verify no synthetic marks, unchanged keys, stage order and model versions. Keep genuine v4 movement probabilities visible under 0023.

**Decision:** accepted. Version 5 is fixed completely in part B; requirement 27. Files of a part are not kept as test data of their own: AC-20 reads files without the later fields.

### SR-21 — major — §§23–24, 27–28, 30 and AC-18, AC-20, AC-23. Missing, disabled and zero probabilities are different

A recorded legacy model has nine movement numbers and no binary heads. A disabled v3 choice has a forced probability, a hero has no shout head, and a series may have recording of probabilities off. §27 gives no presence or validation matrix. Applying 0023 §19 literally displays a forced zero as “<1%”, implying a chance. A writer and reader that both swap run and shout can round-trip perfectly.

Define the stored and API representation of each case, including whether the number is P(yes), rounding, exact forced values and when fields are absent. Distinguish missing data from unavailable choices in the panel and journal. Inspect raw JSON with unequal hand-calculated probabilities and independently authored files. Check bad types, nulls, out-of-range values, impossible stock and inconsistent actor fields on viewing and ready-map extraction, with the established damaged-recording error. Retain the 0023 byte-budget check with the larger payload.

**Decision:** accepted. Requirements 27, 30; AC-20, AC-23.

### SR-22 — major — §§28–30 and AC-25. The performance check can pass without doing the work

Enabling shouting does not require a single shout. A short episode, small radius and a warm unfiltered page can meet the target while a late jump with 50 active shouters or a sparse actor page requires repeated reconstruction and enormous responses. At 50 × 100 × 15,000 there are 75 million candidate cells before tracing any lines if areas are recomputed independently. This is a workload estimate, not a measured runtime.

Fix a reproducible legal fixture, for example 50 speed-1 enemies and a speed-1 hero, running enabled, 980 turns (99,960-step bound), deliberately long play, radius 100, and assertions on active, overlapping and changing shouts. Define the timed endpoint, cache state, machine/build, whether serialization is included and repeat rule. Check a late state jump, 100 consecutive steps and a filtered page. Record bytes and peak memory, and verify bounded work while appending live steps. A union for hatching plus shouter IDs can avoid duplicating each footprint.

**Decision:** accepted (partly). Fixture, endpoints, 1 second with radius 8. For radius 100 the limit is 5 seconds (proposed). Memory is not measured: it has no agreed limit. F2 checks it before the work.

### SR-23 — minor — §§2–3, 7, 17 and AC-2, AC-5, AC-12. Direction and collision fixtures need unique answers

“Each of them -1, 0 or 1” can be read as clamping the displacement too. For a right-facing 90° cone, (1,2) would then be inside. AC-5 says an actor running into another is caught, though enemy into enemy is blocked and enemy into hero catches the hero (0014 §§5–6). §17 also leaves the random fallback unclear when all three candidate directions are closed. The existing rule 3 consumes a draw, while the new paragraph says no draw.

Limit the unit components to the facing vector. Add the off-axis example and a cone case where blocks stand just outside the boundary, comparing against the full shadow calculation followed by cone filtering. Split the three collision directions and check catcher ID, facing, charge and stopping cell. Specify whether the ordinary random rule consumes its usual draw when sound guidance fails. Test several heard directions, map edges, all three closed and the following random move.

**Decision:** accepted. Requirements 3 and 17; AC-2, AC-5, AC-12.

### SR-24 — minor — §§30–31 and AC-23, AC-26–27. The remaining checks lack observable pass conditions

A bUnit check cannot establish documentation changes. The build and reference allowlist alone do not establish that the database model matches its migrations. AC-27 can also run without an audible shout or a low bar, leaving the owner unable to assess them.

Separate a document and tooltip checklist from AC-23. Require an explicit pending-model check for each context in AC-26. Give AC-27 a known sequence with an actual shout, retained arrow after movement, an enemy selected separately from All, a blocked turn, the exact quarter boundary and recovery from zero. Keep the owner’s judgment about readability separate from event correctness.

**Decision:** accepted. AC-26, AC-27.


# Round 2

Reviewed by: GPT-6 (Codex)

Round 2 leaves nine major findings and three narrower corrections to accepted findings. The most consequential gaps concern free shouts, mixed experiment settings, training checks and replay after model deletion.

### SR-25 — major — SR-2, SR-18 · Terms, §§8, 12–14, 17, AC-12

With running off and the default shout price of 0, an enemy has no stock. §12 nevertheless requires Chaser to have at least 1 left after paying both prices. Treating absent stock as zero silences Chaser, and applying §8(3) to that zero also silences Random and trained enemies. AC-12’s “can pay” leaves the same ambiguity. A separate case is a Chaser that can pay and catches the visible hero. It can choose to shout, but §8(2) prevents emission.

Apply the zero-stock check only to an actor with stock. A free shout needs no reserve when there is no stock. Check the decision and the emitted event separately. With running off, free shouting on and a visible hero two cells away, require a shout on the first approach and none on the catching move. Check receipt by a third actor and the absence of a stamina bar.

**Decision:** accepted. Terms, requirements 8, 12, 14; AC-12.

### SR-26 — major — SR-1, SR-2, SR-13 · Terms, §§18, 21–22, 24, 31, AC-19, AC-28

The new blanket rule saves and copies values without effect, while 0021 §28 resets other enemy settings at zero enemies. Consider a hero-only training with enemy shouting set on, or a copy of a marked stage with no enemies from a training that has them elsewhere. Keeping the switch makes §21’s “a side has an ability” demand a marked stage with enemies that cannot exist. Resetting it loses a value the new terms promise to copy. The same issue arises for hidden dependencies in an experiment. If running varies off/on, §31 hides the price in the off column, but 0022 §§3, 9 require a value per variant in a varying price row. Removing the last active variant can leave only hidden values to copy.

Scope preservation explicitly to the new settings and state which zero-enemy rule wins. Use configured sides present in the training for the mark requirement, independently of whether a particular generated episode places any enemies. Define how inactive cells retain and submit values and when the table exposes a dependent row or common field. Check a nondefault price with running off/on, a varying price row, deletion of the active variant, and a zero-enemy stage launch and copy. A retained inactive switch must neither force v3 nor make the copy impossible to start.

**Decision:** accepted. 0 enemies resets as in spec 0021; the mark looks at the sides that are set; grey cells of an experiment keep and send their value. Terms, requirements 18, 21; AC-19, AC-28.

### SR-27 — major — SR-14 · §19, AC-23

The greatest value of *price × turns × maximum steps* picks the least costly stage because 0023 §10 makes the price nonpositive. At −0.005 the two AC-23 stages give −3 and −4.5. The greatest is −3, while the 900-hit case costs −4.5. Checking only the hit count misses a separate signed calculation in the display.

Maximize the nonnegative hit count over applicable stages of that side, then multiply by the signed price once. Require the displayed bound of −4.5 and its stage in this example. Apply the operation per variant before taking the range under 0022 §5.

**Decision:** accepted. My rule took the cheapest stage. Requirement 19, AC-23.

### SR-28 — major — SR-10 · §23, AC-17

The revised reply names the choice fields but still lacks a way to identify a duplicated decider. The current reply is positional (`contracts/trainer.proto`, lines 185–187), and `GrpcTrainerSession.GetActionsAsync` receives only the expected count. For two enemies in different games, an answer for the first twice and none for the second can have the right length, legal choices and the same bytes as two legitimate identical decisions. Adding a third entry tests only length.

Require a per-message decider index or a (game, actor) key on each v3 reply and validate exact one-to-one coverage before advancing any game. Exercise a duplicate replacing another at unchanged length, equal actor IDs in different games, and two legitimate identical tuples. If replies deliberately stay positional, limit the promised rejection to detectable errors and test the trainer’s ordering independently.

**Decision:** accepted. An answer names game and actor. Requirement 23, AC-17.

### SR-29 — major — SR-11 · §23, AC-16, AC-24, AC-29

The decision says AC-29 demonstrates that every head learns. Its reward depends only on the two binary choices, so it can exercise only an enemy model and gives movement no learning target. A v3 implementation with detached movement logits and a broken hero run update could still store the correct actions and probabilities, report correct entropy, update the value network and pass the enemy control. AC-24 counts learnings and deliberately does not judge play.

Use a small known-answer control for both output shapes. Give movement and each available binary choice independently varied targets, and require improvement from a recorded baseline or check the corresponding enabled output rows receive the expected update. Include all combinations of the two bits with availability held on. This tests the learning path without imposing a quality target on the grid game.

**Decision:** accepted. AC-29 for both sides and all choices.

### SR-30 — major — SR-8 · §20, AC-15–16

AC-15 observes the delayed reward at gRPC. AC-16 checks prepared messages but never requires this completion across the cut and phase change. A trainer that drops every pending v3 decision at a rollout boundary, or learns from one after its side has switched out, can satisfy both. Neither check requires the reward of the dropped sample to survive in the training point (0019 §2).

Carry the AC-15 identity and expected float through both halves of 0023 AC-18. In separate cases require exactly one buffer entry after an ordinary cut and none after a phase switch drops that pending sample, with exactly one Host completion and the full reward in the ended episode’s point in both cases. Assert no completion for automatic stays. Compare the exact integer half-step total before conversion, then each transmitted float rounded once. Summing three float shares of −1/3 in double precision does not give exactly −1, so use a stated tolerance for numerical sums as in 0013 AC-3.

**Decision:** accepted. AC-15, AC-16; tolerance for sums.

### SR-31 — major — SR-21 · §§24, 27–30, AC-20, AC-23

With running enabled and probability recording off, a v2 hero and a v3 hero that walked throughout can both have no run percentage. After model deletion the 0023 §22 actor flag says “trained” in both cases. The series retains the model ID and deleted name, which do not tell the player whether the run choice existed. The recording version describes the file, not the model. §30 requires a dash for the absent choice, while a present choice with no recorded data has a different explanation.

Persist the model version or supported choices per side with the series or recording and expose them with the actor metadata, or explicitly give “no data recorded” precedence for the whole probability display when recording was off. Reopen both cases after deletion and a cold restart. Include an enabled v3 choice recorded as 0%, a disabled choice and a no-decision step.

**Decision:** accepted, with the second proposal: without recording everything is *no data*. Requirements 27, 30; AC-23.

### SR-32 — major — SR-12, SR-19 · §§27–30, AC-21, AC-23

AC-21 now asks for a live run with probability recording on and off. Spec 0023 §20 always records probabilities in Run and its Save replay. Only a series has the switch. Comparing Run with Save twice would never exercise the off path. Also, the revised list of expected data omits the sound cells themselves. Correct shouter and recipient IDs and a bUnit fixture with supplied hatching can pass even if Host returns the wrong area over unoccupied cells.

Keep Run and Save as the enabled pair. Compare two otherwise identical recorded series with the switch on and off, verifying equal episode seeds, decisions and applied events, and the expected presence or absence of percentages. Independently assert the exact union of sound cells on both map and step endpoints, including overlapping footprints, an intervening block, one source losing its arcs and a jump into the middle of the history.

**Decision:** accepted. AC-21.

### SR-33 — major — SR-22 · §28, AC-25, F2

Every enemy can stay and shout for all 980 turns. The union then stays fixed after round one, so a cache that is fast only for stationary sources can pass every timed read. F2 times the cells of 50 shouts, while the expensive case is many changing unions on a page. Its fallback to the shown step alone also conflicts with §28’s per-step answer and the instruction to return a failed feasibility check to the user.

Set both speeds explicitly to 1. Use free shouts and scripted movement that keeps the game alive, and verify distinct source positions and changing expected unions on the timed pages. Make F2 cover that workload. If it fails, take the fallback back for a decision with corresponding API, navigation and latency criteria. The separate radius budgets can stay.

**Decision:** accepted. AC-25, F2; a failed F2 goes to the user.

### SR-34 — minor — SR-23 · §3, AC-2

The new hand case requires a block strictly outside the cone to hide a cell inside. The allowed boundaries are axes or 45° diagonals through the actor. In 0009’s shadowcasting scan a diagonal boundary is a quadrant edge. For an axial boundary, the nearest outside column is one off center, so at depth d its shadow begins at least 1/(2d) from the axis. Even a farther opaque cell centered on the axis at depth D extends only 1/(2D) toward that shadow, with D greater than d. There is no such crossing in these cones.

Use an open map looking right at 90° with a block at (1,2) and a visible target at (2,2). Then move the block onto (1,1) and require the target to be hidden. Use a sufficient radius and keep the independent full-view intersection check.

**Decision:** accepted. Such a case cannot exist. AC-2.

### SR-35 — minor — SR-5 · §§8–10, AC-6–7

AC-6 carries the same expected stock of 1 after recovery into the case with both prices. A running move resets recovery. Starting with 1 and paying 1 for the run suppresses the shout altogether. AC-7’s first turns are scripted runs, so they cannot also be automatic stays.

Split the expected outcomes. With stock 2, both prices 1 and a nonterminal run, the shout is made, the turn ends at 0 and there is no recovery. With stock 1 the run alone empties it and the shout is suppressed. Keep the 0-to-1 recovery case for a walk or stay plus paid shout. In AC-7 require automatic steps only in turns 2 through 50.

**Decision:** accepted. AC-6, AC-7.

### SR-36 — minor — SR-2, SR-16 · Terms, §§29, 31, AC-22–23

The accepted decision makes exhaustion follow stock, but §29 still says to show a dash when “the ability” is off. Exhaustion has no single ability switch. A series with running off and paid shouting can have exhausted enemy turns. An implementation gating that figure and the recovery fields on running alone would pass the explicit paid-shout input and comparison checks.

Tie the exhaustion figure and stock controls explicitly to the stock predicate. Check an enemy with stock 1, shout price 1, recovery every two turns and running off. If it shouts on turn 1 and begins turn 2 exhausted, a two-turn game gives 1/2 exhausted, a dash for running and editable recovery fields. Free shouting alone gives no stock and a dash for exhaustion.

**Decision:** accepted. Requirements 29, 31; AC-22, AC-23.

