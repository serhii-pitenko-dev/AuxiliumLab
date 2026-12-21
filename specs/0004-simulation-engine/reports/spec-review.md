# Spec review: 0004-simulation-engine

Reviewer: ChatGPT (round 1, 2026-12-21), exchanged through `.review/0004-*.md`. Findings verbatim; the Architect's decision under each. Requirement and AC numbers in the findings refer to the draft at commit 63c636a, in the decisions to the updated spec.

Static review against main at 63c636a. The supplied draft matches specs/0004-simulation-engine/spec.md. I did not rerun the exploratory programs. The findings retain the owner's feature split, coordinate convention, movement rules, independent object characteristics, PCG32 choice and numerical limits.

## SR-1 — major — Separate world equality from decision configuration

- Section: Requirements 2, 8–10 and 12, AC-15. See glossary.md, EpisodeSetup.
- Problem: The actor has a brain, the initial state includes all objects and their characteristics, and AC-15 expects identical states with different brains. Only Random is in scope and unknown brains must be rejected.
- Why it matters: Full state equality can fail on the intended difference. Implementing a second production brain just to pass the test would expand scope.
- Suggested change: Define the comparison projection as grid dimensions, object kinds, positions, flags and stable actor identity, with only the decision configuration varied. Keep the same seed and generation settings. Use two test-only decision services behind the same valid setup, or explicitly allow test registrations. Verify that changing decision RNG consumption cannot affect the generated world. No new production brain is required.

**Decision: accepted.** The state of the world now has only the grid size and the objects (kind, id, position); speed and brain are settings of the episode (requirements 2 and 10). AC-15 uses two scripted decision services in the tests, one of which uses more random numbers.

## SR-2 — major — The caller needs the actual initial state

- Section: Requirements 10–11, AC-12, AC-15 and AC-16.
- Problem: The single public operation promises steps and a final result but never promises the generated state at step zero. A blocked or stay step has no changes and cannot reveal the initial world.
- Why it matters: The recorder in 0008 cannot reconstruct an episode from this output alone. Regenerating the map separately would couple it to generator versions and random draw order.
- Suggested change: Expose the actual initial world exactly once before the first step, for both generated and supplied inputs. Define ordered delivery of steps 1..N and a single final result on normal completion. Test reconstruction through the public operation, including step zero and an episode consisting entirely of stay actions. Keep the engine free of history storage and the event bus out of 0004.

**Decision: accepted.** A real gap: feature 0008 could not have built a recording. Requirement 11 now gives the caller the initial state once, then the steps in order, then the result; AC-12 rebuilds every state from this output.

## SR-3 — major — Replayable states and legal starting states differ

- Section: Requirements 2, 7 and 10, AC-8 and AC-12.
- Problem: Requirement 10 says every reconstructed state can start a new episode, while the same requirement rejects an actor already on the exit. AC-12 correctly makes an exception. The representation of the winning cell after entry is unspecified.
- Why it matters: A replay must show the winning step even though that state cannot start another episode. Replacing the exit with the actor would silently lose an object.
- Suggested change: Make every state reconstructible, including the winning state with both actor and exit present. Allow restart from every otherwise valid state except an actor on the exit. Verify that a non-winning turn-limit state can restart. Reset turn, step, blocked count, previous result, remaining movement budget and decision session. Starting from a mid-turn state begins a fresh turn.

**Decision: accepted.** Requirement 10 separates the two: every state can be rebuilt, also the last one with the actor and the exit in one cell; every state except that one can start a new episode, which starts fresh (AC-12, AC-13).

## SR-4 — major — Define validation for supplied worlds separately from generation

- Section: Requirements 2–4 and 10, AC-10 and AC-11.
- Problem: A supplied state lists objects and dimensions but does not say where seed, turn limit, actor speed and brain come from or which input wins on conflict. Block share describes generation. A supplied world may have no requested share. The object table fixes flags while supplied objects carry flags.
- Why it matters: Two loaders can accept different maps, silently regenerate a supplied layout or disagree on whether a block can be passable. This matters when 0008 loads a recording.
- Suggested change: Specify common run inputs and exactly one world source. State which generation-only fields are omitted or rejected for ready worlds. Decide explicitly whether actual block density is validated and whether flags must match the object table. Add one valid off-column fixture and cases for conflicting inputs and inconsistent flags. Correct “settings of requirement 4” to “settings of requirement 3, generated under requirement 4”.

