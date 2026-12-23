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
  - Enemies and several actors (their spec uses the cases of `vision-cases.md` again); a brain that uses the vision (Random does not).

## Requirements
1. **Setting.** *Vision radius*, a whole number from -1 to 100, 5 by default. It belongs to the actor, like speed and brain, and is a setting of the episode, not part of the state of the world.
   - 1 to 100: limited vision (requirement 2).
   - 0: the actor sees only its own cell.
   - -1: the actor sees the whole map, also behind blocks, as before this feature (user decision, 2026-12-23: a negative value, because 0 means 0). -1 is the only negative value, so that the same setting is never written in two ways.
2. **What is visible.** Distances are measured between the centres of cells.
   - The own cell is always visible.
   - Another cell can be visible only when `dx² + dy² <= radius²`, so the field of view is a circle.
   - Within the circle *symmetric shadowcasting* decides, as in its [description and reference code](https://www.albertford.com/shadowcasting/). It goes through the four quadrants row by row, `depth` 1, 2, 3... from the actor, with an open range between two slopes, at first -1 and 1:
     - A row has the columns from `floor(depth * start + 1/2)` to `ceil(depth * end - 1/2)`. A slope at the left side of a cell is `(2 * column - 1) / (2 * depth)`.
     - A cell of the row whose object is not transparent, or outside the grid, is *opaque* and closes the range behind it. An opaque cell of the grid in the row is visible, any other cell only when `depth * start <= column <= depth * end`. In both cases it has to be within the circle.
     - All of it is calculated with whole numbers, without rounding errors.
     - So a block is visible when the sight reaches it, and hidden when another one covers it. Today only blocks are opaque; the exit and actors are transparent.
   - It is symmetric: for two cells without a block, one is visible from the other exactly when the other is visible from it.
   - Sight passes between two blocks that touch only by their corners, as an actor does (spec 0011). With radius 1 a diagonal cell is too far to be seen, but the actor can still move there.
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
3. **Observation.** Its form does not change (spec 0004, requirement 8). It lists exactly the visible cells with their objects, an empty one too.
   - Number, access by index and enumeration of the list give the same cells, each once. There is no way to a cell that is not visible.
   - A cell that is not listed is not visible. What the brain knows besides the list stays: its position, the steps left, the size of the grid, and the result of its previous step, also when the cell that blocked it cannot be seen.
   - It still never changes after it was given, also when it is read for the first time later.
4. **Cost.** The visible cells are calculated only when somebody needs them: a brain that reads its observation, or a request for viewing, and then only for the steps and the state of this answer. With the Random brain a step costs the same with every radius. Host neither calculates nor keeps the cells of a whole episode.
5. **Rules that stay.** Movement, *blocked*, map generation, the shortest path (on the whole map) and all figures do not depend on the vision. The Random brain plays a seed alike with every radius.
6. **Comparison.** The radius is one of the settings that *same conditions* compares (spec 0008): series with different radii have different conditions.
7. **Where the setting is.** Everywhere the speed of the actor is: the start of a live run and of a series, a saved live run, presets, `GET /api/options`, the answers of the API, the card of a series, the panel of the figures, the log line of the start of an episode. In the API it is `visionRadius`; an omitted one and `null` are 5, as with the other settings; a value outside the limits is 400.
   - A series from a ready map takes the radius of its own request too, or 5. Only the map comes from a recording (spec 0008, requirement 7), never the radius of its series.
   - Forms: a number field *Vision radius* with the hint that -1 is the whole map.
   - Texts: *5 cells*, *own cell only* for 0, *whole map* for -1.
8. **Stored data.** One migration. Series that exist get -1, because their actors saw the whole map. Presets that exist, also *Default*, get 5. These values are only for the rows that exist: the database has no default of its own that could replace a value of the program, and 0 is saved as 0.
9. **Recordings.** Their format does not change: no visible cells are stored. When an episode is viewed, Host calculates them from the state and the radius of its series or live run, by the same code as for the brain. So the rule exists once, and never in the UI. The recording and the radius of its series are read together and kept and dropped together (spec 0005, requirement 12), so a recording in memory can be viewed with its vision while the database is away.
10. **Viewing through the API.** Every step for viewing and every map after a step (spec 0005, requirement 12) also has `visible`: the cells the actor sees after this step, that is, what a brain would get next. After the last step it is there too.
    - Its form is a list of horizontal runs `{ "y": 3, "from": 1, "to": 5 }`, both ends included, by `y` and `from`, neighbours joined. The runs are as long as possible. With radius -1 it is `null`, and the field is there.
    - The map after a step gets an answer type of its own with the fields it has today and `visible`. The recording as a whole (`GET` of spec 0008), a saved ready map and the map of a request do not have the field. One that is sent in a request is ignored like every unknown field.
11. **Map of the player.** The layer *vision* colours the cells that are visible at the shown step in a light, transparent tint of the actor's own colour: light blue for the blue actor (wish of the user, 2026-12-23). All other cells look as before, nothing is darkened: the user sees the whole map, the actor its part.
    - The layer is over the floor, the blocks and the exit, so visible ones are tinted too and keep their own colour recognizable, and under the trail and the actors. This changes the order of spec 0005, where it was over the trail.
    - The tint comes from the colour of the actor and is not a second colour setting, so that a later enemy in red gets a light red area.
    - A switch *Show vision* at the player, on at first, takes the tint away and nothing else. It is on again when a page is opened. It is disabled with radius -1, where there is no tint.
    - Map and tint always belong to the same step of the same episode, in every way of getting there: playing, stepping back (also to step 0 and past the steps that the browser still has), jumping. Nothing of an earlier area stays.
    - The tooltip of a cell that is not visible adds *not visible*, also when the tint is switched off; never with radius -1.
12. **Docs.** `docs/architecture/glossary.md`: *vision radius*, *visible cell*; *observation* and *same conditions* mention them. `docs/architecture/overview.md`: vision in Simulation and in the flow of viewing. `.claude/rules/simulation.md`: visible cells only on reading, one place for the rule.

## Acceptance criteria
"Visible" in tests is read from the observation of a scripted brain unless said otherwise.

- AC-1 [test]: Given each of the 58 maps of [vision-cases.md](vision-cases.md) in its 8 variants, when the visible cells are calculated, then they are exactly those of the picture. The cases cover the circle, the edges and corners of the map, one block, several blocks, walls and rooms, and a target before, behind and beside blocks. The file with the cases is used by the tests of the engine, of the API and of the UI (AC-10, AC-11); its content is that of the spec. Given a case that is a valid ready map, when a scripted brain reads its observation, then it has the same cells. With radius 1 and two blocks beside a free diagonal cell, the cell is not listed and the move into it succeeds.
- AC-2 [test]: Given the calculation alone (without an episode), all layouts of blocks on a 4x3 and a 12x1 grid, and 200 random 12x12 maps of a fixed seed with shares of blocks from 0 to 50% and the radii 0, 1, 2, 5 and 20, when the visible cells of every free cell are calculated, then they equal those of an independent check in the tests, which uses the lines of sight of `vision-cases.md` and shares no code with the engine. Visibility between two free cells is mutual, no visible cell is outside the circle or the grid, and on a map without blocks every cell within the circle is visible.
- AC-3 [test]: Given an exit behind a block, when the brain reads its observation, then neither the exit nor its cell is found by enumeration or index, and the number of cells is that of the visible ones; after a step to a cell from which it is visible, both are listed.
- AC-4 [test]: Given radius 0 and a blocked and then a successful step, then the second observation has *blocked* as the previous result and only the own cell. Given radius 5 and an observation of the first step that is read for the first time only after the episode has gone on, and then once more, then it has the cells and objects of the first step both times.
- AC-5 [test]: Given radius -1, then every cell of the grid is listed, also behind blocks. Given radius 0, then only the own cell is. Given no radius, then it is 5. Given -2 and 101, then the start of an episode, a live run, a series and a preset are refused with an error that names the setting; -1, 0, 1 and 100 are accepted.
- AC-6 [test]: Given the Random brain and one seed, when episodes run with the radii -1, 0, 1, 5 and 100, then their initial states, steps and results are equal.
- AC-7 [one-off]: Given a Release build and a ready 100x100 map without blocks, where one calculation with radius 100 takes about 50 µs, when the Random brain plays at least 100,000 steps after a warm-up with the radii -1, 5 and 100, then a step takes less than 2 µs with each of them, and the allocated memory per step is the same. When a recording of 100,000 steps on this map with radius 100 is opened at its last 100 steps, then this takes at most 1 second longer than with radius -1, and Host keeps no visible cells of the other steps. The report also has the time and the memory per step of a brain that reads all its cells with the radii 5, 20 and 100, without a limit.
- AC-8 [test]: Given two series that differ only in the radius, then *same conditions* is false; with the same radius it is true.
- AC-9 [test]: Given a live run and a series with radius 7, then the answers of the API have it; the series made by saving the live run has it and a recording equal to the live run. A preset keeps it. A series and a preset with radius 0 have 0 after they were read from the database again, also after a resume. A series started from a step of a recording of the series with radius 7 has 5 when the radius is omitted or `null`, and 0 when 0 is given. The log line of the start of an episode has the radius. `GET /api/options` has its limits and default from the place the validators use.
- AC-10 [test]: Given an episode as a live run and as a recording, when its steps and the map after steps 0, 1 and the last one are read, then `visible` in the raw JSON has exactly the cells that a scripted brain got before the next step, and after the last step the cells of a map written by hand, in the form of requirement 10; the map after step N and step N have the same. With radius -1 the field is there and `null`, with radius 0 it is one run of one cell. The recording as a whole and the saved ready map do not have the field; a `visible` in the map of a request changes nothing. The saved recording still has the format version of spec 0011. For every case of `vision-cases.md` the runs made of the cells of the picture are the ones that the answer has.
- AC-11 [test]: Given the map component (bUnit) and the runs of every case of `vision-cases.md`, then the cells read back from the drawn layer are exactly the visible ones of the picture, with (0, 0) at the bottom left; no cell is drawn twice. Given the player and its page (bUnit) and an episode in which a block hides other cells after each step, then the layer covers exactly the cells of the shown step, with Y flipped, over the objects and under the trail and the actors: going 0, 1, 0, back past the first step that the browser keeps, after a jump whose older answer comes late, and in a live run that Host has played further. The switch is on at first, takes the tint away and brings it back; with radius -1 there is no layer and the switch is disabled. The tooltip of a cell outside says *not visible* with the tint on and off, and never with radius -1.
- AC-12 [test]: Given the forms of Run and Start series (bUnit), then the field has the hint about -1, is filled from the preset, checked against the options and sent. The card of a series and the panel of the figures show *5 cells*, *own cell only* and *whole map*.
- AC-13 [test]: Given a database of the version before this feature with a `Completed` series that has a recording, a `Stopped` series and presets, without *Default*, when the migrations are applied, then the series have radius -1, the recording gives `visible` as `null`, every preset has 5 and *Default* is not there again; a new series without a radius has 5. Applying the migrations again changes nothing.
- AC-16 [test]: Given two series on the same map with the radii 2 and -1, when their recordings are viewed in turn, then each answer has the vision of its own series; a recording in memory is viewed with its vision while the database is stopped; after 10 minutes without a read it is read again with its radius; after its deletion, also during the load, steps and state are 404.
- AC-14 [one-off]: Given Host with the Random brain, when a live run of 30x30 with the default radius is played, stepped back and moved with *Go to step*, then the visible part follows the actor. Given recordings of at least 8 cases of `vision-cases.md` that are valid ready maps, played through the API with radius and map of the case, when they are opened in a browser, then the tinted cells, read from the page by a script and not by eye, are those of the picture at step 0.
- AC-15 [manual]: Given the live run of AC-14, when the user watches it, then only the look is judged, because the right cells are checked by AC-1, AC-2, AC-10, AC-11 and AC-14: the tint is easy to see and light enough: blocks, the exit, the trail and the actor can be told apart in it.

## Constraints and assumptions
- Constraints:
  - The boundaries of ADR 0002. The rule of the vision is in `Domain/` of Simulation, written by us with whole numbers only; no new packages.
  - An observation does not copy the grid (rule of spec 0004).
  - Speed: the limits of AC-7 are far from both sides (a step of about 0.12 µs against a calculation of about 50 µs), so they need no precise method of measuring. There is no limit for a brain that reads its cells.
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
  - a second program with another method (lines of sight) gave the same cells on about 1 million maps, among them all layouts on small grids (`vision-cases.md`);
  - with radius 5 and 20% blocks an actor at a random place of a 10x10 map sees 37% of it on average, on 30x30 6%.
- Verified in the code: the observation, `VisibleCells` and the *vision* place in `MapView.razor` were made for this feature; *same conditions* compares the whole settings record, so a new setting is compared without further work.

## Open questions
- None.
