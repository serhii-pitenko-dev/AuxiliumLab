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
  - A good search for an exit that is not in the last column. A ready map can have one, and the brain finds it too, but it looks to the right first (a later iteration, user decision, 2026-12-23).
  - The remembered cells on the map of the player (user decision, 2026-12-23: not now).
  - A world with several actors, another brain for each of them, enemies. Only the decision session already keeps actors apart (requirement 7).

## Requirements
1. **Choice.** A new brain `GoRight` (name chosen by the user, 2026-12-23) next to `Random`, wherever a brain is chosen or shown. `Random` stays the default and plays every seed as before.
2. **Memory.** The brain remembers for every cell whether it is unknown, free or a block, and where it has seen the exit.
   - Before every decision it first adds the result of its previous move, then the new observation. When a move was blocked, its target cell is a block.
   - Every cell without a block is free: an empty one, the exit and the cell of the actor itself.
   - The memory belongs to one actor and one episode. The brain uses only its observations, its own decisions and the seed. That the exit is in the last column is only in the rule *go right*; the brain never assumes where the exit is.
3. **Terms.** The *distance* between two cells is the number of moves in the eight directions through remembered free cells. A cell is *reachable* when it has a distance from the actor (its own cell has 0). An *open cell* is a reachable free cell with at least one unknown cell among its up to eight neighbours inside the grid.
4. **Decision.** The first rule that applies:
   1. **Exit.** The exit has been seen and is reachable: go to it.
   2. **Keep the target.** There is a *target* from an earlier step, it is still open, and no open cell has a greater X: it stays the target, also when another one with the same X is nearer now, and also in the next turn. Without this rule the actor can go to and fro between two cells for ever.
   3. **New target.** Otherwise choose one of the open cells by requirement 5.
   4. **Stay.** There is no open cell: *stay*. This cannot happen on a valid map; it only keeps the brain from failing when its observations contradict each other.

   Then, with a target:
   - The actor is not on it: go to it.
   - The actor is on it (only with the radii 0 and 1): *try* a neighbour, that is, move into an unknown one inside the grid. It takes the one with the greatest X, among these the one with the greatest Y when the side is *up*, the smallest when it is *down*. The step can be blocked, move the actor or reach the exit that it has never seen.

   *Go to* a cell: move to a remembered free neighbour whose distance to the cell is one smaller. If there are several, take the first of right, left, up, down, up-right, down-right, up-left, down-left.
5. **Side and choice of a target.** The *side* is *up* or *down*. It is drawn once per actor and episode, at the start of the session: the first `Next(2)` of the actor's own sequence (spec 0004, requirement 12), 0 is *up*, 1 is *down*. It is the only random number of the brain. A new target is chosen in this order:
   1. Take the open cells with the greatest X.
   2. Only when this X and that of the actor are both the last column: keep those with Y >= the actor's Y when the side is *up*, Y <= when it is *down*. If none is left, the side changes to the other one, without a new draw, and all of step 1 are taken. The side does not change while there is an open cell on it, also when the way there leaves the last column.
   3. Of these the nearest.
   4. Of these the one with the greatest Y when the side is *up*, the smallest when it is *down*.
6. **Finds the exit.** On every valid map with one actor and with every radius the brain reaches the exit after a finite number of steps. The turn limit can end the episode before, as with every brain (*turn limit reached*).
   - Reason: while nothing new is learned, the memory, and so the open cells, stay the same; the target is kept and its distance gets smaller with every move. On the target a try makes one unknown cell known or ends the episode. Every other change of the target needs a new known cell, and the grid has a finite number of them. An open cell always exists: on a way to the exit the last reachable free cell before the first unknown one is open.
   - The number of steps has no small limit: on a 100x100 map with a wall under the upper row, radius 0 needs 19,796 steps where the shortest path is 197.
7. **Session.** The service gives every actor the brain of its setup, also when the actors of a session have different brains, and every actor with this brain has its own memory, target, previous move and side.
8. **Settings and data.** The API, the forms, the presets and the figures take the brain from the list that exists; no new field and no migration. In the database it is a new value of the brain's column. *Same conditions* already ignores the brain, so Random and this brain can be compared on the same maps.
9. **Docs.** `docs/architecture/glossary.md`: *open cell*; DecisionMaker names the brain. `docs/architecture/overview.md` and `.claude/rules/decision.md`: the second brain and the session with several brains.

