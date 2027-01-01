Reviewed by: GPT-6 (Codex)

I found one blocker and 18 other findings. A proposal can compute turns for the wrong number of enemies. The next-move panel can miss a move that Host has already played. The main additional risks are loss of typed values, retries across the upgrade, reward precision and tests that can pass without exercising the intended behavior. This is a static review of the draft and repository code.

## SR-1 — blocker — Requirements 1–3, 5, 7 and AC-2–5, AC-11 — Proposals lack the effective counts

`TrainingForm.GetQuery` sends the common rule, speeds and distance. It cannot send overrides or block share. `NeedsProposal` suppresses a calculated count above 50, and `ProposedStagesQueryDtoValidator` rejects it. Restoring typed values after the answer leaves `ProposedStages.GetDefaultTurns` based on the old counts. On 150×100 with speeds 3 and 2, five enemies allow the proposed 3,000 turns. A typed 50 allows only 970. In the other direction a 0.5% rule gives 75, although a typed five on that row makes it valid. The GET, a POST with omitted turns and a POST with omitted stages take different paths through `TrainingsController.ProposeStages`, `TrainingMapping` and `Training.Create`. An omitted list with fixed 10, distance 9 and 20% blocks fails on the proposed 10×10 enemy stage even though 30×30 fits.

Specify which calls validate room and how Host obtains the effective values before calculating turns. For example, give automatic proposals the positional overrides and block share, explicit proposals no overrides, and both starts the same per-stage calculation. Distinguish proposed turns from user-entered turns, which spec 0021 §23 forbids silently lowering. Check all paths above through HTTP and the form, including reset, a failed proposal preserving the table, and the existing 20,000-step limit per learner.

Decision: accepted (partly). Verified: `GetDefaultTurns` uses the common rule, and `GetQuery` has neither block share nor single numbers. Taken: one effective number for every calculation, block share in the proposal, stages that do not fit are left out, all start paths in AC-5. Not taken: automatic proposals with the typed numbers. `TrainingForm.AreStagesChanged` already stops automatic proposals after any change of a row; a typed number is such a change, so no proposal has to know it.

## SR-2 — major — Requirements 1–4 and AC-1–3, AC-6 — An obsolete proposal can erase a typed number

`TrainingForm.FollowSettingsAsync` allows further settings changes during a read. `SetStages` replaces the rows on every answer. A 30×30 proposal at distance 5 has enemy rows for 10, 20 and 30. Type in the last one, change distance to 10 and back to 5 while the first answer is pending. The intermediate answer has one fewer row. Carrying values by position from each preceding answer loses the last override even though the final settings are unchanged. Changing mode can also insert a first row without enemies.

Apply only the current answer. Define what happens when the final list shrinks or a position becomes inactive. Keep inactive values in the form only, exclude them from validation, the name and the submitted DTO, and restore on reactivation. Define whether *Add below* copies an override and give reset a distinct control so focusing the field to edit it is safe. Test the delayed sequence, equal-value typing through the actual input, clearing, mark off/on, duplicate rows and the exact submitted values for both *Run* and *Start series*.

Decision: accepted (partly). The late answer is a real risk: rows are replaced on every answer. Now an answer is dropped when rows or settings have changed. Carrying numbers over by position is removed from the spec, because no automatic proposal runs with a typed number. Inactive numbers, *Add below* and the tests are taken.

## SR-3 — major — Requirement 5 and AC-7–8 — The proposed and editable sizes share a minimum

`TrainingLimits.MinWidth/MinHeight` govern both the query validator and the clamps inside `ProposedStages.Create`, including the extra hero stage. The two sets of form fields also use the same options. Changing just the constants gives a 2×1 introductory stage and a 13×3 first stage for 50×10. A query for 2×1 can yield zero ordinary stages. *Start similar* currently copies the largest stage into the proposal fields even when it would now be below their minimum. AC-8's 1×101 already fails on width.

Expose separate bounds. Keep the 10×10 clamps, introductory stage and proposal input limits. Specify a valid helper size for a copied small training without changing its rows. Check 2×101, 2×100 and 150×1 independently, reject 9×10 and 10×9 proposals, and compare the full 50×10 proposal and a default start with the old rows. For the real 2×1 run assert the actual size, at least one learning and a usable model. A successful response alone could hide substituted dimensions.

Decision: accepted. Verified: `ProposedStages` and the query use the same constants as the stages. The proposal keeps 10x10 as its own limit. AC-8 corrected (1x101 fails already on the width).

