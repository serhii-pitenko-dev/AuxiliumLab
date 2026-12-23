---
id: 0009-actor-vision    # <feature>: folder name; dependencies live only in specs/queue.md
status: draft          # draft | approved
approved:              # date, set by the architect only after the user's explicit approval
---
# Actor vision

## Problem
A brain gets the whole map before every step, so it knows from the start where the exit is. The user wants actors that see only a part of the world and have to look for the exit. This has to exist before the first model is trained, because it decides what a model learns from.

## Scope
- In scope:
  - A vision radius as a setting of the actor; blocks hide what is behind them.
  - The observation with only the visible cells.
  - The setting in live runs, series, presets, the API and the UI.
  - The visible cells on the map of the player.
- Out of scope:
  - Memory: neither the world nor the map remembers explored cells. A brain that wants to remember does it itself.
  - A cone of view, a direction in which the actor looks, an action *turn*.
  - Enemies and several actors; a brain that uses the vision (Random does not).

## Requirements
1. **Setting.** *Vision radius*, a whole number from -1 to 100, 5 by default. It belongs to the actor, like speed and brain, and is a setting of the episode, not part of the state of the world.
   - 1 to 100: limited vision (requirement 2).
   - 0: the actor sees only its own cell.
   - -1: the actor sees the whole map, also behind blocks, as before this feature (user decision, 2026-12-23: a negative value, because 0 means 0). -1 is the only negative value, so that the same setting is never written in two ways.
