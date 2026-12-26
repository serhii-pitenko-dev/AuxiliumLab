# Spec review: 0019-statistics-charts

Reviewer: ChatGPT in the Codex review session (gpt-6.3-astra, effort high, from its session record; it named itself GPT-6). Round 1, 2026-12-26. The findings are verbatim; their requirement and criterion numbers are those of the reviewed draft.

## Summary of the reviewer

**Summary** — Three issues block approval. The standard MudBlazor line chart spaces samples by index, the joint-line rule fails on the per-side decisions axis, and the recording overhead criterion has no pass condition. Several tests can pass with incorrect data, notably the last-point comparison, the aggregation check and the crash check. The review uses approved 0013–0015, package metadata and published source. I did not assess the unfinished 0014 implementation or run a trial. The checkout has no 0016 or 0017 specification, so compatibility with changes introduced there remains unverified.

## SR-1 — blocker — §§10–15, AC-9/18/20, open question 1 — Numeric X positions

**Problem.** Static inspection of the installed MudBlazor 9.17.0 net11.0 assembly (package commit `20bd9d70faf0d3f47a26dec0afc1f13a0da7ac4f`) resolves part of the question. `MudBlazor.Charts.Line<T>.GetXYForDataPoint` computes X from the point index times horizontal spacing plus an offset. `ScatterPlot<T>.GetXYForDataPoint` reads `ChartPoint<T>.X` as T and scales it numerically. The package XML documents `ScatterSeriesDisplayOverride.ScatterSeriesType = ScatterSeriesType.Line` for connected lines.

**Why it matters.** A mapper can supply every correct X and tooltip yet draw 1, 2 and 101 equally spaced. A browser check for errors and a table of chart inputs both stay green. The static evidence does not establish tooltip, marker or scale behavior in the rendered scatter chart.

**Change.** Make the pre-approval trial exercise connected scatter with X and Y of the same numeric type, straight segments, independent sample counts, fixed ranges, clipped values, stage markers and hover on every sample. Use A at X = 1, 2, 101 and B at 2, 51. Assert actual plotted distances in A have ratio 1:99 within pixel tolerance and the two X = 2 positions align. Include coincident points, one point, no points and two bars of one pair in one group. Record the fallback decision if any mandatory behavior fails. Keep the existing package approval boundary.

**Decision:** accepted: tried on 2026-12-26; positions of the scatter plot are right, but no tooltip on lines, no lower end of an axis, no marks. So own SVG in Blazor; AC-9 checks drawn positions.

## SR-2 — blocker — §§10–12, AC-9/10 — A shared outcome can have two X coordinates

**Problem.** In BothInTurns the hero may have learned from 8,200 decisions while the enemies have learned from zero. Caught has the same Y for both but its points are (8,200, y) and (0, y). The instruction to collapse the three outcome shares to one training line cannot simultaneously preserve both sides' X values. Average steps is shared too, but is omitted from the collapse rule. AC-10 only checks a line count.

**Why it matters.** Arbitrarily choosing one side misrepresents the other. Removing a side could silently change the line's history. On a shared axis a genuine shared line also has no specified colour or identity across charts.

**Change.** Preserve free axis choice. Define collapse by metric and X semantics. For example, use a stable training identity for shared game measures on time, episodes and point, and retain separate side lines on learned decisions. Specify the treatment of average steps, single-side removal and re-addition. Test unequal and temporarily equal counters on all four axes with Success and Caught displayed together. Never collapse lines solely because sample values happen to match.

**Decision:** accepted, solved more simply: the axis "steps learned from" is replaced by the steps of the hero, one per training; "point number" dropped; table of lines per value.

## SR-3 — blocker — §22, AC-19, open question 2 — Recording overhead has no verdict

**Problem.** The draft explicitly requires a limit and method before approval. AC-19 refers back to the same unresolved requirement. A single elapsed-time comparison can reflect different episode lengths, container startup or database load.

