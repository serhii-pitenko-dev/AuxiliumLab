# Spec review 0022

Reviewed on 2026-12-31 by gpt-6.3-astra, effort high (Codex session 01a2cce1-e07b-7870-80c1-ba23f659ae21). Findings verbatim; decisions by the Architect (Claude, effort medium).

Reviewed by: GPT-6

I found three blockers. A refused deletion can end a running variant, a late commit can interleave two experiments, and the specified automatic name can exceed both length limits. The other major risks concern keeping stages identical, recovering commands, and showing the correct comparison after progress, deletion or a rename.

I reviewed the draft against the checked-out 0021 code, the approved 0023 scratchpad text and the earlier specifications. The sequences below are deductions from those sources. I ran no builds or tests.

## SR-1 — blocker — §13, Constraints, AC-17 — A second check comes too late

The suggested check before cancellation followed by another in the transaction leaves a window. The first check finds no users of v1. A preset referencing v1 commits through the call to `SeriesDatabase.ChangeWithoutCoordinatorAsync` in `SavePresetHandler`. Delete ends v3. Its second check now refuses because of the preset. The refused command has stopped v3, which recovery can mark Failed. AC-17 installs the blocker before the command and misses this order.

Require a single protected decision covering all models before signalling cancellation, with protection through commit. Include preset writers and starts still capable of committing late. Respect the existing preset and model lock order. Avoid holding a row lock needed by a running save while waiting for that run to exit. Test both orders with a paused preset save and an in-flight stage save. Either deletion wins and use fails, or use wins and v3 demonstrably keeps progressing. Check every blocker across several variants and both model sides.

**Decision:** accepted (partly). Verified: `CancelTrainingHandler` ends the run first, `SavePresetHandler` works without the lock of the queue. Taken: one check of all models before anything is ended. Not taken: one decision held through the commit of everything. Simpler: the model of a running training cannot be used by anything, so all others are checked and deleted in one transaction first, then the running one is ended. Requirement 13, AC-17.

## SR-2 — blocker — §9, Constraints, AC-11/15 — The queue lock does not reserve a block after timeout

`SeriesDatabase.ChangeAsync` can give up while a save can still commit. `SeriesUnitOfWork.GetEndOfQueueAsync` uses visible maxima. Positions have no unique constraint and ties between trainings are ordered by id. Suppose experiment A gets positions 8–10 and its save times out. After recovery, B sees the old maximum and gets 8–10 too. Let both commit before the worker chooses, for example behind an Interrupted series. The order can be A1, B1, A2, B2, A3, B3. Each experiment was saved atomically. A single concurrent series in AC-11 cannot expose this case.

Specify indivisible queue admission even across abandoned saves. For example, serialize allocation in the database through commit for all producers, including ordinary starts and resumes. Preserve the existing Interrupted rule. Force the late commit with two experiments, then compare displayed queue places and actual worker order, including after restart and with a gap.

**Decision:** accepted (partly), major at most. Verified: a save given up after 30 seconds can still be committed, places are not unique. Taken: the promise is limited to this exception, and the order inside an experiment is tested (AC-15). Not taken: a lock in the database for all producers. The result of the case is only a mixed order of two experiments; nothing is lost or wrong.

## SR-3 — blocker — §10, AC-13 — The longest automatic name does not fit

`Training.CreateDefaultName` appends a space, `#` and the digits. `PPO enemies 150x100 b50 r10 s10 e49.99sm` has 40 characters. A typed count of 5 on that stage, short turns and a varying catch reward make this possible under 0023 even though the unused rule would give too many enemies. With ` #10000` the length is 47, with ` v10` it is 51. Skipping to the next number cannot fix the length.

Define a bounded automatic format for experiments, including how it shortens for longer ids and what happens to `m` when the enemy value is omitted. Preserve typed names. Check literal expected strings in form and Host, including an automatic child-name collision at 9999, the next number, and six or more digits. A form/Host equality check alone can accept two wrong names.

**Decision:** accepted. Verified: ` #` was not counted. The automatic name leaves out its last parts when it is too long; texts written by hand in AC-13.

## SR-4 — major — §§3–6, 9, 22–23, AC-2–8/11 — Individually valid trainings can violate the experiment

