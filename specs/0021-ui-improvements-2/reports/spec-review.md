# Spec review: 0021-ui-improvements-2

Reviewer: ChatGPT in the Codex review session (gpt-6.3-astra, effort high, from its session record; it named itself GPT-6). Round 1, 2026-12-27. The findings are verbatim; their requirement and criterion numbers are those of the reviewed draft.

## Summary of the reviewer

**Summary.** I would hold approval. The merge gate can reuse a pass after a test fixture changes, a skipped heavy case can still be green, and the proposed selection flow can delete rows outside the intended snapshot. The enemy setting needs a wire and storage contract, especially for zero and multi-stage trainings. The current API omits requested thread counts after a run starts, and training points lack the timing detail needed for estimates. Findings below distinguish current behavior from suggested decisions. This is a static review of the supplied draft, repository and cited documentation. No builds, tests or timings were run.

## SR-1 — blocker — §§39–40, AC-50–51. A real test input bypasses the gate

`engineering/full-tests.ps1` excludes all of `specs/` in `$untested`. Yet several test projects copy `specs/0009-actor-vision/vision-cases.md` and `specs/0012-go-right-brain/brain-cases.md` as fixtures. For example, `tests/Shared/BrainCases.cs` reads the latter. After a pass, editing just an expected answer can leave `affected` empty, `check` green via the ancestor, and `merge` on its documents-only path. The whole of `engineering/`, including the gate itself, is also exempt.

**Change.** Classify build/test inputs before document exceptions in all three paths. Include gate-affecting scripts or version their verdicts. In a scratch branch change each fixture alone after a pass and require affected consumers to run and check/merge to refuse stale coverage. AC-50's “after none … is a merge possible” also contradicts the current pure-prose exemption. Specify whether to preserve that exemption and distinguish “affected creates no verdict” from “no earlier verdict covers this tree.”

**Decision:** accepted (partly): the table files that tests use count as code, and AC-50 no longer contradicts the exemption for documents. Checked: both files are linked by test projects and `$untested` covers all of `specs/`. Not taken: a new run after a change of the scripts in `engineering/`. They change no result of a .NET test, a recorded pass is still a real one, and the new, stricter rules come together with changed test projects, which need a new run anyway.

## SR-2 — blocker — §§37–38, AC-47–48. A passing project can omit cases

The script already discovers a present `*Tests.csproj` and checks for its passing DLL line. It accepts a nonzero skipped count when totals balance, checks for a positive total only across the solution, and derives the project inventory from files still on disk. A skipped heavy data row can pass. Removing the heavy project file and solution entry together removes the obligation to find its DLL. A deliberately failing executed test probes neither case.

**Change.** Require both integration projects explicitly, positive executed counts per required project, zero skipped/failed and complete results. Make the AC-47 comparison use method plus data arguments and multiplicity, including the split class. Compare execution against discovery during the move. Exercise skipped row, missing project, present but omitted from solution, empty project, missing summary and failed heavy row. For each, require `run`, subsequent `check` and `merge` to refuse even with a prior pass on an ancestor.

**Decision:** accepted: requirement 40 and AC-48 (required projects named in the script, at least one test each, none skipped, deleted or left out project refused). Checked in `full-tests.ps1`: skipped tests pass today.

## SR-3 — major — §§39–41, AC-50–51. The per-feature batch gate has no enforcement point

`.claude/skills/architect/scripts/batch.ps1 merge` checks state, ancestry and tree equality but no full-run verdict. A feature marked done while the background process is pending could enter the batch, then the next feature's pass could mask its failure. Also, `run` deletes the existing record before running. A terminated rerun can leave an older covering ancestor eligible. Reading the workflow text cannot detect either behavior.

**Change.** Require a clean immutable tested revision through completion, successful process exit and coverage of the feature tip before done/feature merge. Have the batch helper check it. Record pending/failed runs so interrupted or concurrent attempts cannot expose stale success. Test pending, killed, failed, fixed and retried runs, a second feature, accepting a prefix, a summary-only commit and a changed tested input after review. Distinguish an equivalent-tree ancestor pass from proof that this feature's required run finished.