**Decision: accepted.** Exactly one source of the world; the caller always gives the seed, turn limit, speed and brain; the block share is not checked for a ready state. The characteristics follow from the kind of object and are not in the data, so they cannot contradict the table (requirements 2, 3 and 10, AC-10, AC-11). The wrong reference is corrected.

## SR-5 — major — Map generation needs a finite stopping rule

- Section: Requirement 4, AC-2 and AC-3.
- Problem: A rejected cell remains free. Repeated sampling from free cells can run forever when every remaining cell is essential. On a 4x1 grid at 50%, the requested count is one and both free cells are indispensable. The wording also leaves open whether the generator should backtrack.
- Why it matters: A valid input can hang a worker. An arbitrary retry limit can underfill maps even where more legal cells remain.
- Suggested change: Define target = floor((width * height - 2) * share / 100), specify the numeric type of share, and use a finite randomized candidate order without replacement or equivalent exhaustion tracking. Adding blocks cannot make a rejected cell safe later. Stop at target or exhaustion, with no global optimization unless explicitly required. Test 4x1 at 50% for zero blocks and termination. For underfilled maps independently verify that no additional legal cell remains.

**Decision: accepted.** The trial program already tried every cell once, but the text did not say so. Requirement 4 now has the formula, a whole-number share, one try per cell and no backtracking; AC-3 covers 4x1 and that no more legal cell is left.

## SR-6 — major — Different seeds need not yield different results

- Section: AC-4 and AC-14, requirements 3 and 12.
- Problem: Every valid 2x1 generated map has exactly the same layout. Even on larger grids multiple seeds can yield the same rows, blocks or short action sequence. Comparing result objects including Seed makes the difference assertion trivial.
- Why it matters: Correct implementations can fail or a generator that ignores the seed can pass.
- Suggested change: Preserve exact same-seed equality. Check variation across a fixed corpus of seeds on a non-degenerate grid, with separate evidence for actor row, exit row, block layout and action sequence. Exclude the reported seed from behavioral comparisons. Include 2x1 as an explicit case where identical layouts are expected.

**Decision: accepted.** AC-4 and AC-14 check variation over a fixed list of seeds and not that two seeds differ; the seed is not part of that comparison. 2x1 stays in AC-2, without a check of variation.

## SR-7 — major — Observation ownership and limited vision

- Section: Requirements 8–11, no-grid-copy constraint, AC-7 and AC-13.
- Problem: A read-only view over mutable cells can change after a step. Reusing the caller's mutable ready state could also couple simultaneous runs. The contents of setup passed to StartEpisode are unspecified, so it could expose the full ready map even when observations later hide it.
- Why it matters: Retained observations can silently show future positions, recordings can change after emission, and 0009 could require a breaking contract change. Copying all cells per step is explicitly excluded.
- Suggested change: Define observation lifetime and prevent access to mutable world objects. Require previously emitted state and deltas to remain stable. Share immutable terrain with a small actor overlay or document a bounded observation lifetime. Limit decision setup to necessary identity, brain configuration and random-stream inputs. Keep the world behind observations. Test a retained first step, two runs sharing the same input instance, and a visible empty cell versus an omitted cell.

**Decision: accepted.** Observations, states and step results never change after they were given, and the input is not modified (requirements 8 and 11, AC-20). The setup that Decision gets holds only actor ids, brains and the seed, so a ready map cannot bypass limited vision later (requirement 9, AC-21). How this is done without copying the grid is left to the plan; AC-23 measures it.

## SR-8 — major — Cancellation and failure at a step boundary

- Section: Requirements 9, 11 and 13, AC-18 through AC-20.
- Problem: “Between steps” does not settle pre-cancellation, cancellation during DecideAsync, or cancellation after the winning step is delivered. “No result” does not distinguish cancellation from a failed stream. The logging rule assumes a result always exists.
- Why it matters: The worker in 0007 needs to distinguish completion, cancellation and faults without counting an action that was never applied.
- Suggested change: Define the point at which a step commits and whether a late decision is discarded. Specify the caller-visible cancellation signal, precedence once a terminal step commits and whether an in-flight decision supports cooperative cancellation. No subsequent decision or result after accepted cancellation. Preserve non-cancellation brain exceptions unchanged. Test a pre-cancelled call, a gated decision and cancellation from a step consumer without timing sleeps. Define terminal logging separately for successful execution, cancellation and fault.