The API has no rule for resolving omissions or enforcing the declared differences. `TrainingMapping.ToSettings` calculates missing turns from each training's settings and `Training.Create` proposes missing stages. On 150×100, speeds 3 and 2, varying fixed counts 5 and 50 give 3,000 and 970 default turns. Both are valid alone. Per-variant defaulting silently changes a second condition. A client could also submit valid trainings with different marks, seeds or undeclared fields.

Require one common definition and an ordered set of allowed overrides. Require explicit stages and turns or resolve them once using v1, then validate that exact list for all. In the example 3,000 must fail for v2 and explicit 970 must work for both. Reject empty, repeated, unknown, inapplicable or incomplete rows, extra cells, conflicting overrides and per-variant common fields before saving. Exercise the real endpoint directly, including zero rows, a forbidden stage override, mixed enemy presence, invalid model side and four-decimal prices. Check field, variant and stage where applicable.

**Decision:** accepted. The request has common settings, stages and one value per variant and setting, so a variant cannot differ in anything else; the stages are resolved once with variant 1. Requirement 9, AC-11.

## SR-5 — major — §§9, 12–13, 23, AC-11/12 — A retry can fail after its experiment exists

The ordinary `StartTrainingHandler` checks the key, probes the trainer outside the coordinator, then checks again only on a successful probe. Two callers can miss the key. A commits while B's probe is pending, then B sees the trainer offline and returns an error. Reusing the handler's order does not ensure the answer required by AC-12. A late commit can also surface as a name conflict before the retry recognizes its key.

Define one experiment key independent of training keys and membership, and a stable replay answer such as experiment id, name and seed. Resolve concurrent attempts with the same key before reporting availability or name errors. Test the held probe, lost commit reply, retry after v1 was renamed or deleted, identical key at the ordinary endpoint, and the key's lifetime after the last deletion. While the experiment exists, a retry must never fill a gap. If deletion frees the key as in 0013 AC-19, a delayed automatic retry can recreate an experiment just deleted in another tab. Decide explicitly whether to retain a deleted-key record to prevent that, and test that order.

**Decision:** accepted (partly). Taken: own keys, the key is looked for again before other errors, no gap is filled. Not taken: a record of deleted keys. After a deletion the key is free as in spec 0013, AC-19; a form repeats only while its own answer is unknown.

## SR-6 — major — §§1, 9, 12–13, AC-1/12/16–17 — The browser can duplicate a whole experiment

AC-12 starts with a reused key. It passes if the UI creates a fresh key on every click. After a lost successful response the user could toggle the switch, edit a cell and retry, starting another batch. A subsequent refusal cannot settle the first attempt.

Extend the existing `RepeatableStart`, `CommandSender` and form rules to experiments. Keep the payload and key fixed across bounded retries and manual retry, lock the switch and edits while unresolved, retain the unknown outcome and navigate once after confirmation. Check a dropped response followed by 503 and eventual success, double click, and leaving the page. For Stop/Delete, reconcile an unknown result by reading again without automatically repeating the destructive command.

**Decision:** accepted. Requirement 9, AC-12; stop and delete read again and send nothing twice (13).

## SR-7 — major — §§12–13, AC-15–18 — Stop and Delete need a failure boundary

A run ends outside the database transaction. If Host dies after cancellation but before deleting v3 and v4, recovery can fail v3 and start v4. A loop of ordinary cancellations also lets the worker start v4 between calls or leaves partial deletion on failure. AC-15 covers a crash during normal play only. AC-16 allows either result for v3 without identifying which saved end wins.

Define when the command takes effect. Hold off the worker's next choice across the operation, re-read terminal states after the run drains, and commit all removals, gaps and parent cleanup together. Keep a natural completion or failure already committed at the Stop decision. Specify pre-commit interruption under 0013 recovery, committed-but-unacknowledged success and how each is reported. If Stop must survive a crash before deletion commits, it needs durable intent. Check both crash points, a late trainer save, Stop while entirely queued and individual cancellation racing the last deletion. Verify the dialog explains that membership can change before confirmation.

**Decision:** accepted (partly). Taken: waiting variants are deleted first, in one transaction, before the running one is ended, under the one lock; the natural end wins; the states after a crash are fixed. Not taken: everything in one commit, and a saved intent to stop. The order makes both unnecessary: no waiting variant can start after the first step, and what can be left is one failed training. AC-16.