**Decision:** accepted (partly): `batch.ps1 merge` checks the pass, and a run is recorded as not finished when it starts. Not taken: a run of its own when an earlier commit with the same tested files has passed; the same code gives the same proof.

## SR-4 — major — §39, AC-50. Affected selection has ambiguous ownership and misses linked inputs

The script is to report that integration classes are outside it, yet an integration-only edit must run tests. There is no invocation or fallback contract for that case. Project references alone miss linked files, e.g. `tests/AiSandBox.Simulation.UnitTests/LinesOfSight.cs` compiled into integration tests, and `tests/Shared` sources. A change to a helper has no matching test class. The default merge base with main also includes previous features in a batch.

**Change.** Define the caller responsible for class runs, test filters, base per round (including the first and failed-full-run repair), union for mixed changes, and conservative fallback for deleted/renamed classes, shared inputs and unknown ownership. A filter matching nothing must fail. Give AC-50 expected project/class sets, verify actual invocations and failure propagation, include new untracked tests, helpers, linked fixtures, mixed UI/backend edits and a second batch feature. State whether existing all-unit hooks and `stages/implement.md` step 4 remain exceptions.

**Decision:** accepted: requirement 39 and AC-50 say who names the classes, the base of each round, linked files, the fallback and that a name without a match fails. The hook goes on running all unit tests.

## SR-5 — major — §§36–38, AC-45–48. Copy equivalence alone cannot establish one migration per server

