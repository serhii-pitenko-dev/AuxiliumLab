# Spec review: 0010-ui-improvements

Reviewer: ChatGPT in the Codex review session (gpt-6.3-astra, effort high, from its session record; it named itself GPT-6). Round 1, 2026-12-25. The findings are verbatim.

## Summary of the reviewer

**Summary** — The main risk is the explored-cell history. A first read near the end needs earlier observations, which conflicts with the current read-cost rule. The proposed timing estimate omits that history's memory cost and the current acceptance cases cannot establish the once-only guarantee. Other material gaps concern finite versus unlimited vision, compact forms with real values, synchronized playback controls and training edits. This review uses the supplied request, the current 0015 and 0014 drafts and static repository inspection. No runtime measurements were made.

## SR-1 — major — §§7–8, Constraints, AC-7/9 — A first jump conflicts with the existing visibility rule

**Problem.** 0009 §4 limits visibility calculations to the steps and state in the answer. A first request for step 90,000 needs the history from step 0 even if only one map is returned. “Each step at most once” could cover all visibility work, or just discovery. The 0.5 s estimate instead assumes at most one discovery calculation per distinct position. `ViewedEpisode.WithVisible` and `FindStateAfter` currently calculate ordinary visibility on demand.

**Why it matters.** A design that stores every visible set to avoid recalculation defeats the existing memory constraint. A design that visits every step once can still run the same expensive field-of-view calculation 100,000 times.

**Change.** Explicitly supersede the requested-steps-only rule for deriving first sightings. Define “once” for chronological discovery within a retained episode. Allow ordinary `visible` for returned frames to be recalculated. Require bounded history, for example first-seen step per cell plus a set of processed hero positions and a processed-through step. Fixed blockers and fixed radius allow a repeated position to contribute nothing new. Keep this transient and out of simulation, saved formats and brain inputs. Count discovery work on a repeated-position trace and overlapping requests, separately from output rendering.

**Decision: accepted.** Requirement 8 says that all earlier steps are gone through, that this changes 0009, and that one view per different cell is calculated. AC-7 counts them.

## SR-2 — major — §8, AC-7/9 — Cache lifetime and concurrent live reads are unspecified

**Problem.** `ViewedEpisode` allows one appender and many readers observing different lengths. `EpisodePlayer.JumpAsync` requests a map and a step page concurrently. The page can extend past the jump target. A shared current union could reveal cells discovered after the target. Equality of answers alone also cannot detect duplicate calculations. `RecordingKeeper` retains only the last recording, expires it after ten minutes and drops it on possible deletion. “Opened episode” has no API-level open/close operation.

**Why it matters.** Computing under the append lock can stall live play. A late read can expose future discoveries, contaminate a replacement episode or repopulate deleted data. A series-only diff check does not exercise the live write path.

**Change.** Scope history to the retained viewing instance under 0005 §12. Compute answers as of their requested step, with a consistent step-page total. Preserve eviction, offline viewing of retained data and deletion behavior. Specify cancellation of one waiter without corrupting another reader's work. Test a late page racing an earlier map during live append, repeated and overlapping requests, cancellation, switching recordings and returning, expiry, deletion during calculation and a replacement live run. Verify no discovery before the first viewing read and that a deliberately paused discovery does not block append.

**Decision: accepted (partly).** Taken: no cells from after the asked step, readers at the same time as a live run, the play does not wait. Not taken: criteria of their own for expiry, deletion and cancelling, because the numbers live and go with the kept episode, whose rules are tested since 0005 and 0008.

## SR-3 — major — §§7–8, AC-7/8 — “Sees the whole map” has two different meanings

**Problem.** 0009 §§10–11 reserve null and disabled vision for radius −1. With finite radius 1 on an open 3×1 map the middle cell sees all three and the end cells do not. Interpreting §8 by coverage would return null halfway through a finite episode, losing the new cells needed to undo that step. Revised 0014 §25 explicitly keeps finite full coverage tinted.

**Why it matters.** A single move could disable the switch, discard history or prevent restoring the previous map. The union can also reach the whole map even when the current view does not.