**Why it matters.** Both a material slowdown and an apparent speedup from doing less training could pass.

**Change.** Agree a budget before approval. A proposed starting criterion is at most 5% median paired elapsed-time overhead per workload. Use a fixed Release machine, pinned image and database state, warm-up, alternating baseline/enabled order, at least seven pairs and a stated repeat rule if baseline noise approaches the budget. Time stage start through durable final commit, exclude queueing and startup, verify equal completed work and report decisions, updates, wall time and spread. Include no enemies, frequent joint updates and stage-end saves. Measure active chart polling separately. The percentage is a proposal, not a measured result or an owner decision.

**Decision:** decided by the user (2026-12-26): no limit, the data are needed and are recorded. The requirement and its criterion are removed.

## SR-4 — major — §§1–4, AC-1–3/5 — The observation boundary and reward denominator need precise rules

**Problem.** 0014 §§17–21 complete decisions across actors, discard pending decisions on a phase switch and learn from a whole message, including overshoot. “As given to the trainer” can mean reward earned, delivered or retained for optimization. They differ for a frozen side and discarded samples. A point may have ended episodes and zero counted enemy episodes. AC-2 does not distinguish an episode average from a pooled actor average, or constrain simultaneous updates to a legal mode.

**Why it matters.** Missing reward can become a false zero, valid rewards can be counted twice, and invented 8,192-decision increments shift every subsequent X coordinate.

**Change.** Define the cut after all game completions in the triggering message, before any next actions. Count actual rollout samples consumed, once per decision regardless of PPO epochs, excluding discarded samples. Accumulate undiscounted whole-episode rewards independently of whether that side updates, with the approved zero for never-deciding actors. Divide each enemy sum by actual placed count, then average the eligible episodes. Skip only enemy reward for zero eligible episodes. Test one episode with one enemy earning 1 and another with three earning 1, 0, 0. Expect 2/3, not 1/2. Add an empty-placement episode and a point consisting only of such episodes. Include a phase-spanning episode, a zero-ended-episode update, 8,192 plus overshoot, simultaneous updates in BothAtOnce and stage tails of 255 versus 256. Assert one final point if the last learning already covers all endings, and a game-only point for a whole stage without learning.

**Decision:** accepted: cut, whole undiscounted rewards, average per episode.

## SR-5 — major — §3, AC-4/5/7 — Metric tests do not establish which learning was measured