## SR-8 — major — §13, AC-17/18 — Deletion affects consumers outside the experiment

`CancelTrainingHandler` preserves the last model names in ended series and trainings and calls `LiveRunKeeper.NoticeDeletedModel`. Deleting the experiment by cascade alone can pass AC-17 while losing those names or leaving Save enabled for a live run. A Stopped or Interrupted series still needs its models.

Carry over 0013 §11 and 0014 §20 for every affected model. Test an ended series using models from two different variants, a renamed opponent in an ended training, a live run before and after Save, and stopped/interrupted blockers. Check names, ids, recordings and subsequent Save behavior after deletion, and no deletion notices on refusal.

**Decision:** accepted. Requirement 13, AC-18.

## SR-9 — major — §§3–4, 6, 16–17, 21–22, AC-5/24 — A model can change an undeclared radius

Let enemies learn. Set common hero radius 7, vary only the hero brain, choose GoRight and models of radii 3 and 5. Sending 7 to all fails `ModelChoice.GetVisionRadius`. Taking v1's saved radius as common after deleting GoRight invents a common value. With no radius row the table also has no specified place to show the differences. With a fixed model, adding a radius row can leave every cell locked.

Define model id and side as part of brain identity. Treat model radius as a derived value, show it beside the brain even without a radius row, and apply the editable common radius only to simple brains. Define when radius can be added, how changing back restores an editable value, and the fallback if no simple brain survives. Test both opponents, both row-addition orders, model-only survivors, a mismatching explicit radius and a deleted model on copy. Mark only the affected choices for replacement.

**Decision:** accepted. The radius of a model is shown with the brain and is no setting; the common one counts for simple brains. Requirements 4 and 21, AC-5, AC-24.

## SR-10 — major — §§1–6, AC-1–3/6–7 — Hidden rows and stale proposals can change the active form

AC-1 toggles without edits. Turn variants off, change the enemy way, set its value to zero or change who learns, then switch back. Keeping the old table conflicts with removing inapplicable rows. A delayed v1 proposal can also overwrite the ordinary table or a typed count after the switch. Today `TrainingForm.HasEnemies` depends on the very value that becomes disabled.

Specify which common values and stages are active in each mode. While off, ignore all variant data for validation, naming, proposals and sending. Reconcile retained rows on common changes, report removals, and define how to turn enemies off while their value varies. Bind proposal replies to the mode, effective v1 settings and stage edits under 0023 §1. Test changes away and back with a delayed answer, an invalid hidden cell, and a typed count equal to the old calculation.

**Decision:** accepted. Requirements 1 and 4, AC-1.

## SR-11 — major — §§5–6, AC-4/6–7 — The range checks can pass with wrong calculations

AC-6 checks only enemy count. A form can use v1 for every other column or combine extrema that never occur together. With 100 turns, pairs (speed 1, step penalty −1) and (speed 2, penalty −2) both cost −0.01 per step. Independent ranges suggest −0.02 to −0.005. The same issue affects 0023's hit-cost example and room limit. AC-7's generic “too many steps” can exercise only one limit.

Calculate each variant and learning side first, then summarize. Show which variants fail a typed count shared by all. Check the example, a hit price of −0.005 with speeds 1 and 2 at 100 turns (worst costs −0.5 and −1), both sides, a stage without enemies in a training with them, and no-enemy rollouts at 1,000 turns with speeds 1 and 2 (3,000 and 6,000 steps per game, 5 and 2 games). Test the 20,000 and 100,000 limits separately. On 10×10, d=9, typed 9 fits at 0% blocks but exceeds 8 at 20%. Conversely a valid typed override must suppress an excessive calculated count. Test these in UI and Host.

**Decision:** accepted. Calculated per variant and side first. Requirement 5, AC-6, AC-7.

## SR-12 — major — §§13, 15–17, 22, AC-18–20 — Gaps make the state and denominator ambiguous

After Stop leaves one completed and one failed training of four, “2 of 4 ended” implies two still to run. Deleting the sole started variant while the others wait leaves no evidence in §22 of whether it ever started. Between variants there can be ended and waiting rows without a runner. `Training.Start` also precedes `StartFirstStage`, so a Running row need not have a current stage.