## SR-4 — major — Requirements 4, 6–8 and AC-10–13 — The distance precondition changes existing starts

Today only training requires `d < W`. `EnemySettingsDtoValidator` and `EpisodeSetupValidator.Validate` allow 1–100 for generated Run, series and presets. At 2×10, d=3, no blocks, the proposed expression gives 4. In a central row there are 10 eligible cells and the exit is already too close to count. At 2×1 with default d=5 the expression is negative. The formula assumes the exit is always far enough. “Requests of today stay valid” also conflicts with rejecting newly over-limit requests.

Explicitly require `d < W` on all new generated setups with enemies if that is the intended breaking change. Otherwise define a separate calculation for narrow maps. Restrict compatibility to requests satisfying the new rules. Test all four entry points, omitted distance, tall maps, and zero enemies. Limit AC-12 to legal distances with positive capacity. At 3×1, d=2 passes distance but leaves no room. For the zero row of AC-11 accept an unmarked stage without an override, never a typed zero. Preserve the last-preset deletion rule of spec 0005.

Decision: accepted (partly). Verified: Run, series and presets have no rule *distance < width*. Not taken: adding it there, a needless new refusal. Instead the formula is extended to a distance of the width and more, never below 0, and counts the worst row of the exit too; exact without blocks in 1,848 of 1,848 cases. The other points are taken.

## SR-5 — major — Requirements 4, 7, 9 and AC-7, AC-13 — Old work needs protection at execution and on retry

`Series.Resume` checks threads, but `EpisodeRunner.RunAsync` validates every episode, including those started by `TrainingGame`. Putting the new rule there can accept a resume and then fail every episode. Separately, both POST controllers validate before the start handlers look up the request key. A start committed before upgrade can lose its response. Repeating the identical request after upgrade could now get 400 for room despite an existing job, contrary to spec 0005 §18 and 0013 §22.

Apply the new admission checks only to new work. Preserve recovery of an existing key for a formerly valid request. Migrate actual queued series and trainings and a stopped series with episodes left. Assert valid new results, unchanged settings and the new counter for the queued training. Retry each original key over HTTP, including with the trainer offline, and expect 200, the original identity and no duplicate. The same setup with a fresh key and services available must fail. Check the old preset's field error and refused re-save too.

Decision: accepted. Verified: `EpisodeRunner` validates every episode. The check runs only for new work, after the lookup of the request key.

## SR-6 — major — Requirements 7–9 and AC-9–11, AC-14 — The block discount can overstate or understate available space

For `1 ≤ d < W` the table arithmetic checks out. Without blocks the worst row excludes at most `min(H, 2d−1)` rows in the first d columns. The exit removes one more cell, and every other candidate is reachable. On one row `ChooseBlocks` must reject every block. With more rows it tries to place `floor((W×H−2)×s/100)` blocks while preserving a four-direction path. `FindEnemyCells` then checks eight-direction reachability with the exit closed. Neither operation discounts just the eligible cells.

On 3×3 with hero (0,1), exit (2,1), d=2 and 50%, the formula allows one. Three blocks at (2,0), (2,2), (0,0) leave zero candidates. At (0,0), (0,2), (1,0) they leave two. Both preserve the middle path. Describe the proposed limit as a cap on requests and warn that actual placement varies. Check the live form updates when size, distance and block share change. For nonfixed rules, adapt the largest-value hint from spec 0021 §22 to the new cap. `EnemyAmount.GetLargestValue` assumes 50. For example, on 10×10 at d=9 and 20% blocks the limit is eight and the largest percentage is 8.49%, even though 8.50% is below 50%. Use these layouts or equivalent fixed seeds as independent checks. For AC-10 inspect candidates before `Take`, since 12×12 at d=1 has 142 candidates but only 50 can be requested. Compare seeded placements and order with pre-change expectations to protect the random draws.

Decision: accepted (partly). The formula stays as a cap on requests, now said clearly; a map can have more or less room (requirement 9 counts it). Largest value for the rules, AC-10 before the cut to the number, and stored maps are taken. The two 3x3 layouts are not separate tests: AC-14 checks real maps with fewer enemies.

## SR-7 — major — Requirement 9 and AC-14 — Started games and the last 1,000 are both wrong denominators