**Change.** Reserve present JSON nulls and disabled controls for unlimited hero vision only. For finite sight let E₀ = V₀, Nₜ = Vₜ minus Eₜ₋₁ and Eₜ = Eₜ₋₁ ∪ Nₜ. Serialize even a full set as canonical runs and an empty difference as `[]`. Test the 3×1 example forward and backward, a full historical union with partial current vision, and step 0 with vision off. State that turning off tints never changes actual visibility or the existing tooltip.

**Decision: accepted.** Null only for the radius -1; the 3x1 example is in AC-7.

## SR-4 — major — §§7–8, AC-7/8 — Playback across discarded pages and older recordings lacks coverage

**Problem.** “Without asking again” conflicts with 0005 §12 if applied to arbitrary history. `StepWindow` keeps 1,000 steps. `EpisodePlayer.MoveTo` can traverse several cached steps in one jump, while `JumpAsync` replaces its window. `MapLayer` skips rendering when its input reference is unchanged. AC-8 can pass on a short episode despite stale shading after long jumps or an in-place mutation. The requirement for old recordings has no explicit fixture.

**Why it matters.** Undo must remove discoveries of each departed step, including the step being left, while keeping discoveries from step 0. A previously visited target may no longer be cached. A step page prefetched ahead of playback must not contribute future sightings.

**Change.** Promise local updates only across a contiguous retained interval. Otherwise use the map's cumulative snapshot. Test a recording longer than the window, backward across a page boundary and past eviction, a multi-step local jump, return to zero, a stale response and a failed read followed by retry. Check actual rendered cells. Exercise frozen recording v1 and diagonal v2, both live and recorded viewing routes, and a fresh episode from a recording with its own radius. Assert the raw recording body, source map and persisted JSON gain neither field.

**Decision: accepted.** Requirement 8 limits the promise to the kept steps; AC-8 has 3,000 steps, the jump to 0, the repeated read and both old versions.

## SR-5 — major — Constraints, AC-9 — The performance case does not bound the expensive path

**Problem.** The 52 µs figure in 0009 was a calculation on a particular empty map, excluding observation construction. It gives no worst-case bound on loading, prefix processing, allocations or serialization. A 10,000-step stationary trace satisfies the fixture and visits one position. Conversely, 100,000 steps are permitted. A dense four-byte cell index for each of 10,000 cells at each of 10,000 positions would alone cost about 400 MB before overhead. This is an illustrative storage risk, not a measured allocation.

**Why it matters.** The one-second case could pass with an unbounded cache. 0015 raises the maximum to 15,000 cells and 0014 adds the enemy overlay to late requests.

**Change.** Preserve the one-second target and specify its timing boundary, build, machine, cold viewing cache and exact recording. Include a legal trace covering many distinct cells, a 100,000-step revisit trace and an obstructed map. Record peak and retained memory, ordinary versus discovery calculations, repeated late and early reads, and live append progress. Retain the 0009 late-page check with the new semantics. Add corresponding measurements to 0015 and 0014 without assuming linear scaling.

**Decision: accepted (partly).** Taken: the memory is bounded by the cells, AC-9 names both recordings and what is timed. Not taken: records of memory without a limit.

## SR-6 — major — §§7–8, AC-8/14, 0014 §§23, 25 — Grey has no defined relationship to objects or enemy sight

**Problem.** Visibility includes blocks and the exit. A literal grey fill can obscure both. In 0014 a previously explored hero cell can simultaneously be in an enemy's red area. The enemy-step wording “has none” can mean empty discoveries, null or a reset. The user-fixed enemy and hero overlays still have to mix where they overlap.

**Why it matters.** Grey drawn on top can hide danger or make a block look passable. Clearing the hero's history on an enemy step makes the map depend on playback direction.

**Change.** Specify the explored layer relative to floor, objects, sight layers, trail and actors. Preserve identifiable blocks and exit, keep both sight overlays readable and define the expected appearance of grey plus red. In 0014, finite hero sight yields `newlySeen: []` on enemy steps and unchanged cumulative history. Unlimited sight retains null. Test an enemy-only move, all switch combinations on an overlap, a previously visible block and exit, and a jump into the enemy part of a turn. Keep enemy exploration out of scope.

**Decision: accepted.** The grey is on the floor under everything (requirement 7); 0014 has the order with the areas of sight and the steps of enemies.