Define counts over surviving trainings, keep the original count and missing numbers separately, and give explicit states for all waiting, all terminal and mixed survivors. Show the state before stage 1 without inventing stage 1. Test all failed, only waiting after deletion, between runs, stopped with gaps, and one survivor. Check the same counts, available actions and failed suffix on list and detail.

**Decision:** accepted. Requirements 15 and 17, AC-19.

## SR-13 — major — §§14–20, 23, AC-18–23 — A comparison can mix two moments

Reading v1 while running and v2 after the handoff can show two runners, give a wrong time estimate or miss the final best result. A delayed poll can resurrect deleted rows. The static mixtures in AC-19/20 do not exercise either failure. Existing `TrainingReader` uses snapshots, but ten separate calls each get their own.

Require one consistent read of membership, settings, progress, point counts and results per experiment response. Match in-memory time by training and stage as `RunningTimeLeft.Find` does. Specify polling through queue gaps, a final read, refresh after commands, stale-answer rejection, 404 after last deletion, and retention/retry after 503. Hold reads across handoff, deletion in another tab and page change. Verify sort order, highlights, links and buttons after refresh. Give paging a stable newest-first tie-break and check page shrinkage.

**Decision:** accepted. One answer read at one moment. Requirement 16, AC-29.

## SR-14 — major — §§17–18, AC-20 — A full training can have the threshold flag

`Training.FinishStage` and 0013 §3 set `ThresholdNotReached` even when the second miss is the last stage. A 3/3 training with that flag qualifies for best by §18 but could be labelled early and excluded by §17. A joint training cannot end early for threshold at all (0014 §19), so AC-20's “same” fixture cannot apply literally.

Use Completed plus finished count equal to total for full eligibility. Call it early only when some stages were skipped. Count only Reached, NotReached and Finished stages. Test a flagged 3/3 against a normal 3/3, a 2/3 with a higher rate, and a failed training with a still-Running stage. For joint training use distinct winners by side and no early case. Define success sort direction, tie-break, missing values and which groups stay last when toggled.

**Decision:** accepted. Verified in `Training.FinishStage`. Requirement 18, AC-20.

## SR-15 — major — §§17–18, AC-20 — The metric can select the wrong winner

`StageOutcomes` and `SavedStage.ToProgress` count hero steps only on exits, even when enemies learn. “Won episodes” next to catch success can imply steps to a catch. A completed stage can have 100% catches and no average. `Format.Percent` displays one decimal, so 332/997 and 333/1,000 both show 33.3% although 333/1,000 is higher.

Label the average as hero steps to exit and use a dash for zero exits. Rank and tie on the underlying shares. Give AC-20 independent counts for a last finished stage with over 1,000 episodes whose earlier outcomes, final chart point and next partial stage all differ from the latest window. Check a short window, zero wins, a rounded tie, true equal shares and loss of the highlight after one eligible training is deleted.

**Decision:** accepted. Verified in `StageOutcomes`. The column is called *Steps to the exit*, exact shares are compared. AC-20.

## SR-16 — major — §§6, 15–18, 21–22, AC-8/21/24 — Declared rows and actual differences diverge

Equal rows are allowed. A block row of 20, 20, 30 survives deletion of v3, although both remaining trainings used 20. A warning based on row presence now says they played under different conditions. Different positive enemy rules can also round to the same count in every untyped stage. Treating that as “no effect” could instead reject two allowed variants.

Keep declared rows for display and copying. Base the conditions warning on actual differences among survivors and specify how to describe distinct rules with identical effective counts. Reserve §5's hard error for no applicable calculated stage. Test equal values, rounding, last distinct value deleted, and two distinct trained models of the same radius. Copy survivors in original number order regardless of sorting, number the new experiment consecutively and define the initial common value restored when a copied varying row is removed. §22 stores no pre-edit value for it.

**Decision:** accepted. The remark follows the real differences of the remaining variants. Requirements 3, 5, 18 and 21, AC-21.

## SR-17 — major — §19, AC-22 — The last stage has no whole-training estimate field