`TrainingGames.PlayAsync` can end an episode, start another and even end it without a learner decision in the same call. `TrainingRun` can discard unfinished games at stage end. `TrainingGame` currently ignores the initial map, `Learners` omits nonlearning enemies, and `StageOutcomes` evicts old results for most figures. Replaying the first N seeds for N endings can include the wrong games.

Count placed enemies from each actual initial state, compare against that stage's effective count once in `End`, and persist the cumulative count in the same progress transaction as ended episodes. Check over 1,000 endings with different early and late rates, an unfinished shortfall, simultaneous endings, a nonlearning enemy side, no enemy decision, and a typed count different from the rule. Compare by ended episode identity. Verify running progress and the last committed pair after failure or restart. Distinguish no games yet, measured zero, no enemies and unavailable historical data.

Decision: accepted. Verified: `TrainingGame` ignores the first state. Counted once at the end of a game against the effective number, saved together with the number of games.

## SR-8 — major — Requirements 10, 14 and AC-6, AC-19 — A saved price can disappear on read and copy

Host's `TrainingMapping.ToDto(decimal?)` uses `RecordingMapping.WithoutZerosAtTheEnd`, which formats with `0.##`. The UI's `TrainingTexts.GetReward` independently uses `0.##`. Reusing either loses −0.0001. A direct database assertion stays green while *Start similar* can start a training with zero penalty.

Require four-place precision throughout this field's options, entry, storage, detail response, display and resubmission. Round-trip distinct −0.0001 and −0.005 through a joint training, restart, GET, rendered page and copied POST. Keep the two-place checks for other rewards and verify switching modes omits an inactive setting, including explicit zero on a nonlearning side being refused.

Decision: accepted. Verified: `0.##` in `RecordingMapping.WithoutZerosAtTheEnd` and `TrainingTexts.GetReward`.

## SR-9 — major — Requirements 11–14, 23 and AC-15–18 — Preserve the cause until the right decision closes

`World.CheckEntry` already distinguishes wall, exit and enemy. `Episode.Apply` collapses them to `Blocked`. `TrainingGame.OnStepAsync` ignores the step and `LearningActor.Open` stores only the action and steps left. At `TrainingGames.Complete` another actor can have moved, including the enemy that originally blocked this one. Inferring a wall from the current cell, latest step or next observation can charge the wrong actor or lose the terminal hit. Changing `Blocked` itself changes the input in `ModelInput.Write`.

Require the wall fact from the applied move to stay with that game's and actor's open decision. Preserve existing observation, hero-only blocked statistics and enemy collision counts. Test an enemy blocking another and then moving away, interleaved games reusing IDs, several pending actors ending together, and a hit followed by a catch with the catcher bonus. Include a multi-speed *stay* that pays all remaining step shares but no hit. Check the persisted point too. One hit at −0.005 by one of two placed enemies changes their episode mean by approximately −0.0025, including a placed enemy with no decision. Preserve the existing exclusion of games with no placed enemy from that side's reward denominator.

Decision: accepted. Verified: `World.CheckEntry` knows the wall, `Blocked` hides it, `TrainingGame.OnStepAsync` ignores the step. The cause stays with the open decision.

## SR-10 — major — Requirement 12 and AC-18 — A real connection alone cannot establish the expected buffer

`TrainingOverGrpcTests` uses a scripted server. In the actual Python trainer `Learner.wait/complete` ignores waiting or dropped decisions, a final group below the learning threshold is discarded, and `rollout.to_buffer` groups by game and actor. The buffer is cleared after learning. Comparing in message order is invalid. Comparing only the rewards that happen to arrive also passes if the price is lost before Host calculates them.

Specify a test-only observation of the real buffer before training, leaving production Python and the protocol unchanged. Use a qualifying rollout for both sides, for example `BothAtOnce`, and require known hits and non-hits on both. Match by side, game, actor and decision ordinal, check cardinality and compare independent expected sums rounded once to the transmitted float. Verify a missing hit, missing decision or wrong side would fail. Distinguish deliberately dropped decisions in alternating phases.

Decision: accepted (partly). The weakness of AC-18 is right. Not taken: observing the buffer of the running trainer from outside, which needs a hook in production code. Two tests that meet at the one field `reward` prove the same: Host over gRPC with calculated values, Python from the message to the buffer.

## SR-11 — minor — Requirements 13–14, 23 and AC-20, AC-32 — Existing examples become misleading