## SR-7 — major — §§1–4, AC-1–3 — The compact layout is tested only with its easiest values

**Problem.** AC-2 uses the default shared seed, so the extra per-row field is absent. A signed 64-bit minimum occupies 20 characters. Preset and model names can each be 50 characters, and `ModelList.GetLabel` can append “(training failed)”. §1 asks for room for the largest value while §4 requires every field on one line. The estimate does not establish that both are possible, especially with Duplicate, Remove and the preset buttons.

**Why it matters.** A passing default screenshot can hide inaccessible values or horizontally clipped actions in a valid batch. The revised 0014 §27 adds even a zero-count field and an extra line when enabled.

**Change.** Preserve the fixed two-line Run and four-row goals. Specify what counts as a line, where row actions sit and whether long selections may be shortened with their full value available on focus and hover. Test both seed modes, signed endpoints, maximum numeric values, wide preset/model names and the failure suffix at 1700×950. Require no overlap or horizontal clipping, and actual scroll-free visibility of the fourth row and Add button. Check both forms at 1000 px. In 0014 repeat the zero-enemy check and scope the extra line explicitly to enabled enemy settings.

**Decision: accepted.** Long names are cut with a tooltip, the row has a line for its number and buttons; AC-1 and AC-2 use the longest values and both kinds of seed.

## SR-8 — major — §1, AC-1/3 — Focus-only hints can hide the reason a control is disabled

**Problem.** `EpisodeSettingsFields.razor` disables the preset selector when unavailable and binds `Presets.Hint` to it. A trained model also disables its radius field with the hint “The one of the model”. Those controls cannot receive normal input focus. The model-availability message is another helper text. AC-3 does not check the unavailable or locked cases. A long server refusal also needs space without moving adjacent fields.

**Why it matters.** Removing all unfocused helper text silently removes explanations, especially while the database is unavailable. A short label or a tooltip alone does not establish what the input exposes to a keyboard or screen-reader user.

**Change.** Separate optional focus hints from persistent availability, lock and error messages. Give disabled controls an accessible adjacent explanation. Specify error precedence and reserve or otherwise provide readable space for wrapped messages. Test offline presets/models, locked radius, simultaneous local and server errors and restoration after recovery. Check the actual input's accessible name and associated description, keyboard access to both icons, and the existing disabled, busy and confirmation behavior. Scope compact styling to the intended forms because `LimitedNumberField` is shared with training.

**Decision: accepted.** Requirement 1 keeps the reasons of locked fields visible and limits the compact fields to these two pages.

## SR-9 — major — §3, AC-4 — Two editors can disagree on the active pace

**Problem.** `PlayerPace` stores valid page values, but `PlayerControls` initializes its own speed and pause drafts once. `RunPage.Show` opens the player and the start path calls Play before any guarantee that the next controls have rendered. “Changes neither” does not say where invalid text stays, whether Run is blocked, or what happens when the other editor commits a valid value. The current fastest setting retains both numeric values.

**Why it matters.** A new player may use the default for its first interval, or an old draft may overwrite a later edit. Playback speed is independent of actor speed and saved simulation settings.

**Change.** Define one committed page pace, apply it before the first wait and propagate valid changes immediately, including during a wait. Specify local invalid text, competing edits, Run eligibility and switching fastest on and off. Test 1/50 steps per second, pause 0/10 and excessive precision, restoration after fastest, settings collapse/reopen, the next run and page reset. Verify elapsed playback with a controlled clock and unchanged start/preset payloads.

**Decision: accepted.** Requirement 3 defines valid and invalid values in two places; AC-4 uses a controlled clock.

## SR-10 — major — §9, AC-10 — Bulk edits can overwrite retained per-stage changes unexpectedly

**Problem.** 0013 AC-20 preserves typed values when stages disappear and return. `TrainingForm` retains all stage objects and filters them by size. Set a fifth-row override, shrink to two rows and grow back. “Stages that appear later” can reset the override even without a new bulk edit. The spec also leaves invalid bulk input at Start and Enter followed by blur undecided.

**Why it matters.** Merely resizing the table or tabbing through an unchanged bulk value can destroy custom work. Clicking Start directly from the field risks sending the old row values.

