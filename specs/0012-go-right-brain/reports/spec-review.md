# Spec review: 0012-go-right-brain

Reviewer: ChatGPT, carried by the user. Round 1, 2026-12-23. The findings are verbatim.

## SR-1 — major — §6, AC-2: eventual discovery versus the engine's turn limit

**Problem.** “When the turn limit is high enough” does not say whether every valid map has a sufficient *legal* limit. That stronger claim is false. I simulated this ready map using only the radius-0 rules, with the initial side down:

- Width and height 100. Actor (0,0), exit (99,99).
- Blocks at (x,98) for x = 1 through 99 inclusive. All other cells are free.
- Keep an open target on equal X, use minimum Y for down, and count blocked probes as steps.

The path through (0,98) exists. Its shortest length is 197. My independent replay took **19,796 steps**, including 99 blocked probes. This is a calculation from the draft, not a run of the unimplemented engine. At speed 1 even 10,000 turns end in a loss under 0004 §§3, 6–7. The exit is in the last column, so the scope exclusion does not explain the loss.

**Why it matters.** A correct implementation can lose at the maximum setting. Even the empirical AC-2 threshold of twice the cell count would allow 20,000 steps here.

**Suggested change.** State the guarantee for an uninterrupted search with no step cutoff on a finite, static, valid single-actor map. Preserve normal turn-limit losses. Add the above regression at speed 1 with 10,000 turns and at speed 2 with the same limit. The second run should win in 9,898 turns under the stated interpretation. Distinguish the sampled AC-2 performance threshold from a general bound.

**Decision: accepted.** Repeated with our model: exactly 19,796 steps with 99 blocked ones. Requirement 6 no longer promises that a turn limit of the settings is enough; the map is AC-13 with speed 1 and 2. While checking, the 2 steps per cell of AC-2 also turned out to be too low (up to 2.35 on narrow grids); it is 4 now.

## SR-2 — major — §§2–4, 6: the progress argument omits the transitions that prevent cycles

**Problem.** Finiteness of the grid alone does not exclude revisits. The draft says that a target ends with a discovery but does not define the lifetime of a target after probing from it. A blocked probe can leave the actor on the same still-open target, as in B-16. A target can also be preempted before arrival. “Never decides stay” conflicts with the fallback unless its domain is explicit.

**Why it matters.** An implementation that repeatedly selects a different equal-X target or loses the attempted coordinate can oscillate or retry the same block. Small-map success cannot establish the universal claim.

**Suggested change.** Specify the invariant and progress argument. Treat the actor's own cell as traversable despite the actor's non-passable flag (0004 §2). Retain traversability and exit identity independently. Merge the previous probe outcome and the new observation before selecting a move. Between discoveries the remembered graph is fixed. A retained reachable goal has strictly decreasing shortest distance. At an open target a probe resolves one unknown as free or blocked, or ends the episode. If the exit is not known reachable, the first unknown on any actual path to it has a reachable known predecessor, hence an open cell exists. A newly reachable higher-X frontier requires new information. Only finitely many discoveries are possible. Limit stay to inconsistent observations outside this invariant and test the fallback separately.

**Decision: accepted.** Requirement 2 says what is remembered first and that the own cell is free; requirement 4 has the life of a target; requirement 6 has the reason why the search ends. *Stay* is a rule of its own for contradictory observations.

## SR-3 — major — §§4–5, AC-1: target selection, side changes and probing need an explicit precedence

**Problem.** §4.2 precedes the on-target case, but no move decreases distance zero. “When the actor is in the last column and the target too” refers to a target before it has been selected. “Farthest to the side” could mean signed row order or distance from the actor. “Turns round ... at a block” could trigger a side flip even when the preferred side still has a reachable frontier via a detour.

**Why it matters.** Developers can implement different deterministic policies while agreeing on which cells are open. For example, on B-16 with side up, after up-right hits a block, right must precede down-right. An absolute vertical-distance tie-break would pick down-right.