`StartTrainingPage.razor` states what an exit or catch halfway through the episode gives. `HalfwayReward` and `HalfwayCatchReward` assume zero hits. The proposed worst sum is only the hit component for one actor. Also, the existing trainer reports gamma in `learning_parameters()`. There is no gamma field in `TrainingSettings`.

Label the halfway examples as assuming no hits and the bound as the maximum wall cost per actor, excluding step and end rewards. Check both sides, zero, edited speeds and removal of the longest stage. Correct the scope note to describe gamma as reported by the trainer.

Decision: accepted. The examples say *without hits*; the note about gamma is corrected.

## SR-12 — major — Requirements 16–18, 22 and AC-24–25 — Last steps cannot reliably answer the next-move question

`StepRangeDto` supports forward and backward reads for `actor=hero`. The draft extends only the last-steps query. After a jump `EpisodePlayer.JumpAsync` typically fetches 30 preceding steps and fewer than 70 following ones. With 11 enemies at speed 10, the hero's next step can be 111 steps later. That first page contains neither the next move nor proof that it does not exist. Paging forward through all other actors at playback speed also defeats the bounded reads.

Require forward filtering for any actor on both sources, e.g. from shown+1 with take=1, or an equivalent indexed lookup. Preserve global numbering, total across all actors, ascending API order, exclusive before, inclusive from and the hero alias. Take the actor index, steps and total from one published snapshot as `ViewedEpisode` does today. Test a jump across this gap with bounded requests, including a first later move lacking data followed by one with data. The panel must name the first move and report its missing data.

Decision: accepted. Verified: `StepRangeDto` filters only for the hero. Forward and backward for any actor, one bounded read.

## SR-13 — major — Requirements 15–18, 21 and AC-24–26, AC-30 — Late reads and the last live move have no ordering rule

`HeroSteps.ReadAsync` can outlive cancellation of its waiter. An old answer or failure can replace the journal or panel after a switch, seek or new episode. A live read can see no next step, Host can append the selected actor's final move and end, and a progress poll can report completion before the old empty answer arrives. Stopping reads then permanently hides the final move. A paused player also need not refill its normal window.

Bind results and failures to the episode, selection and applicable shown step. Invalidate stale reads even on a cached move. Recheck an empty answer against the final published total before declaring no later move. Specify refresh while paused and distinguish a failed read from absent data. Test delayed success and failure across A→B→All, backward seek and episode replacement, and an empty response delivered after completion, stop or failure. Check both final outcomes, with and without a later move, without advancing the map.

Decision: accepted. Answers belong to actor, shown step and episode; an empty answer is asked again after the end. New AC-33.

## SR-14 — major — Requirements 15–16, 18, 21–22 and AC-24–26 — Actor identity and model history must exist without a step

`MapGenerator` assigns IDs after blocks, ready maps allow arbitrary positive IDs, and enemy numbers are ranks by ID. An enemy may never act. `FoundRecording`, `Recording` and `RecordingKeeper` currently carry the radii but no brain information. A null probability list cannot distinguish Chaser from a trained enemy in a v3 recording. Checking today's model catalogue gives a false reason after deletion and can break cached viewing during a database outage.

Expose the actual roster and historical brain flags independently of step items, including at step zero. Read the flags with the recording from the series settings and retain them in the viewed episode. Define the selector key, malformed and unknown actor responses, and behavior before a live map exists. Test both HTTP sources with sparse IDs, a block ID, an absent enemy, a known actor with zero moves and a trained enemy opposite an untrained hero. After deleting the model, reopen the recording with an empty cache, then read the cached episode with the database unavailable. Define message precedence for no model, no later move, pending and a missing list. In AC-26 an old trained move has no numbers.

Decision: accepted. Verified: the recording answers have no brains. The list of the actors comes from the settings of the series. Order of the reasons fixed.

## SR-15 — major — Requirements 15–17 and AC-24, AC-30 — The sparse journal fixture is unreachable

`Episode.CreateActor` gives every enemy the same speed. With three enemies at most three other actors move between consecutive moves of a selected one, at most 30 intervening steps. A three-enemy test can pass without ever crossing the 100-step boundary. `JournalList.razor` also assumes 26-pixel rows and `app.css` clips overflow with an ellipsis. All nine numbers may be present in markup yet invisible.

Separate the ordinary fixture from one with at least 11 fast other actors actually using their steps. Assert the observed gap, request ranges and retained page bound after scrolling, switching and eviction. Check the nine labeled values and action mark in a real scrolled journal, including long coordinates, switching to *All*, catch-cell selection, an empty cell, no enemies and opening a second recording.