`LearningPace.GetTimeLeft` returns null `TrainingSeconds` whenever there are no waiting stages, even with a known `StageSeconds`. Using only the former shows “not known yet” throughout every single-stage experiment. With no completed variant, using remaining time as the whole duration also undercounts each waiting training by the elapsed time.

Define R as whole remaining seconds, falling back to stage seconds on the last stage. Specify Finishing with and without a numeric remainder. Use `R + waiting count × D`. Let D be the mean duration of surviving Completed trainings, including early completions, or elapsed + R if none. Exclude Failed and deleted rows. Round only the final value. Check a last stage with 120 seconds elapsed, 60 left and two waiting, giving 420 seconds, plus stage reset, Finishing and no runner.

**Decision:** accepted. Formula of the finding taken over. Requirement 19, AC-22.

## SR-18 — major — §§10, 20, AC-23/27 — Renaming can hide or falsify chart identity

`ChartTexts` already preserves the last 16 characters, so AC-23's 50-character case passes without any variant handling. Rename v10 to “Trial v2” and `ShownTraining.Take` and `ChartLine.Create` use that text. A legend can attribute the result to the wrong variant. Also 100 target episodes can produce just one point. Under 0019 §14 it is drawn as a dot.

Derive the visible variant number from membership independently of mutable text, retaining training id, side and plain-text rendering. Test a misleading rename, gaps, a sorted source table, zero-point and failed-with-points variants, and a deletion between click and load. Check the actual legend and tooltip after reload, ten joint trainings with both sides, and the old single-training link. Let AC-27 verify each plotted series against its points, including a single dot.

**Decision:** accepted. Verified: the names in the charts keep only the last 16 characters. The saved number is shown in addition. Requirement 20, AC-23, AC-27.

## SR-19 — major — §§7–8, 11, AC-9/10/14/27 — The comparison needs an independent check of what ran

AC-4 checks storage. AC-14 allows testing only v1 against a standalone training. A worker that applies v1's settings to every member would pass. AC-27 still sees two completed runs. Also 0013 §6 guarantees equal maps given equal settings, seed and actions. It gives no guarantee of identical trained models. `TrainingGames.NextEpisode` advances on starts, including games discarded at a stage boundary. Configured totals are targets and actual totals may overshoot or stop early.

Compare each of two deliberately different variants with its own independently specified standalone request. Script actions that expose the difference, for example a blocked move with prices 0 and −0.005. Assert the expected reward difference at the trainer and unchanged common settings, first maps and seed. Include a later stage with discarded starts. Compare deterministic outputs only, excluding elapsed time, ids and model quality. Label the sums as targets, explain later map alignment by started episode numbers and check the maximum target of 100,000,000 across ten variants.

**Decision:** accepted. AC-14 compares two different variants, each with its own ordinary training; episodes are called *at least*; the tooltip promises maps by episode number, no equal models. The sum for ten variants fits in 64 bits and needs no criterion of its own.

## SR-20 — minor — Scope, §§14–16, 21–24, AC-19/24–26 — The scope table and checks omit deliverables

Part C ends at 20, leaving Start similar and the data, API and documentation work unassigned. Directly visiting a page can pass without a working menu link, and AC-26 covers only the input table. AC-25 does not identify a migration fixture.

Assign §§21–24 to parts. Verify menu-to-detail and post-start navigation, common settings and stages after deleting v1, both tables with long names and keyboard access, and tooltips including the seed and success explanations. Use a pre-0022 database built through 0023 with non-default prices, typed and calculated counts, existing points, models, keys and a queued training. Verify null membership through old list/detail routes, preserved data and replay of the old key.

**Decision:** accepted. Scope table, AC-24 to AC-26.

## SR-21 — major — Dependencies, §§4–5, 10, AC-25 — The checked-out queue does not enforce 0023

The request fixes 0023 before 0022. In this checkout `specs/queue.md` lists only 0019 and 0021 for 0022 and has no 0023 row. That file controls eligibility and branch dependencies. Approval here alone could make 0022 eligible without the required settings or migration.

When integrating the approved scratchpad work, verify the target queue contains 0023 before 0022 and records it as a dependency. This observation is limited to the checked-out queue. A pending queue change in the other session may already address it.

**Decision:** accepted. The queue row of 0022 gets 0023 when both specs go into the repository (after the merge of 0021).