**Suggested change.** Order the rules explicitly. First pursue a reachable remembered exit. Otherwise retain the current target if it remains open at maximal X, even when a nearer equal-X candidate appears. Only on reselection, form the maximal-X set. If both that X and the actor's X are the last column, filter by Y ≥ actor Y for up or Y ≤ actor Y for down. Flip the persistent side only if that subset is empty. Minimize remembered path distance, then maximize Y for up or minimize Y for down. If already on the selected cell, probe an in-bounds unknown by maximal X then the same signed Y order, without the target filter. Otherwise apply the listed move order to remembered free neighbours with distance one less. Add a case distinguishing a detour from a side flip and one retaining a target across a turn boundary.

**Decision: accepted.** Requirements 4 and 5 are ordered rules now, with Y instead of *farthest to the side*. This is what our two programs already did, so no case changed. New cases: B-25 (a kept target), B-26 (a detour without a change of the side); AC-1 plays every case with speed 1 and 3.

## SR-4 — major — AC-1, attachment B-08: the fixture does not exercise its stated condition

**Problem.** In B-08 the actor at (0,2) looks directly through the opaque block at (2,2) toward the exit at (4,2). Radius 5 does not override occlusion. Replaying the 21 fixtures for both starting sides with the selection order above reproduced the listed action sequences and shortest lengths. In B-08 the first exit sighting occurred after step 3 at (2,4) or (2,0), with a known two-diagonal route via (3,3) or (3,1) already available.

**Why it matters.** A brain that assumes every visible exit is immediately reachable could pass this test. The matching traces do not validate the claimed branch.

**Suggested change.** Rename B-08 to describe discovering an occluded exit after a detour. Add a scripted Decision test where a remembered exit initially has no route in the known-free graph, then a connector becomes known while the exit is outside the current observation. Assert exploration followed by immediate exit priority. Label the test synthetic unless a realizable 0009 observation sequence is established. If the branch is unreachable under current vision, document it as defensive behaviour.

**Decision: accepted (partly).** B-08 has a correct name now. Not taken: a synthetic test. The branch is reachable with the vision of spec 0009 (675 of 349,775 random runs), so B-22 is a real map for it.

## SR-5 — major — §2, §4.3, AC-4: an unseen exit can be entered legally

**Problem.** AC-4 says the brain never goes to an unseen exit. B-17 requires exactly that. At radius 0 the fourth right action enters an unknown exit and 0004 §7 ends the episode before another observation. Also, two worlds differing only in unseen cells can legitimately yield different previous results after the same probe.

**Why it matters.** A literal test either rejects the required winning move or lets a test double reveal hidden state. Equal current observations alone are insufficient for a memory-based policy.

**Suggested change.** Test indistinguishability of complete histories. Fix actor id, seed, dimensions and ordered decision history, comparing visible cells as sets. Require identical actions through the last identical observation, including the action that first hits an unseen block or exit. Stop comparison when one run terminates or the observations diverge, including position and PreviousResult. Explicitly allow a blind winning probe. Keep B-17 as the blind-win regression. For a paired test use two open 5×2 maps with the actor at (0,0), radius 0 and initial side down. Put the exit at (1,0) in one and (4,1) in the other. The first move is right in both, and only the first episode ends.

**Decision: accepted.** AC-4 compares whole histories and allows the blind win; the pair of 5x2 maps is in it.

## SR-6 — major — §5, AC-1, AC-5, AC-11: the seed-to-side contract is missing

**Problem.** Both mappings of a fair binary draw to up and down meet the frequency and repeatability checks. Drawing a different bit or consuming an extra random value can also pass. The attachment supplies sides rather than actor ids and seeds.

**Why it matters.** Independent implementations can take opposite routes for the same episode. In B-11 this changes 16 steps to 8. The aggregate series benchmark is too coarse to catch a reversed mapping.