**Change.** Apply a valid changed bulk value exactly once to all retained rows, including hidden ones. Otherwise preserve overrides on hide/show. Define equality by numeric value, invalid-field submission behavior, and commit before constructing the POST. Test Enter then blur, unchanged refocus after a row override, shrink/grow with and without a hidden-row bulk edit, both limits, clearing the field and direct Start. Preserve the frozen payload on an unconfirmed retry.

**Later drafts.** 0015 §10 distinguishes an untouched bulk field from an explicit override and copies the source row. Define whether changing back to 10,000 keeps that override. This matters when an untouched 0014 proposal includes 3,000 or 30,000 episodes. Test that sequence and mode changes. Scope AC-12 on both pages to the no-enemy case once 0014 §27 applies, including mixed training with an unmarked first stage.

**Decision: accepted.** Requirement 9: hidden stages, direct *Start*, only a changed value counts. 0015: setting the first number again counts as set. The remark in trainings with enemies is settled in 0014, requirement 27.

## SR-11 — major — §11, AC-11 — A generated name and a custom name can have identical text

**Problem.** Typing the current default again resets automatic naming. A different case is typing a custom name and then changing settings until the generated preview coincides with it. Comparing strings at submission would silently restore automatic naming in the latter case. `TrainingForm.GetNameError` currently compares the displayed value with the sent name. The new generated text is displayed but omitted from the request.

**Why it matters.** The server may append an unwanted ID or a 409 may disappear. A custom name can already occupy the exact future generated name including the ID, since 0013 §14 applies uniqueness to all names.

**Change.** Track automatic versus custom intent separately from text. Specify exact matching on user commit, clearing on blur, handling of incomplete generating fields and unchanged 0013 whitespace and length validation. Test a settings-induced match followed by another change, manual reset, clear then immediate Start, and name rejection for custom and omitted values. Keep the same name payload on retry. Carry that intent through 0015's first maximum-area row and 0014's mode-dependent preview.

**Decision: accepted.** Requirement 11: what the user has typed stays theirs, also when it is equal by chance.

## SR-12 — minor — §§5–6, AC-5/6 — Responsive and refresh behavior is untested

**Problem.** The existing player uses wrapping flex bases of 26rem and 22rem plus a gap in `app.css`. A quarter-width journal changes the available space. Neither a narrow transition nor an outcome line is checked. Separately, 0008 §3 guarantees request order in the API and `Comparison.ReadAsync` may remove deleted selections and refetch.

**Why it matters.** Desktop width checks can pass while narrow layouts clip the journal or break clicking a virtualized row. Sorting the shared API or only the initial headers can break callers or misalign figures after refresh.

**Change.** Define the wrap condition or minimum usable widths. Exercise both sides of that transition, the final outcome, tooltip and click-to-step after scrolling. Limit numeric ascending order to the UI comparison. Check a multi-page selection, refresh with the middle ID deleted and the fewer-than-two case. Preserve the API's requested order and the list's descending order.

**Decision: accepted.** Widths for the change of the layout; AC-6 with a deleted series, the API keeps its order.

## SR-13 — minor — §12, AC-13/14 — The map already uses the theme primary colour

**Problem.** `wwwroot/css/app.css` sets the hovered cell outline via `var(--mud-palette-primary)`. Changing that variable also changes the map pointer. “Nothing is violet” and “the colours of the map do not change” therefore have competing readings. Opaque white on opaque #0078D4 computes to approximately 4.529:1, leaving little margin for changed opacity. The literal pair alone says nothing about the rendered foreground.

**Why it matters.** A static palette check misses a surviving violet state, a changed simulation colour or reduced contrast in actual controls. “Looks good” supplies no reproducible decision rule.

**Change.** Classify the pointer as theme chrome or explicitly exempt a retained pointer colour. Identify unchanged map colours and the new exploration layer separately. Check computed foreground/background pairs on the bar and enabled primary controls, including focus and hover, and sample links, switches, progress, destructive actions and warnings. Keep AC-14 as a user judgment with a fixed scene and distinguishable cell types.

**Decision: accepted.** The frame under the mouse belongs to the theme; AC-13 includes mouse and focus.