## Acceptance criteria
- AC-1 [test]: Given each of the 26 maps of [brain-cases.md](brain-cases.md) as a ready map with actor id 1 and its radius, and episode seed 2 (side *up*) and 1 (side *down*), when an episode runs with this brain at speed 1 and at speed 3, then its steps are exactly those of the list, and it ends with *exit reached*. The cases cover dead ends, also deeper than the radius, the last column in both directions, closed ends, a detour without a change of the side, a kept target, an exit that is visible before a way to it is known, exits inside the map and behind the actor, corners, a door, diagonal gaps and the radii -1, 0 and 1.
- AC-2 [test]: Given every layout of blocks on a 4x3, 3x4, 5x2, 2x5 and 12x1 grid with the actor and the exit in any two different free cells, for which an independent search with eight directions finds a way, the radii 0, 1, 2 and 5 and both sides, when the brain plays with speed 1 and a turn limit of 4 x width x height, then every episode reaches the exit. The same for the generated maps of the seeds 1 to 1,000, with width 2 + seed mod 29, height 1 + 7 x seed mod 30 and block share seed mod 51.
- AC-3 [test]: Given radius -1 and the generated maps of AC-2, then the number of steps of every episode equals the shortest path of an independent search with eight directions.
- AC-4 [test]: Given two worlds that differ only in cells that are not visible yet, with equal actor id, seed and radius, then the decisions are equal up to and including the one after which the observations or the ends of the episodes differ. Among them two open 5x2 maps with the actor at (0,0), radius 0 and seed 1, the exit at (1,0) in one and at (4,1) in the other: the first action is *right* in both, and only the first episode ends with it.
- AC-5 [test]: Given case B-05 (the second step tells the side), actor id 1 and the seeds 1 to 8, then the sides are down, up, down, down, down, down, up, up; of the seeds 1 to 10,000 exactly 4,952 give *up* (calculated with a separate PCG32 that gives the published reference numbers). Given one setup and seed, when it runs twice, also in parallel with other episodes, then the steps are equal.
- AC-6 [test]: Given one session (only in the tests of Decision) with two actors with this brain and one with Random, when they get different observations in changing order, and in some calls only a part of them, also between a blocked try and the next decision of this actor, then each decides as it would alone. A new session has nothing of an earlier one.
- AC-7 [test]: Given the Random brain, then its stored reference episode of spec 0011 is unchanged.
- AC-8 [test]: Given the brain's name in a live run, a series and a preset, when they are started, saved and read through the API, then it is there, and this brain has really played: a live run with radius -1 has exactly the shortest path as its number of steps, and a recording of a series on the ready map of case B-06 has the steps of its list for the side that belongs to the seed of the episode. An episode of a stopped series that is played only after the resume has the same steps as without the stop. `GET /api/options` lists both brains with Random as the default. An unknown name is refused as before.
- AC-9 [test]: Given the forms of Run and Start series (bUnit), then both brains can be chosen, and the chosen one is sent.
- AC-10 [test]: Given a Random series and one of this brain with the same settings and series seed, when they are compared, then *same conditions* is true.
- AC-11 [one-off]: Given the default settings, this brain and series seed 11, when a series of 10,000 episodes has run, then it has 10,000 won episodes, no lost and no failed one, and the path figure is at least 1.13 and at most 1.16 (the model gave 1.146, see below). The report has the time from *Running* to *Completed* next to that of the same series with Random, on the same Release build, with the same threads and without recordings; there is no limit.
- AC-12 [manual]: Given live runs with 20x20, 30% blocks, the default radius and the seeds 1, 2 and 3 with this brain, when the user watches them, then only the impression is judged: the way of the actor is easy to follow and looks sensible. The right steps are checked by AC-1.
- AC-13 [test]: Given a ready 100x100 map with the actor at (0,0), the exit at (99,99) and blocks at (1,98) to (99,98), radius 0, seed 1 and a limit of 10,000 turns, when the brain plays with speed 1, then the result is *turn limit reached* after 10,000 steps; with speed 2 it is *exit reached* after 9,898 turns and 19,796 steps, 99 of them blocked.

## Constraints and assumptions
- Constraints: the boundaries of ADR 0002; no new packages. The brain is in `Domain/` of Decision and has its own path search over its memory, because `PathSearch` is internal to Simulation. Only `Contracts/` of Simulation are used.
- Speed: no limit. The brain searches its memory before every step, so a step costs much more than with Random and grows with the grid. AC-11 records it.
- Trial build (only for architecture changes, see `stages/spec.md`): not needed.
- Verified 2026-12-23 with throwaway programs in JavaScript, eight directions and the vision of spec 0009:
  - the rules of requirements 2 to 5 reached the exit in every run: every layout on five small grids with the actor and the exit in any place (2,516,752 runs), and about 200,000 runs on random maps up to 30x30. The most steps were 2.35 per cell of the grid (2x26, radius 0), so the 4 of AC-2 is far from both sides;
  - memory is needed. An actor that remembers nothing and goes to the rightmost cell it sees gets stuck in dead ends (radius 5):

    | Map | Found the exit without memory | With memory | Steps / shortest path with memory |
    |---|---|---|---|
    | 10x10, 20% blocks | 79% | 100% | 1.15 |
    | 20x20, 30% blocks | 41% | 100% | 1.42 |
    | 30x30, 35% blocks | 26% | 100% | 1.65 |
  - without the rule that a target is kept (requirement 4, rule 2) 3 of 400 runs on 30x30 with radius 1 never ended;
  - 10,000 maps of the default settings: 100% success, path figure 1.146 (standard error 0.002), at most 26 steps;
  - ChatGPT replayed the first 21 cases with a program of its own and got the same steps (`reports/spec-review.md`).
- Verified in the code: the list of brains, its check in the API and the select in the forms come from the enum `BrainKind`; the comparison ignores the brain.

## Open questions
- None.