2. **What is visible.** Distances are measured between the centres of cells.
   - The own cell is always visible.
   - Another cell can be visible only when `dx² + dy² <= radius²`, so the field of view is a circle.
   - Within the circle *symmetric shadowcasting* decides ([description and reference code](https://www.albertford.com/shadowcasting/)). Cells with an object that is not transparent hide what is behind them and are visible themselves. Today only blocks do this; the exit and actors are transparent.
   - It is symmetric: for two cells without a block, one is visible from the other exactly when the other is visible from it.
   - Sight passes between two blocks that touch only by their corners, as an actor does (spec 0011).
   - Examples (`A` actor, `#` visible block, `x` block that is not visible, `.` visible, `?` not visible):

     ```text
     radius 3           radius 5           radius 5
     ? ? ? . ? ? ?      . . . ? ? ? ?      . ? . . . .
     ? . . . . . ?      . . ? ? ? ? ?      . # . . ? ?
     ? . . . . . ?      . . # x ? . ?      . A # ? ? ?
     . . . A # ? ?      . . # . . . ?
     ? . . . . . ?      . A . . . . .
     ? . . . . . ?
     ? ? ? . ? ? ?
     ```
3. **Observation.** Its form does not change (spec 0004, requirement 8). It lists exactly the visible cells with their objects, an empty one too. A cell that is not listed is not visible, and nothing else tells the brain what is there. The size of the grid and the own position are still known. It still never changes after it was given.
4. **Cost.** The visible cells are calculated only when a brain reads them. With the Random brain, which never does, a step costs the same with every radius.
5. **Rules that stay.** Movement, *blocked*, map generation, the shortest path (on the whole map) and all figures do not depend on the vision. The Random brain plays a seed alike with every radius.
6. **Comparison.** The radius is one of the settings that *same conditions* compares (spec 0008): series with different radii have different conditions.
7. **Where the setting is.** Everywhere the speed of the actor is: the start of a live run and of a series, a saved live run, presets, `GET /api/options`, the answers of the API, the card of a series, the panel of the figures, the log line of the start of an episode. In the API it is `visionRadius`; an omitted one is 5, a value outside the limits is 400.
   - Forms: a number field *Vision radius* with the hint that -1 is the whole map.
   - Texts: *5 cells*, *own cell only* for 0, *whole map* for -1.
8. **Stored data.** One migration. Series that exist get -1, because their actors saw the whole map. Presets that exist, also *Default*, get 5.
9. **Recordings.** Their format does not change: no visible cells are stored. When an episode is viewed, Host calculates them from the state and the radius of its series or live run, by the same code as for the brain. So the rule exists once, and never in the UI.
10. **Viewing through the API.** Every step for viewing and every map after a step (spec 0005, requirement 12) also has `visible`: the cells the actor sees after this step, that is, what a brain would get next. After the last step it is there too.
    - Its form is a list of horizontal runs `{ "y": 3, "from": 1, "to": 5 }`, both ends included, by `y` and `from`, neighbours joined. With radius -1 it is `null`.
    - The recording as a whole (`GET` of spec 0008) and the map of a request do not have it.
11. **Map of the player.** The layer *vision* colours the cells that are visible at the shown step in a light, transparent tint of the actor's own colour: light blue for the blue actor (wish of the user, 2026-12-23). All other cells look as before, nothing is darkened: the user sees the whole map, the actor its part.
    - The layer is over the floor, the blocks and the exit, so visible ones are tinted too and keep their own colour recognizable, and under the trail and the actors. This changes the order of spec 0005, where it was over the trail.
    - The tint comes from the colour of the actor and is not a second colour setting, so that a later enemy in red gets a light red area.
    - A switch *Show vision* at the player, on at first, takes the layer away. It is disabled with radius -1, where there is no tint.
    - The layer follows the shown step in every way of getting there: playing, stepping back, jumping.
    - The tooltip of a cell that is not visible adds *not visible*.
12. **Docs.** `docs/architecture/glossary.md`: *vision radius*, *visible cell*; *observation* and *same conditions* mention them. `docs/architecture/overview.md`: vision in Simulation and in the flow of viewing. `.claude/rules/simulation.md`: visible cells only on reading, one place for the rule.

## Acceptance criteria
"Visible" in tests is read from the observation of a scripted brain unless said otherwise.

- AC-1 [test]: Given the three examples of requirement 2, when the brain reads its observation, then exactly the cells of the pictures are listed. The same for the actor in a corner of the grid, on a 100x1 grid and with radius 1 (the own cell and the four straight neighbours; a diagonal one is farther than 1).
- AC-2 [test]: Given many random maps with shares of blocks from 0 to 50% and several radii, when the visible cells of every free cell are calculated, then visibility between two free cells is mutual, no visible cell is outside the radius or the grid, and on a map without blocks every cell within the radius is visible.
- AC-3 [test]: Given an exit behind a block, when the brain reads its observation, then neither the exit nor its cell is listed; after a step to a cell from which it is visible, both are.
- AC-4 [test]: Given an observation of the first step that is read for the first time only after the episode has gone on, then it has the visible cells of the first step.
- AC-5 [test]: Given radius -1, then every cell of the grid is listed, also behind blocks. Given radius 0, then only the own cell is. Given no radius, then it is 5. Given -2 and 101, then the start of an episode, a live run, a series and a preset are refused with an error that names the setting; -1, 0, 1 and 100 are accepted.
- AC-6 [test]: Given the Random brain and one seed, when episodes run with the radii -1, 0, 1, 5 and 100, then their initial states, steps and results are equal.
- AC-7 [one-off]: Given a Release build, the Random brain and a ready 100x100 map without blocks, when an episode runs with the radii -1, 5 and 100, then the allocated memory per step is the same. The report also has the time and the memory per step of a brain that reads all its cells with the radii 5, 20 and 100. There is no limit; the numbers are for the first brain that uses the vision.
- AC-8 [test]: Given two series that differ only in the radius, then *same conditions* is false; with the same radius it is true.
- AC-9 [test]: Given a live run and a series with radius 7, then the answers of the API have it; the series made by saving the live run has it and a recording equal to the live run. A preset keeps it. `GET /api/options` has its limits and default from the place the validators use.
- AC-10 [test]: Given an episode as a live run and as a recording, when its steps and the map after steps 0, 1 and the last one are read, then `visible` has exactly the cells that a scripted brain got before the next step, or would have got after the last one, in the form of requirement 10; the map after step N and step N have the same. With radius -1 it is `null`, with radius 0 it is the own cell. The saved recording has no visible cells and still the format version of spec 0011.
- AC-11 [test]: Given the player (bUnit) with a step that has `visible`, then the layer covers exactly these cells, with Y flipped, over the objects and under the trail and the actors; stepping back and jumping show the cells of that step; the switch takes the layer away and brings it back; with radius -1 there is no layer and the switch is disabled; the tooltip of a cell outside says *not visible*.
- AC-12 [test]: Given the forms of Run and Start series (bUnit), then the field is filled from the preset, checked against the options and sent. The card of a series and the panel of the figures show *5 cells*, *own cell only* and *whole map*.
- AC-13 [test]: Given a database of the version before this feature with a series and with presets, when the migrations are applied, then the series has radius -1 and every preset 5; applying them again changes nothing.
- AC-14 [one-off]: Given Host with the Random brain, when a live run of 30x30 with the default radius is played, stepped back and moved with *Go to step*, then the visible part follows the actor.
- AC-15 [manual]: Given the live run of AC-14, when the user watches it, then the tint is easy to see and light enough: blocks, the exit, the trail and the actor can be told apart in it.

## Constraints and assumptions
- Constraints:
  - The boundaries of ADR 0002. The rule of the vision is in `Domain/` of Simulation, written by us with whole numbers only; no new packages.
  - An observation does not copy the grid (rule of spec 0004).
  - No limit on speed and no measurement that decides about the feature.
- Trial build (only for architecture changes, see `stages/spec.md`): not needed.
- Verified 2026-12-23 with a throwaway program in C# (Release, one thread, our own version of the algorithm):
  - it gives the pictures of requirement 2; on 300 random 12x12 maps with 25% blocks and radius 5 none of 3.5 million pairs of free cells was visible in one direction only;
  - the time for one calculation, without building the objects of an observation:

    | Grid | Radius | Without blocks | 20% blocks | Runs of requirement 10, 20% blocks |
    |---|---|---|---|---|
    | 10x10 | 5 | 0.6 µs | 0.7 µs | 9 |
    | 30x30 | 5 | 0.6 µs | 1.0 µs | 12 |
    | 100x100 | 20 | 7 µs | 4 µs | 70 |
    | 100x100 | 100 | 52 µs | 4 µs | 82 |

    A step of today takes about 0.12 µs (spec 0004, AC-23), so calculating the vision in every step would make the steps of the default map several times slower. That is the reason for requirement 4.
  - with radius 5 and 20% blocks an actor at a random place of a 10x10 map sees 37% of it on average, on 30x30 6%.
- Verified in the code: the observation, `VisibleCells` and the *vision* place in `MapView.razor` were made for this feature; *same conditions* compares the whole settings record, so a new setting is compared without further work.

## Open questions
- None.
