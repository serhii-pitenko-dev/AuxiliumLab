---
id: 0012-go-right-brain    # <feature>: folder name; dependencies live only in specs/queue.md
status: draft          # draft | approved
approved:              # date, set by the architect only after the user's explicit approval
---
# Go-right brain

## Problem
The only brain is Random. The user wants a second one: a simple algorithm without learning, which uses the vision (0009) and finds the exit. It shows that the vision works, and it is a level that a trained model can be compared with.

## Scope
- In scope:
  - The brain: it goes right, around blocks, and to the exit when it sees it.
  - Its own memory of the cells it has seen.
  - The brain in the list of Run, series and presets.
- Out of scope:
  - An exit at another place than the last column. The brain finds it there too, but searches in the wrong order (a later iteration, user decision, 2026-12-23).
  - The remembered cells on the map of the player (user decision, 2026-12-23: not now).
  - Another brain for each actor; enemies.

## Requirements
1. **Choice.** A new brain `GoRight` (name: see Open questions) next to `Random`, wherever a brain is chosen or shown. `Random` stays the default and plays every seed as before.
2. **Memory.** The brain remembers every cell it has seen in the episode, and whether it is free or a block. When a move into a cell that it does not know is blocked, it remembers a block there. The memory belongs to one actor and one episode. The brain uses only its observations, its own actions and the seed; it knows that the exit is in the last column only through the rule *go right*.
3. **Terms.** Distances are numbers of steps in the eight directions through remembered free cells. An *open cell* is a remembered free cell that the actor can reach in this way and that has at least one unknown cell among its up to eight neighbours inside the grid.
4. **Decision.** Before every step, after the new observation is remembered:
   1. The exit has been seen and can be reached: go to it.
   2. Otherwise go to the *target*, an open cell with the greatest X. The target stays the same until it is no longer open or an open cell with a greater X is known; then a new one is chosen (requirement 5). Without this rule the actor can go to and fro between two cells for ever.
   3. The actor is on the target and it is still open (only with the radii 0 and 1): move into an unknown neighbour, the one with the greatest X, among equal ones the one farthest to the side (requirement 5).
   - *Go to* a cell: a move that makes the distance to it one smaller. If there are several, the first of right, left, up, down, up-right, down-right, up-left, down-left.
   - The brain never decides *stay*. If there is neither an exit to reach nor an open cell, it stays; this cannot happen on a valid map.
5. **Side.** At the start of the episode the brain draws *up* or *down* with equal probability, from its actor's own random sequence (spec 0004). It is the only random choice. Among the open cells with the greatest X the target is:
   - when the actor is in the last column and the target too: one on the side or in the actor's row. If there is none, the side changes to the other one and stays so until this happens again. So the actor goes up or down at random and turns round at the end or at a block;
   - of those that are left: the nearest; among equally near ones the one farthest to the side.
6. **Always finds the exit.** On every valid map, with every radius, the brain reaches the exit when the turn limit is high enough: every target ends with a new cell being known, and the grid is finite.
7. **Several actors.** Every actor with this brain has its own memory and side.
8. **Settings and data.** The API, the forms, the presets and the figures take the brain from the list that exists; no new field and no migration. In the database it is a new value of the brain's column. *Same conditions* already ignores the brain, so Random and this brain can be compared on the same maps.
9. **Docs.** `docs/architecture/glossary.md`: *open cell*; DecisionMaker names the brain. `docs/architecture/overview.md` and `.claude/rules/decision.md`: the second brain.

## Acceptance criteria
- AC-1 [test]: Given each of the 21 maps of [brain-cases.md](brain-cases.md) as a ready map with its radius, and a seed for each side, when an episode runs with this brain, then its steps are exactly those of the list, and it ends with *exit reached*. The cases cover dead ends, also deeper than the radius, the last column in both directions, closed ends, corners, a door, diagonal gaps and the radii -1, 0 and 1.
- AC-2 [test]: Given all valid layouts of blocks on a 4x3, 3x4, 5x2, 2x5 and 12x1 grid with every row of the actor and the exit, the radii 0, 1, 2 and 5 and both sides, when the brain plays with a turn limit that is high enough, then every episode reaches the exit with at most 2 steps per cell of the grid. The same for at least 1,000 generated maps of a fixed seed from 2x1 to 30x30 with 0 to 50% blocks.
- AC-3 [test]: Given radius -1, when the brain plays 1,000 generated maps, then every episode has exactly the shortest path as its number of steps.
- AC-4 [test]: Given a scripted sequence of observations, then the brain never goes to an exit that it has not seen: with two worlds that differ only in cells not seen yet, its decisions are equal until the first observation that differs.
- AC-5 [test]: Given 10,000 seeds, when the side is drawn, then *up* has between 48% and 52%. Given one setup and seed, when it runs twice, also in parallel with other episodes, then the steps are equal.
- AC-6 [test]: Given two actors with this brain in one session (only in the tests of Decision), when they get different observations, then each decides as it would alone.
- AC-7 [test]: Given the Random brain, then its stored reference episode of spec 0011 is unchanged.
- AC-8 [test]: Given the brain's name in a live run, a series and a preset, when they are started, saved and read through the API, also after a resume of the series, then it is there and plays. `GET /api/options` lists both brains with Random as the default. An unknown name is refused as before.
- AC-9 [test]: Given the forms of Run and Start series (bUnit), then both brains can be chosen, and the chosen one is sent.
- AC-10 [test]: Given a Random series and one of this brain with the same settings and series seed, when they are compared, then *same conditions* is true.
- AC-11 [one-off]: Given the default settings, this brain and series seed 11, when a series of 10,000 episodes has run, then none has failed, the success rate is 100% and the path figure between 1.13 and 1.16 (the model gave 1.146, see below). The report has the time of the series next to that of the same series with Random, without a limit.
- AC-12 [manual]: Given live runs of 20x20 with 30% blocks and this brain, when the user watches them, then the actor goes right, around the blocks and to the exit, as the user imagined it.

## Constraints and assumptions
- Constraints: the boundaries of ADR 0002; no new packages. The brain is in `Domain/` of Decision and has its own path search over its memory, because `PathSearch` is internal to Simulation. Only `Contracts/` of Simulation are used.
- Speed: no limit. The brain searches its memory before every step, so a step costs much more than with Random and grows with the grid. AC-11 records it.
- Trial build (only for architecture changes, see `stages/spec.md`): not needed.
- Verified 2026-12-23 with throwaway programs in JavaScript, eight directions and the vision of spec 0009:
  - the rules of requirements 2 to 5 reached the exit in every run: all layouts on seven small grids (434,696 runs) and 65,160 runs on random maps from 10x10 to 30x30; the most steps were 1.83 per cell of the grid;
  - memory is needed. An actor that remembers nothing and goes to the rightmost cell it sees gets stuck in dead ends (radius 5):

    | Map | Found the exit without memory | With memory | Steps / shortest path with memory |
    |---|---|---|---|
    | 10x10, 20% blocks | 79% | 100% | 1.15 |
    | 20x20, 30% blocks | 41% | 100% | 1.42 |
    | 30x30, 35% blocks | 26% | 100% | 1.65 |
  - without the rule that a target is kept (requirement 4.2) 3 of 400 runs on 30x30 with radius 1 never ended;
  - 10,000 maps of the default settings: 100% success, path figure 1.146 (standard error 0.002), at most 26 steps.
- Verified in the code: the list of brains, its check in the API and the select in the forms come from the enum `BrainKind`; the comparison ignores the brain.

## Open questions
- The name of the brain in the list. Proposed: `GoRight`.