**Suggested change.** Pin the 0004 §12 actor stream, first bounded draw and mapping, for example PCG32 Next(2), 0 = up and 1 = down, exactly once per actor per episode. Specify that flips never redraw. Supply literal actor-id/episode-seed pairs for both sides, checked independently of the implementation, and a fixed seed range for AC-5. Include an asymmetric trace with a flip and verify identical actions after resuming a series at the same episode seed.

**Decision: accepted.** Requirement 5 fixes the draw and its meaning, AC-1 the seeds, AC-5 the first eight sides and the exact count, calculated with a separate PCG32.

## SR-7 — major — Scope, §6, AC-2–3: the tested map population is underspecified

**Problem.** Scope calls a non-last-column exit out of scope while promising discovery there. Under 0004 §10 a ready map permits either endpoint in any column and imposes no generated block-share cap. “Every row” does not fix the columns. “At least 1,000 generated maps of a fixed seed” does not define distinct inputs, validity or the tested budget.

**Why it matters.** Two suites can cover different populations or repeatedly test one map. A last-column shortcut can pass all supplied examples while missing a legal exit behind the start.

**Suggested change.** Exclude optimizing the search order for arbitrary exits only. Retain the same reachability rule for all valid ready maps. Define the exhaustive suite's endpoint columns, distinct positions, allowed block masks and independent eight-neighbour reachability filter. Include targeted interior and left-of-start exits, starts in the last column and a dense corner-only path. Publish a deterministic settings/seed schedule for the generated suite and count all attempted steps, including blocks. Set speed 1 and limit 2 × width × height for AC-2's stated sizes. A timeout is a failed case. For AC-3 use an independent eight-way shortest-distance oracle.

**Decision: accepted.** Scope: only a good search order for other exits is excluded. AC-2 has all places of the actor and the exit, an independent search, a list of seeds and a turn limit; run with our model without a failure. New cases B-23 and B-24.

## SR-8 — minor — Scope, §7, AC-6: session isolation versus multi-actor support

**Problem.** Several actors are out of scope, yet §7 and AC-6 require multiple actors in one decision session. The current DecisionService validates each actor and constructs one RandomDecisionMaker for the session. The draft leaves mixed brain kinds and intermittent actor participation unspecified.

**Why it matters.** A session-wide choice based on the first actor can pass two-GoRight tests but silently route a Random actor through GoRight. A single shared previous action can also misattribute a blocked probe.

**Suggested change.** Limit this feature to isolated per-actor decision state in Decision tests, with no multi-actor world or collision work. Specify whether a mixed setup dispatches by actor id or is rejected explicitly. Interleave calls with reordered and omitted actors, including a pending blocked probe and a side reversal, and compare each actor with its isolated session. Verify fresh state on the next episode.

**Decision: accepted.** Requirement 7: every actor gets the brain of its setup. AC-6 has Random in the session, changing order and missing actors. The world still has one actor.

## SR-9 — minor — AC-8–12 and §9: observable integration and benchmark criteria

**Problem.** “It is there and plays” can pass when the API persists GoRight but dispatches Random. AC-12's “as the user imagined it” has no reproducible pass condition. AC-11 does not specify the comparison timing boundary or whether the path interval includes its endpoints. No check covers §9.

**Why it matters.** Correct names and plausible aggregate outcomes do not show that live, saved and resumed execution use the selected policy. Different timing scopes make the reported costs incomparable.

**Suggested change.** Check one distinguishing seeded action trace through live playback, its saved recording and a stopped series resumed before that episode. Pin the manual map or seed, side and observable route milestones. For AC-11 require 10,000 wins, zero losses and failures, and the unrounded mean of per-win ratios in [1.13, 1.16]. Use matching thread counts, recording options, build mode and start/end timing points for both brains. Add a review checklist for the three documentation targets in §9.

**Decision: accepted (partly).** AC-8 checks a known list of steps in the live run, the series and after a resume; AC-11 has exact limits and the timing; AC-12 has seeds. Not taken: route milestones in AC-12, because AC-1 checks the steps and the user judges only the impression; a checklist for the documents, because the reviewer checks requirement 9 with the diff anyway.