Decision: accepted. Right, 3 enemies never leave 100 steps between two moves. A second episode with 11 enemies of speed 10. Whether all numbers can be read is checked in the browser (AC-30).

## SR-16 — major — Requirements 17–20 and AC-21–23 — Equal runs can both draw from the wrong distribution

`TrainedModelDecisionMaker` currently passes double softmax values and one actor-specific random draw to `ActionDraw.Choose`. `EpisodeRunner.DecideAsync` returns only the action. If both paths start sampling rounded percentages, or both consume an extra draw, AC-22 still agrees. A single fixed-output step also misses one reused array overwriting earlier steps.

Require an immutable copy of the displayed values from the same evaluation, preserving the original draw. Freeze the v4 and API order as up, down, left, right, stay, up-left, up-right, down-left, down-right. Check independent pre-change expected actions with a draw between raw and rounded cumulative boundaries, successive different outputs, multiple enemies and parallel episodes. Compare live, saved and reloaded values by step and actor. Test half-up directly at the rounding boundary. Nine percentages rounded to the nearest integer can total 96–104, since the total error is at most 4.5 points and integral. Extreme finite logits can also underflow to zero in `Math.Exp`. Keep the requested `<1%` display without claiming zero is impossible.

Decision: accepted. Draw from the exact numbers, compared with stored episodes of before. The sum is 96 to 104, not 95 to 105; the claim that 0 is impossible is removed.

## SR-17 — major — Requirements 20–22 and AC-27–28 — Version and wire shape need independent fixtures

`RecordingFormat` writes recording version 3 and ready-map version 2. Its switch accepts 1, 2 and the current constant. Raising the constant alone drops 3. Constructor parameters are required by default, null properties are not generally omitted there, and a plain `byte[]` can serialize as a Base64 string. A matching writer and reader can round-trip the wrong wire format. The full recording and paged steps also use separate DTOs.

Explicitly retain v3 and ready-map v2. Specify absent versus explicit null in stored v4, and disallow probabilities being surfaced from v1–3. Assert raw stored JSON has a nine-integer array or no member, and raw full and paged HTTP responses have arrays or null. Use fixed pre-upgrade bodies, including v3 enemies and diagonals, and hand-authored mixed v4. Check null elements, fractions, wrong lengths, range, string/base64, missing existing required fields and unknown versions through the damaged-recording error path, including starting from a recording step.

Decision: accepted. Version 3 stays readable, ready maps stay version 2, the saved JSON itself is checked.

## SR-18 — major — Requirements 10, 20 and AC-7, AC-19, AC-27 — Migration can change the meaning of absence

`SeriesMapping` uses an all-null optional recording group. `TrainingMapping` does likewise for enemy rewards. A blanket backfill of false or zero populates previously absent groups. Old series with recording off can appear configured, and hero-only trainings can acquire enemy rewards. AC-27's new on/off series do not exercise migration. `SaveLiveRunHandler` starts another series with fresh recording settings, so a saved run also needs explicit opt-in.

Migrate absent groups as absent. Set false for existing recording settings and zero only on learning sides. Check old off, filtered-on, stopped and queued series, both single-side trainings and joint training after reload. Resume and inspect actual new recordings, including an old series mixing v3 and v4. Verify the checkbox default, disabling recording, *Start similar*, a retry after the batch setting changes and a saved live run whose step values match the original.

Decision: accepted. Missing groups stay missing in the migration. A series saved from a run gets the setting switched on.

## SR-19 — minor — Requirements 20, 23 and AC-29–32 — The memory comparison can measure no probability data

Spec 0008 §5's waiting-byte rule has separate save and pause effects. A fixture already above the threshold without probabilities proves neither increment. “Largest usual setup” can use brains with no model or end almost immediately. A nine-byte payload also says little about per-step allocations or data retained with the checkbox off.

Use the same recorded steps with the threshold strictly between the two UTF-8 sizes. Observe both save initiation and, with a held save, suspension and resumption of new starts. Keep oversized single recordings valid. Fix models on both sides, seed, threads, setup and measurement interval for the paired report. Verify matching moves, 100 recordings, actual step and list counts, and report database bytes and Host peak memory separately. Include the changed tooltips and glossary definitions in the review checklist, preserving the hero-only figure.

Decision: accepted. The threshold lies between the two sizes; the measurement has a fixed setup with models on both sides.