A runner invoked for every copy could satisfy AC-45. Concurrent first callers can race template creation, and an open template connection prevents cloning under [PostgreSQL 18 CREATE DATABASE](https://www.postgresql.org/docs/18/sql-createdatabase.html). `PostgresServer` also supports pause, stop/restart and read-only fault tests. Sharing their server could disturb unrelated tests.

**Change.** Require one completed initialization per server used for copies, with the runner exited and no template sessions, isolated fault servers, and no partial template published after failure/cancellation. Observe the runner invocation count under simultaneous first requests and later copies. Check independent identity sequences, constraints/indexes and view results as well as schema names. Keep runner and upgrade tests on independently prepared databases. Verify failures surface to all dependent callers without leaking connection credentials.

**Decision:** accepted: requirement 36, AC-45, AC-46.

## SR-6 — major — §§37–38, AC-47–48. Moving the tests also changes assembly access and setup

`ScriptedTrainer` uses protobuf types generated with `Access="Internal"`. `AiSandBox.Integrations.AI.csproj` grants friendship to the existing integration assembly only among the two. The runner path comes from assembly metadata and a build-order reference. The 15-row method inherits class setup and `[DoNotParallelize]`. Even `GoRightLongWayTests` creates a Host despite needing no database. File moves alone can break discovery, build or isolation.

**Change.** Include narrowly scoped assembly access, runner metadata, shared fixtures, setup/cleanup and explicit Host serialization in the move. Verify both projects independently from clean output, then actual process overlap and at most one active Host per process. Preserve the two concurrent episodes within the GoRight test.

**Decision:** accepted: requirement 37, AC-48. Checked: `Integrations.AI` gives access only to `AiSandBox.IntegrationTests`.

## SR-7 — minor — §§38–40, AC-48–49, AC-51. Define the measurement exception

Three passing runs after T plus alternating before/after benchmarks conflict with a literal single successful run. Global changes can also execute the entire solution through `affected`. The timing estimates do not establish the proposed factor of two.

**Change.** Separate the one verdict for final code from T qualification runs and fallback runs. Restrict unchanged assertions to the T comparison, since later requirements intentionally change tested defaults and names. Predeclare sample count, warm-up, equal cache/build conditions, wall-clock boundaries, concurrent-project evidence and treatment of failures. Measure the T-only revision before A–D and keep the final gate on the completed feature.

**Decision:** accepted: the exception for part T is in AC-49; *same checks* is limited to part T. Number of runs and method stay in the plan, as the rule *Measurements* says.

## SR-8 — major — §§20–22, AC-27–28. The side formula is undefined below half and the maximum is misstated

For 0.01 on 10×10 the squared inequality has no integer solution, even for zero. The minimum-one rule needs explicit precedence. Open question 4 says anything above 2% on 50×50 is refused, yet 2.01% gives 50.25 and rounds to 50. Exactly 2.02% gives 50.5 and must fail. Inverting the unrounded cap gives a wrong suggested correction.

**Change.** Handle zero first. For positive values start at one and use the exact comparison for candidates ≥2. Apply the cap after rounding. Define the maximum as the greatest permitted input on the way's input grid giving ≤50. Test 2.01/2.02 on 50×50 for both area choices and 10.09/10.10 by side, plus 2×1, 150×100, non-square near ties and large rejected inputs with overflow-safe intermediates. Distinguish fixed 51 (input error) from a valid input producing 51.

**Decision:** accepted: requirements 21 and 22, AC-27, AC-28. The numbers 2.01/2.02 and 10.09/10.10 were calculated again and are right.

## SR-9 — major — §§20, 25, 28–29, AC-28, AC-32–33. The public contract cannot express a unique training count

`EnemiesDto.Count` is currently a required integer shared by four kinds of answer. A by-area training can have 0, 3 and 27 in different stages. “Answers have way, value and number” leaves the common count undefined. `ProposedStagesQueryDto` uses flat `enemyCount`, while POST bodies use nested `enemies.count`. There is no mapping for missing/unknown way, missing value, explicit null, zero-valued conflicting fields or a ready map carrying the new fields.

**Change.** Specify the discriminators, numeric fields and omission/null rules for JSON, proposal query and options. Preserve legacy count-only requests. Return a per-map count for generated runs/presets, per-stage counts for training, and define the common training field explicitly. Ready-map requests via both sources should reject generation settings including zero as in 0014, and return actual count with an explicit representation for no setting. Add raw HTTP contract cases for all endpoints including invalid combinations, unknown way, fractional precision and defaults, with 400 field paths and no side effects.

**Decision:** accepted: rules in requirement 29, raw requests in AC-28. The names of the fields are chosen in the plan.

## SR-10 — major — §§20, 26, 28–30, AC-30–33. Zero destroys the user's choice on existing paths

`EpisodeSettings.ToEnemies` and `TrainingForm` omit the object at zero. `TrainingSettingsValidator.ToSaved` replaces it with defaults. This loses the distinction between zero by side and zero fixed. Equal positive counts can also conceal loss of the way, especially percent versus area. A changed form preview alone would pass AC-32.

**Change.** Persist way and exact decimal value independently of the resolved count, including at zero, while resetting inactive opponent settings as today. Define zero in names and lists, and precedence of an explicitly loaded preset over a page default. Test create → read after restart → edit size → start similar, preset use and live → save → series, with zero and two ways yielding the same count. Check that choosing fixed with 1.5 preserves invalid text and blocks submission. AC-33 should migrate saved live-run series. Active live runs exist only in Host memory.

**Decision:** accepted: way and value are saved also at 0 (requirement 28, AC-33, AC-32). Checked: `ToEnemies` and `ToSaved` drop the settings at 0.

## SR-11 — major — §§22–25, 29–30, AC-28–32. Proposal and training validation need independent boundary cases

The 100,000 total is only one limit. `TrainingSettingsValidator.CheckLength` also enforces 20,000 per learning actor. `Training.Create` can propose stages when omitted, and 0015 permits omitted turns in custom stages. `TrainingSettings.GetInputVersion` and rollout selection depend on the training as a whole. A stage switched off must skip count and distance checks for that map while retaining the training's input version and rollout regime.

**Change.** Specify parity of GET proposal, POST with omitted stages, omitted turns, explicit turns and edited rows. Reject an over-cap proposal with a useful field error, keep the current table and never silently shrink an explicit turn count. Test an oversized middle stage, largest stage switched off, all-off invalid combination, distance equal to width, 20,000 and 100,000 boundaries independently, and invalid POST with trainer offline. For example at hero speed 2, enemy speed 2 and 49 enemies, 1,000 turns fits exactly and 1,001 fails even if fewer enemies fit. Verify the actual model input version, games and trainer messages for a mixed training.

**Decision:** accepted: requirement 23, AC-30, AC-31.

## SR-12 — major — §§26–27, AC-34. Chart warnings and equality need separate rules

`SameConditions.HaveSameSettings` compares whole records after excluding brains. Adding way/value naively changes equality for identical generated maps. `RunSetting` warns separately about size and count. “An equal way and value on maps of different size is no difference” could suppress the size warning too. A ready map has no generation setting, and the draft specifies no group for it.

**Change.** Give expected group keys and warnings for each relevant axis, including ready maps, equal counts from distinct ways, different counts from one setting and equivalent decimal spellings. Keep size warnings independent per 0019, suppress only the intended enemy differences, and exclude way/value alone from same-conditions equality. Test seed, distance, size, other-side brain and ready-map content differences as negative controls. Label the displayed number as configured when placement can be lower.

**Decision:** accepted: requirement 27, AC-34. Checked: `HaveSameSettings` compares whole records, so a new field would have changed the answer.

## SR-13 — blocker — §§1–5, AC-1–3. Select all needs a stable set of identities

The APIs page by skip/take. `SeriesReader` orders series by descending id and recordings by episode number. Inserts, deletions or a series becoming eligible for Series figures between reads can shift offsets. A newly eligible older id also defeats a highest-id cutoff. `RecordingsPage` can change series without leaving the page. Episode 7 in two series must never share a deletion target.

**Change.** Freeze exact membership for the current filter and parent with a single consistent read of lightweight identities or equivalent snapshot. Define the snapshot instant, derive N from it, freeze the confirmed subset and never re-evaluate “all” at deletion. Key recordings by (series id, episode), reset or isolate selections when the parent changes, and reject stale poll results. Test inserts, completion and off-page removal during enumeration, parent change with equal episode numbers, confirmation during a refresh and failed snapshot loading. Assert actual DELETE identities. Avoid fetching full statistics for every page just to collect keys.

**Decision:** accepted: one consistent read of the ids, fixed set at the confirmation, recordings by series and episode (requirement 2, AC-1, AC-3).

## SR-14 — major — §§3–6, AC-3–7. Partial failures and navigation need an observable protocol

A common command that queues the entire selection cannot promise that leaving the page prevents further deletions without cancellation coordination. `CancelTrainingHandler` ends a run before the database transaction, so “each completely or not at all” cannot guarantee a running task continues after a failed save. A timeout after commit and a definite refusal also need different actions.

**Change.** Specify atomicity for persisted rows, one in-flight deletion, behavior after uncertain cancellation and which errors stop the batch. Count only the target's typed absence as success. Retain refused and unattempted selections, reconcile uncertainty by reads only, and state what happens if refresh fails. Test a lost response after commit, database 503, navigation while pending, duplicate clicks including single-row actions, a second poll and progress/counts. Cover running and interrupted items, model dependencies via both sides, a blocked parent and an unfinished row beyond the ten shown. Verify deletion remains possible above the comparison/chart limits of 10/30.

**Decision:** accepted: requirement 5, AC-3, AC-6. A running one whose deletion fails stays as an ended one, as with *Cancel* today.

## SR-15 — major — §§1, 3, 5–6, AC-8. Individual recording deletion affects replay and resume

The existing `DeleteRecordingsHandler` serializes with the queue and invalidates `RecordingKeeper` even after an uncertain result. The series' saved count changes, its matching-result count does not, and `SeriesRun` uses current saved recordings to allocate places on resume. “Series … unchanged” leaves these effects untested.

**Change.** Specify the per-episode command and typed missing/running responses. Serialize each check and removal against resume, keep results and independent ready-map copies, invalidate cached playback and update totals. Test a cached recording, the last on a page, a missing episode, a concurrent resume between two deletions, and resuming a previously full stopped series. Exactly the freed capacity should be available for future matches under 0008.

**Decision:** accepted: requirement 5, AC-8.

## SR-16 — major — §§7, 26, AC-9. Name length and identity are underspecified

`Training.CreateDefaultName` appends a long sequence id and validates the whole name against 50. With the proposed speed, `PPO enemies 100x100 b50 r10 s10 e5.04s #9223372036854775807` is 59 characters with a valid resolved count of 50. Joint training also has two speeds. `TrainingForm.Name` currently treats text equal to the preview as automatic, which conflicts with keeping or explicitly typing that text.

**Change.** Reserve suffix capacity or define a compact deterministic format shared by preview and Host, including side choice for joint mode, culture-independent decimals, tied largest stages and zero. Track automatic/typed/kept explicitly. Test a large id, equal-to-preview typing, Keep on the untouched preview, unchanged blur, an unrelated setting change, delayed proposal and a rejected or unconfirmed start. Verify the actual submitted name or omission and uniqueness behavior.

**Decision:** accepted: requirement 7, AC-9. The text has at most 39 characters (calculated for all sizes and ways: 38), numbers of a training up to 9 digits are covered; more are not realistic for one user.

## SR-17 — major — §10, AC-14. Changing one default can relabel mixed stages and overwrite explicit values

`TrainingSettings.GetThreshold` uses the same constant for the standalone default and the fixed mixed-stage mark. `TrainingForm.ThresholdWithoutEnemies` reads the standalone default, and `Change` infers user intent from numeric equality. Changing only one layer gives inconsistent 55/80 labels. Typing 55 explicitly can still be lost on enabling enemies.

**Change.** Separate the fixed 80 from the 55 default in Host and options/UI, track explicit or copied thresholds, and keep joint thresholds absent. Test toggling enemies with untouched versus explicitly equal defaults, old queued 80 and copied thresholds. Use a mixed stage with 60% success to distinguish the marks, between two below-threshold enemy stages to check early termination. Retain the null joint case in AC-14.

**Decision:** accepted: requirement 10, AC-14. Checked: one constant is used for both today.

## SR-18 — major — §11, AC-15–16. The displayed series thread count cannot reconstruct the setting

`SavedSeries` projects `UsedThreads ?? RequestedThreads`. A completed automatic run becomes a fixed count on copy. A request adjusted to available processors can lose even the fact that its original value is now invalid. `Series.Resume` can also change the saved request. Similarly, training proposal dimensions and the bulk episodes editor are form controls that 0015 does not persist.

**Change.** Define the copy as saved effective settings with the latest requested thread override, expose that nullable value separately and initialize unsaved helpers without changing copied stages. Test automatic, clamped and resumed series and a reordered training with repeated sizes and differing episode targets. Copy `EpisodesToPlay` including waiting stages. Check all recording bounds, a fresh request key for each new creation and reuse only for retries. Both start handlers can return the original object for a reused key.

**Decision:** accepted: requirement 11, AC-15. Checked: `Threads = UsedThreads ?? RequestedThreads`.

## SR-19 — major — §§11, 32, AC-15–16, AC-37–39. Loading order can silently change the submitted setup

`EpisodeFormPage` receives options, presets and models asynchronously. `SeriesBatch` defaults to a common seed that overrides row seeds and recording is batch-wide. `TrainingForm.SetStages` replaces rows. A late default, route response or proposal can replace the source or a user edit. “Nothing is sent” would also prohibit the reads needed on reload.

**Change.** Allow reads, forbid mutations until explicit start, and define one initialization per source/stage, with stale responses ignored. Distinguish typed 404 fallback from transient failure, unavailable models and invalid links. Block start while unresolved. Test opposite response orders, reload, navigating A→B, edits after load, source/model deletion before submit, existing active live run and recovery from 503. Check the actual common seed, batch recording and posted body. Specify Start series defaults for threads/recording and whether the per-stage action exists there too.

**Decision:** accepted: requirements 11 and 32, AC-15, AC-16.

## SR-20 — major — §32, AC-37–38. A finished stage does not imply a usable model or an active opponent

0014 AC-16 explicitly has a completed enemies-only training with no model because the hero wins before enemies act. `TrainingRun.FinishStageAsync` saves only sides that have learned at least once. A failed stage can remain `Running`, and an early stop can leave later stages waiting. On an earlier hero-only stage a deleted enemy model has no field to fix at count zero. Applying the blanket missing-model rule could make Run impossible.

**Change.** Gate all actions on terminal training plus at least one usable learned model. Select the last stage in Reached/NotReached/Finished by order, including for failure or early stop. Require replacement only for an active missing side. Specify what enabling enemies again does. Test no learned model despite finished stages, either joint side missing, a deleted opponent on an off stage, and an earlier stage whose size/count differs from the last. Assert side-specific model identity and locked radii, including both models sharing a training id, through the actual API start.

**Decision:** accepted: requirement 32, AC-38.

## SR-21 — minor — §§11, 34, AC-15. The seed promise exceeds reproducibility

`EpisodeSeed.DeriveForTraining` uses a training-specific seed and global start number. Changed episode lengths or rollout overshoot can change the first number of the next stage. A saved live run's public seed is also distinct from its derived episode seed (`LiveRunKeeper`, `SaveLiveRunHandler`).

**Change.** Keep seed copying but qualify the hint by run kind, generator version, map settings and episode index. Do not promise paired stages after changes. Test negative and extreme 64-bit seeds, explicit zero, clearing, and a saved live run reproducing the first map without deriving the seed twice.

**Decision:** accepted: the hint is different for a series, a live run and a training (requirement 11).

## SR-22 — major — §§12, 18, AC-19–21, AC-25. Successful catches lose direction and blocked moves lose cause

`World.TryMove` returns a boolean. `Episode.Apply` records a generic block and checks capture after moving. Checking visibility then would see an overlapping enemy even at radius zero. A version 1 model and a brain that never reads its observation make “in view” a poor proxy for intent. The proposed metric uses geometry regardless of model input or actual attention.

**Change.** Define it explicitly as a visible-cell entry before this action, independent of input version, and label the denominator and limitation. Capture the mover and reason using the same movement rule without extra random draws or full-map enumeration on each step. Test a version 1 model, radius −1/0/1, a second step in a fast turn, a cell just vacated or occupied by another enemy, repeated blocks, and Stay consuming remaining movement but counting as one step. Include the terminal step. Compare scripted training inputs, rewards, actions and message order as well as replay steps.

**Decision:** accepted: requirement 12, AC-19, AC-20, AC-25. The limitation (a model may not know about enemies) stays in the tooltip.

## SR-23 — major — §§12–19, AC-17–24. Denominators must follow the exact sample through storage

A resumed series can have old catches and old enemy steps. Summing nullable new numerators over all historic denominators gives plausible but wrong values. `SeriesEpisodeResult` already contains both hero and all steps. `PointRecorder` can emit a final point without a learning or without ended episodes. `TrainingGames` can finish an episode without a learner decision. Side reward counts are therefore unsafe denominators.

**Change.** Define nullable availability and 64-bit aggregate counts throughout storage, API and charts. Use all valid results for series blocked share, only measured catches and measured enemy actions (all minus hero steps) for the other ratios. Exclude failures, include turn limits. Mark partial coverage and distinguish no measurement, zero denominator and measured zero. For example, two old catches and 100 old enemy steps plus one visible entry in two new catches and one obstruction in four new enemy steps must show 50% and 25%. Check these exact values after upgrade and resume including an empty new denominator. Exercise sums above Int32, unequal episode lengths, evictions from the latest 1,000, no placed enemies, zero-decision games, final partial points and a failed training's saved progress.

**Decision:** accepted: requirements 12 and 17, AC-18, AC-23, AC-24 with the numbers of the reviewer.

## SR-24 — major — §§13–17, 27, scope, AC-22–24. Chart exclusions and missing-value behavior conflict

Scope excludes changes to Charts while four requirements change its axes or rendering. 0019 joins neighboring valid points across missing points and shows a lone dot. “No line or bar” does not distinguish an absent series from a point with zero catches between measured points. AC-22 also implies identical figures on surfaces where §13 exposes different subsets.

**Change.** Restrict the exclusion to deletion on Charts. Specify per-surface figures, per-point gaps versus joining, all-missing explanations, actual zero bars, single points, and one shared line for a joint training when one side is removed. Test a mixed old/new selection and a running line that first acquires a denominator during polling. Show sample denominators in tooltips so one catch is distinguishable from a thousand.

**Decision:** accepted: scope, requirements 14 and 15, AC-22, AC-24; the numbers behind a value are in its tooltip.

## SR-25 — major — §9, AC-12. The two training loops have different timing boundaries

`TrainingRun.PlayStageAsync` saves progress before a full learning without enemies. In a training with enemies it can save after learning or on the five-second timer and finish at the message reaching the target, even on a stage with enemies disabled. The trainer may learn both sides in one reply or drop a short final remainder. The universal last-rollout tooltip is false. Polls and 0019 points do not recover individual durations. A failed training can retain a Running stage.

**Change.** Define one timing sample per reply with learning, counting simultaneous sides once for elapsed time, using elapsed time and ended-episode deltas since the preceding boundary. Include zero-episode intervals, omit partial time from the rate and use current progress for remaining work. State when the window resets, whether finishing overrides insufficient history, how to round below two minutes and at ties, and require the parent training to be Running. Test a fake clock with uneven intervals dropping an old slow sample, joint replies, timer-only saves, overshoot, no learning, threshold early end, failure, reload and stage change. Assert displayed times and sample counts through polling for both regimes.

**Decision:** accepted: requirement 9 and AC-12 define one measurement per answer with learning.

## SR-26 — major — §§8, 33, 42, AC-10–11, AC-40–41, AC-52–53. Keyboard behavior needs a feasible control design

Putting a button inside a listbox option does not provide an accessible action under the [WAI-ARIA listbox pattern](https://www.w3.org/WAI/ARIA/apg/patterns/listbox/). A disabled field also cannot itself receive normal keyboard focus. A mouse-only delete or hover-only explanation can pass the content assertions.

**Change.** Require separately keyboard-operable choose/delete actions in the popup, focus restoration after confirmation or refusal, and a focusable accessible explanation for locked fields. Test keyboard-only deletion of the selected and unselected presets, cancel, last-preset race, focus movement, closing the popup and one accessible description without duplicate browser titles. Verify the actual focused control's name and description. Include long names, a signed minimum seed, simultaneously visible errors and lock reasons, both seed modes and the four-row 0010 layout with enemies off. Clarify the extra enemy line allowed by 0014 when on. Only Hero can have no enemies, so AC-52 needs valid combinations.

**Decision:** accepted (partly): two buttons per line in a popup, focus after a deletion, an own focus for the explanation of a locked field, valid combinations in AC-52. Not taken: moving *Delete* out of the list; it stands there by a decision of the user.

## SR-27 — minor — §§33–35, AC-40–44. Presence tests can certify misleading text

`MapGenerator` measures minimum distance as the larger coordinate difference, so a diagonal neighbor is one cell away. The explanation omits this and the enemy-radius comparison needs the −1 exception. The threshold text omits ignored stages. In the [pinned Stable-Baselines3 2.9.2 PPO implementation](https://stable-baselines3.readthedocs.io/en/v2.9.2/_modules/stable_baselines3/ppo/ppo.html), clipping operates on a policy objective ratio, gradient clipping limits the gradient norm before the optimizer step, and the optional KL check uses an estimate against 1.5 times the target. Several proposed descriptions promise hard bounds or guaranteed learning effects.

**Change.** Supply the diagonal example and exceptions, describe the controls in terms of what they adjust and phrase behavioral effects as tendencies. Separate a shared explanation from context-specific label, limits, hint and error. Verify representative meanings independently of the tooltip dictionary. Test user names equal to code tokens and containing brackets or markup-like text to ensure friendly-name conversion affects only known enum values and user text remains literal.

**Decision:** accepted: texts of requirement 34, AC-40, AC-44.