**Decision: accepted.** Requirement 11 defines when a step counts, cancellation before the start, between steps and during a decision, and that a finished episode keeps its result. Requirement 13 and AC-22 separate finished, cancelled and failed. AC-19 uses no delays.

## SR-9 — major — Distinguish algorithm vectors from episode reproducibility

- Section: Requirement 12, AC-1, AC-14, AC-16 and AC-17.
- Problem: The six outputs validate one PCG initialization. They do not define how signed episode seeds become map and actor streams, how actor identity is kept stable, or whether the bounded sampler's rejection path is exercised. AC-17 has no sample size or tolerance.
- Why it matters: Identical setups can drift across processes if stream derivation uses unstable identifiers or enumeration order. A naive remainder sampler could pass an approximate five-way frequency check.
- Suggested change: Record the stream derivation and stable action ordering in the plan or fixture notes. Cover zero, negative seeds and both signed endpoints. Include a bounded reference case that actually discards a draw. Test the same fixture in independent sessions with unrelated RNG consumption. Fix a sample size and tolerance for AC-17 or use a deterministic reference histogram. Keep AC-16's expected data independent of the runtime path under test.

**Decision: accepted (partly).** Taken: how the sequences are derived from the seed (requirement 12), negative seeds and both ends of the range (AC-2), a bounded case with rejected numbers (AC-1), a fixed sample and tolerance (AC-17). Not taken: reference data for AC-16 made independently of our code. That would need a second implementation of the engine; AC-16 only guards old seeds against an unnoticed change, and AC-5 to AC-13 check the rules with hand-written expectations.

## SR-10 — minor — Decision identity and turn accounting

- Section: Requirements 6–9, AC-6 through AC-9 and AC-18.
- Problem: An action for the wrong actor can satisfy a count-only check. No criterion checks the final blocked count, the prior result across a turn boundary or whether stay consumes one step versus the entire unused budget.
- Why it matters: Statistics in 0008 could be incorrect even with correct final positions.
- Suggested change: Reject a single valid action attributed to an unknown actor before applying any change. With speed 3 and two turns, script blocked, stay, stay. Expect 2 turns, 3 steps, 1 blocked step, no deltas, remaining budgets 3, 2, 3 and previous results none, blocked, stay. Use a valid ready state and a test double.

**Decision: accepted.** The proposed sequence is AC-8; an action for another actor is rejected before anything is applied (requirement 9, AC-18). The step results are named *moved*, *blocked*, *stayed*.

## SR-11 — minor — Define semantic equality and a reconstruction oracle

- Section: Requirement 10, AC-12, AC-13 and AC-16.
- Problem: “Equal” may mean reference equality of collections, serialized byte order or logical content. Reconstructing both expected and actual states with the same delta application routine can hide defects.
- Why it matters: Reordering equivalent cells can break fixtures while a lost exit or mutable delta can go unnoticed.
- Suggested change: Compare worlds structurally by coordinates and object identity, and steps in emission order. Include all serialized characteristics and distinguish missing from empty changes. Use a small hand-authored sequence with independent expected states after each step, covering blocked, stay, move and exit. Exercise that sequence after JSON round-trip.

**Decision: accepted.** The meaning of "equal" is stated above the criteria; AC-12 uses a hand-written world with expected states written by hand, also after JSON.

## SR-12 — minor — Bound the logging assertion and make measurements comparable

- Section: Requirement 13, AC-20 and AC-21, specs/queue.md.
- Problem: “No messages” could include unrelated Host lifecycle events. The default setup has no default seed. The two benchmark modes can measure different workloads, and a 10x10 measurement alone cannot detect copying a 100x100 grid.
- Why it matters: The baseline for 0007 can conflate map generation, step processing and file I/O. The no-copy constraint remains unchecked.
- Suggested change: Filter AC-20 by engine categories and the invocation under test. Run file checks against the completed 0003 dependency. For AC-21 document fixed seeds, warm-up, actual step totals, allocation measurement and whether setup and flushing are included. Compare the same seed subset in both modes. Add a short ready-world comparison at 10x10 and 100x100 or inspect the observation path for per-step full-grid copies. Retain the owner's no-threshold decision.

**Decision: accepted.** AC-22 looks only at the engine's log categories. AC-23 uses the same seeds in both modes after a warm-up, leaves out map generation and compares 10x10 with 100x100. Still without a limit.