**Problem.** The [SB3 2.9.2 PPO source](https://stable-baselines3.readthedocs.io/en/v2.9.2/_modules/stable_baselines3/ppo/ppo.html) averages minibatch entropy losses across epochs, with each minibatch mean contributing equally, even a short final batch. It computes explained variance using stored rollout values and returns. This differs from a sample-weighted entropy or a final-policy pass. Explained variance of 1 also permits a constant prediction bias, as explained in the [metric definition](https://scikit-learn.org/stable/modules/model_evaluation.html#explained-variance-score). Equal and near-deterministic logits cannot expose the weighting error. An implementation reading the previous logger value might pass isolated cases.

**Why it matters.** An apparently correct curve can lag one update, carry the other side's value, or claim perfect absolute prediction despite a constant error.

**Change.** Specify the exact logged convention, sign and ln(9) normalization, plus the point at which the values are copied. Label 100% as explaining all return variance. Test heterogeneous minibatches of 256 and 72, multiple epochs, deliberately different consecutive updates, both sides, a constant-offset prediction and zero return variance. Distinguish absent, valid zero and nonfinite fields independently through gRPC, storage and JSON. For AC-7 control the environment and compare actions and model parameters after each update, including optimizer and random state continuity. A seed alone is insufficient under 0013 §6.

**Decision:** accepted (partly): convention, copy time, weights, missing values. Not taken: test of a constant bias of the prediction, that is a property of the library's figure; the wording says "variance explained".

## SR-6 — major — §§4–5, AC-6/17 — “At most the last” needs a durable reference

**Problem.** Progress may lead a pending point, but §5 does not define the exact cut for time and counters, which progress snapshot each insert belongs to, or what happens on ordinary failure before the next save. A prefix test based only on rows found in the database cannot detect several missing tail rows. A commit can also succeed while its acknowledgment is lost. AC-17 treats all old trainings alike, including queued jobs which will first play after migration.

**Why it matters.** A delayed insert can accidentally acquire the next interval's time or counts. Recovery can duplicate a point, drop two, or expose a completed stage with a missing final point.

**Change.** Freeze point values at the learning event using a monotonic elapsed time with stated units and sufficient precision. Define the allowed lag by mode and flush on successful stage completion with its checkpoint. Specify failure handling when a completed point is pending. Require unique (training ID, point number), stage ordinal and 64-bit totals. Compare storage to an independent ordered trace of completed learning messages and final tails. Inject loss before a save, during it, after commit before reply, and during the final save. Race cancellation with an insert and read, verify no resurrection and keep 0013 §12 recovery semantics. Cover old queued, interrupted and ended jobs separately, with no synthetic history and normal recording for newly played work.

**Decision:** accepted: values fixed at the cut, key, independent record in AC-6, queued trainings.

## SR-7 — major — §§2, 12, 14, AC-1/18 — The real-training oracle compares unlike windows

**Problem.** The chart shows an interval. The page uses the latest 1,000 ended episodes in a stage (0013 §§3, 13 and 0014 §19). If the previous 900 were exits and the last interval contains 100 catches, the page can show 90% exits while the last point correctly shows 0%. Chart steps include all outcomes. The inherited page average is for wins. Grouping further changes the interval.

**Why it matters.** AC-18 can reject correct data or reward an implementation copying rolling percentages. Uniform results or a one-point run hide the defect.

**Change.** Compare stage episode totals and final cumulative counters directly. Check interval figures against an independent trace of ended episodes and the page against its own rolling window. Include more than 1,000 endings, a window cutting through a point, distinct step counts on losses, and a stage reset. Keep the real check independent of learning quality.

**Decision:** accepted: AC-18 (now AC-19) compared a point with the rolling 1,000 episodes; now sums against episodes.

## SR-8 — major — §§11–16, AC-8/9/12 — Aggregation has no unique expected output

**Problem.** A reducer returning just one group per stage for 2,001 points satisfies the cap, preserves all sums and can pass the weighted-average test while erasing almost the entire curve. “Place of the last one” shifts the first-stage marker if the first group contains several points. Missing Prediction, alternating sides and cumulative rather than incremental weights are unspecified. A threshold crossing on a running chart can invalidate every displayed bucket.

**Why it matters.** Different implementations can legitimately draw incompatible histories. Averages of cumulative counters overweight late points. Replacing missing metrics by zero or clipping before merging biases the curve. Appending a new compressed response to the old one duplicates history.

**Change.** Specify deterministic contiguous partitions by stage ordinal, target exactly min(raw count, 2,000) output groups, and define allocation, ties and remainder placement. Preserve true stage starts separately from end coordinates. Expose raw number ranges and counts, last cumulative coordinates and per-side contributing decisions. Weight each finite metric by that side's newly consumed samples only, omitting missing values from both sums. Return null for no weight and clip only when drawing. Test 1,999/2,000/2,001, skewed and singleton stages, repeated sizes, uneven weights, missing metrics and a live transition through the cap. Assert exact membership with no gaps or overlaps. For example, Prediction −3 with weight 1 and +1 with weight 3 yields 0, not +0.5. Show joined ranges in the tooltip so the mandatory reduction is distinguishable from raw data.

**Decision:** accepted, cause removed: points are never joined; at most about 100 per stage are made (user, 2026-12-26).

## SR-9 — major — §§11–15, AC-9–11 — Skipped and coincident samples can disappear

**Problem.** A point number starts at 1, yet every line “starts at 0”. Episodes can be unchanged across updates, a waiting side's learned count can be constant, and a terminal game-only point need not advance either counter. A stage's first point can have no plottable Y. Prediction can be absent even on a learning point. Axis limits for negative rewards and the upper bound of Prediction are implicit.

**Why it matters.** A renderer keyed by X can overwrite samples, sort equal values incorrectly, invent a zero measurement or hide a whole stage. A connected path alone cannot show an isolated observation. A legend and single topmost tooltip cannot disambiguate overlapping series.

**Change.** Define zero as an axis origin without fabricating a sample. Preserve point-number order at repeated X values, including zero, and expose every coincident observation by pointer and keyboard. Specify stage boundaries in axis coordinates even when the first Y is missing, how to bridge stages, and a visible singleton and empty-chart state. Test four axis choices against all metrics with repeated X, zero eligible episodes, all missing values, negative reward and Prediction below −100% with its unclipped tooltip. Include two identical trajectories, two consecutive stages of the same size, side removal and stable identity across charts.

**Decision:** accepted (partly): missing values, equal places, single points, empty chart. Not taken: keyboard access to every point; no other page has it.

## SR-10 — major — §§17–19, AC-14 — Two run metrics lack units and denominators

**Problem.** Under 0008 §2 the loss reasons are counts and success is won divided by valid results. §19 calls Caught and Turn limit the same figures as the existing page, while training uses percentages. Under 0007 §8 a Completed series can contain failed episodes. “Number of episodes” can then refer to attempted or valid games. A path ratio is a mean of individual ratios and can be undefined even with wins if no eligible path data exists.

**Why it matters.** Mixing counts and percentages changes comparisons across series lengths. Tests using only all-valid games or reusing the production formatter as the oracle can miss wrong denominators, rounding and missing-as-zero errors.

**Change.** State count or rate and label the unit for each run axis. If rates are intended, use valid outcomes for the denominator and expose attempted, valid and failed counts. Give independent expected bars for 10 attempts with 3 exits, 4 catches, 2 timeouts and 1 failure. Test a genuine zero beside a missing average, no wins, missing paths, and two wins with unequal shortest paths where mean of ratios differs from ratio of sums. Mark undefined values per metric without removing the series' slot.

**Decision:** accepted: percent of episodes with a result.

## SR-11 — major — §§17–21, AC-14/15 — Fairness cannot be inferred from the existing comparison flag

**Problem.** 0008 §3 compares ready layouts by object identity and placement and treats generated and ready sources differently. Approved 0014 §24 also checks which side's brain differs. Neither rule yields an axis-specific list of differences. Two ready maps can have equal dimensions and enemy count but different obstacles. Conversely two identical layouts can have different origins. The general radius rule conflicts with the X-axis exemption when hero radius is X. A model's name can change or be reused after deletion.

**Why it matters.** The page can silently endorse different environments or warn about the user's chosen variable. Grouping by label can merge distinct models. Existing aggregate data may not identify which layouts differ without extending the comparison contract.

**Change.** Define a field matrix for axis exclusions, hero versus enemy radius, inactive enemy settings, seed notices, threads, recording settings, ready geometry and generated versus ready sources. Specify how to compare remaining layout differences when size or count itself is X. Keep per-bar tooltip differences separate from warning exemptions such as turn limit on map size. Provide the required facts from Simulation through Statistics, retaining the existing table semantics. Use stable brain and model IDs with side, names only for display. Test equal-area 10×50 and 50×10, changed layouts at equal size, identical layouts from different origins, renamed/deleted models with identical labels, configured versus fewer placed enemies, unlimited radius last, and the block-share axis hiding some or all ready maps. Assert whether hidden rows affect warnings and that they return on axis change.

**Decision:** accepted: table of differences.

## SR-12 — major — §§6–10, 16–17, 21, AC-11–13/16 — Selection and deletion require a read contract

**Problem.** 0005 §§3 and 17 do not poll figures. Polling only running training points cannot detect deletion of a completed training or series. A single missing series can make the existing comparison return 404 for the entire batch. The proposed endpoint alone gives no cheap way for a paged dialog to distinguish a training awaiting its first committed point from an ended empty one. A training with no model or no optimizer updates may still have usable game-only points.

**Why it matters.** One deleted row can clear 29 valid ones. A stale poll can restore a removed line or overwrite a later selection. Fetching full histories for each dialog row or repolling 30 completed series every five seconds adds substantial work.

**Change.** Specify availability metadata, a bounded deletion/rename check for both modes and a way to identify missing IDs. Return an empty successful points result for existing empty trainings and distinguish 404 from timeout/503. Specify detection latency, final refresh after completion or failure, cancellation on navigation, stale-response rejection and retry with last good data retained. Test one deletion during a multi-series read, a slow poll overtaken by removal or mode change, delayed first save, failed-with-points and a final tail without learning. Verify re-adding a removed side, removal of both freeing one training slot, separate mode choices and reset on a new visit. Exercise 1, 10, 11, 30 and 31 selected series, duplicate IDs and a seventh chart, including the Show chart entry points and disabled reasons.

**Decision:** accepted (partly): incremental reading, stale answers, single deletions. Not taken: polling for deletions of ended items; found at the next read, one user.

## SR-13 — major — §§5, 14, 16, 21–22, Constraints, AC-8/19 — A response cap does not bound read cost or storage

**Problem.** Approved 0015 permits ten stages of a million episodes each. With no enemies and three longest episodes per one-game rollout, an illustrative full-length workload approaches 3.33 million points, around 667 MB at the draft's estimate before indexes. Joint training allows up to 100,000 actor steps per episode under 0014 §2. Dividing the ten-stage work envelope by 8,192 gives an order of magnitude of 122 million updates before accounting for simultaneous updates, actual lengths and drops. This is a sizing scenario, not an observed row count. The client can draw up to 20 lines × 2,000 points × 6 charts.

**Why it matters.** Reading every raw row into Host on each poll, recomputing populations for each chart or rendering an interactive element per sample could pass AC-8 and a short training benchmark. Large deletions can also delay queue release.

**Change.** Establish separate read, memory and storage budgets. Require ordered indexed access, a consistent committed snapshot for counts and groups, bounded transfer to Host and reuse across charts. Benchmark late cold reads, unchanged and growing polls, a multi-million-point fixture, 30 large completed series, maximum charts and cancellation cleanup. Check large 64-bit totals, payload bytes, database work, Host/browser peak memory and interaction latency. Preserve raw points unless a retention policy is explicitly agreed.

**Decision:** accepted (partly), cause removed by SR-8. Not taken: benchmark with millions of points, they cannot exist any more; AC-20 covers the largest page.

## SR-14 — minor — §§10, 15, 17, 23, AC-14/20 — Tooltip and legend acceptance is subjective

**Problem.** Training and model names are user-entered. Rendering them in a custom SVG or HTML tooltip creates a text-escaping boundary. A “clear and readable” check with a few short names cannot detect markup interpretation, truncation that hides the distinguishing suffix, or a duplicate bar whose details are unreachable.

**Why it matters.** Users can misidentify the selected series or expose untrusted markup across pages, particularly if the fallback renderer bypasses normal text encoding.

**Change.** Require plain-text rendering of names and settings in all chart surfaces. Add a fixture with markup-like names, long common prefixes, deleted markers, duplicate bars and dense legends. Verify accessible full labels, series IDs, keyboard or equivalent detail access and stable colours after filtering. Add a completion check for the documentation in §23, including aggregation, missing values and the metric definitions.

**Decision:** accepted: plain text, ids in the legend.

