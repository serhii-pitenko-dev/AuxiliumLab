---
id: 0004-simulation-engine    # <feature>: folder name; dependencies live only in specs/queue.md
status: approved       # draft | approved
approved: 2026-12-21   # date, set by the architect only after the user's explicit approval
---
# Simulation engine: one episode on a grid

## Problem
AiSandBox has no simulation yet: the contexts Simulation and Decision are empty. This feature adds the rules of the world and runs one episode, in which an actor with the Random brain looks for the exit. Series (0007), results and recordings (0008) and the UI (0005) are built on it, so the rules are made and checked here without a database and without parallel runs.

## Scope
- In scope:
  - A grid with blocks, one actor and one exit; random map generation from a seed.
  - Actions, turns, speed, end conditions.
  - The contract between Simulation and Decision, and the Random brain.
  - Running one episode, from settings or from a ready initial state.
  - A repeatable episode: our own random number generator.
  - `Debug` messages of the episode.
- Out of scope:
  - Database, API, UI; series, parallel episodes, the background worker; series and episode ids in the log (feature 0007).
  - The event bus and its events (feature 0007). Until then the caller of an episode receives the step results directly.
  - Statistics; saving, loading and viewing recordings, reading a map from JSON (feature 0008).
  - Limited vision (feature 0009). The transparent characteristic exists, but nothing uses it yet.
  - Enemies, several actors, other brains (A*, scripted, AI), diagonal moves.

## Requirements
1. **Coordinates.** Zero-based integers. X grows from left to right, Y from bottom to top; (0, 0) is the bottom left cell. This is the only coordinate system of the product (engine, database, JSON, API, logs). Only the code that draws the grid flips Y.
2. **Grid objects.** Every object has a position and two independent characteristics: *transparent* (can be seen through) and *passable* (another object can enter its cell). All objects share one base, so a new kind of object is added without changing the existing ones.

   | Object | Transparent | Passable |
   |---|---|---|
   | Block | no | no |
   | Exit | yes | yes |
   | Actor | yes | no |

   The characteristics belong to the kind of object, so data that describes an object holds only its kind, id and position. A cell holds at most one object that is not passable; the actor and the exit can share a cell. An actor also has a stable id, a speed and a brain; speed and brain are settings of the episode, not part of the state of the world.
3. **Settings of an episode.** Values outside the limits are a typed error (`AppException`) that names the setting; nothing is run. Width, height and block share describe a generated map; the other settings apply to every episode.

   | Setting | Default | Limits |
   |---|---|---|
   | Width | 10 | 2 to 100 |
   | Height | 10 | 1 to 100 |
   | Block share, whole %, of the cells without the actor's and the exit's | 20 | 0 to 50 |
   | Maximum number of turns | 200 | 1 to 10,000 |
   | Actor speed, cells per turn | 3 | 1 to 10 |
   | Actor brain | Random | a known brain |
   | Seed | none, always given by the caller | any 64-bit signed integer |

4. **Map generation.**
   - The actor is in the first column (X = 0) and the exit in the last one (X = width - 1), each in a random row.
   - Target number of blocks: `(width * height - 2) * share / 100`, rounded down.
   - All cells except the actor's and the exit's are put in a random order and tried once each, until the target is reached or no cell is left. A cell is skipped when a block there would close the last path from the actor to the exit; a path uses the four move directions. There is no backtracking and no second try: a skipped cell cannot become free for a block later.
   - Ids: the actor is 1, the exit 2, the blocks 3 and up in the order they were placed.
   - So generation always ends and a path always exists. On very small or narrow grids the path itself can take the space: then fewer blocks are placed (for example none on 4x1 with 50%). This is not an error.
5. **Actions.** Up (Y + 1), down (Y - 1), left (X - 1), right (X + 1), stay.
   - A move goes one cell. A move into a cell with an object that is not passable, or over the edge, leaves the actor where it is; the result of the step is *blocked*. This is a normal result, not an error. The other step results are *moved* and *stayed*.
6. **Turn and step.** A *step* is one decision and its action. A *turn* is up to *speed* steps of the actor.
   - Before every step the brain gets a new observation and decides again.
   - Every step uses one of the turn's steps, also a blocked one.
   - *Stay* uses one step and ends the turn at once; the unused steps of the turn are lost and not counted.
7. **End of an episode.**
   - *Exit reached* (success): the actor enters the exit's cell. The episode ends at once, also in the middle of a turn; that turn counts.
   - *Turn limit reached* (failure): the maximum number of turns is used up without reaching the exit.
   - The result holds: outcome, number of turns, number of steps, number of blocked steps, seed.
8. **Observation.** The brain knows the world only through it and cannot change the world with it. It contains:
   - the actor's id and position, and how many steps are left in the turn;
   - the result of the actor's previous step (none before the first one);
   - the grid size and the visible cells with their objects (kind, transparent, passable). In this feature every cell is visible. An empty visible cell is listed too; a cell that is not listed is not visible, so limited vision will not change the contract.

   An observation does not change after it was given: a brain that keeps an old one still sees the world as it was at that step.
9. **Decision.**
   - `IDecisionService.StartEpisode(setup)` gives a session for one episode. Its setup holds only the ids and brains of the actors and the seed, never the map or a ready state: a brain learns about the world only from observations.
   - The session's `DecideAsync(observations)` takes the observations of all actors that act and returns exactly one action for each. A missing or second action for an actor, an action for an actor that was not asked, or an unknown action is a typed error and ends the episode with that error; nothing of that step is applied.
   - The Random brain chooses one of the five actions with equal probability and does not look at the map.
10. **State and changes.**
    - The *state* of the world is the grid size and all objects (kind, id, position). It has no counters, no seed, no speed and no brain.
    - An episode has exactly one source of its world: generation (requirements 3 and 4) or a ready initial state. With a ready state the caller still gives the seed, the turn limit, the speed and the brain; giving both sources or none is a typed error. The engine never changes the layout of a ready state.
    - A ready state is rejected with a typed error when its size is outside the limits of requirement 3, or when it has no or several actors or exits, repeated ids or ids below 1, an unknown kind, an object outside the grid, two objects that are not passable in one cell, the actor already on the exit, or no path to the exit. The actor and the exit can be in any column. The block share is not checked.
    - Every step returns its number, turn, actor, action, result and the list of changes in the world (an empty list for *stay* and for a blocked step).
    - The initial state plus the changes of steps 1 to N gives exactly the state after step N, for every N, including the last one, where the actor and the exit are in the same cell.
    - Any of these states except one with the actor on the exit can be the ready state of a new episode, with any seed. The new episode starts fresh: a new turn with all its steps, all counters at zero, no previous result, a new decision session.
    - The state and the step results are plain data that can be written to JSON and read back without loss (feature 0008 stores them).
11. **Running an episode.** Simulation offers one public operation in its `Contracts/` that runs an episode from a setup:
    - the caller gets, in this order: the initial state once, before the first decision (for a generated and for a ready world); every step result as it happens, with numbers 1, 2, 3...; the episode result once. The engine keeps no list of past steps;
    - what the caller got never changes later, and the caller's input is not modified: several episodes can start from the same ready state at the same time;
    - a step counts from the moment its action is applied to the world. An episode can be cancelled before it starts, between steps and while a brain is deciding (the cancellation is passed to the brain; a decision that comes later is dropped). Then no further step is applied, there is no episode result, and the caller gets the standard `OperationCanceledException`. If the last step was already applied, the episode is finished and its result is given;
    - an exception in a brain or in the caller's own handling of a step ends the episode and reaches the caller unchanged;
    - two episodes share no mutable state.
12. **Randomness.**
    - Our own generator, PCG32 (XSH-RR, 64-bit state) with its published reference output, and bounded numbers without bias (the rejection method of the reference). `System.Random` is not used.
    - Every episode has separate sequences for the map and for each actor's brain. The generator is initialized with the 64 bits of the episode seed as the state and a sequence number: 0 for the map, the actor's id for its brain (ids start from 1). So the map does not depend on the brain, and nothing depends on hash codes or on the order of a collection.
    - Guarantee: the same setup, the same seed and the same version of our code give the same episode, step by step, when the brain is deterministic. A change of the rules or of the brain can change what a seed gives, so old episodes are viewed from a recording, not run again.
    - The generator is in `AiSandBox.SharedKernel`, because Simulation and Decision both need it.
13. **Logging** (rule of feature 0003). `Debug`: the start of an episode (settings, seed), every step (observation in short: position and steps left; decision; result), and one end message: finished with its result, cancelled, or failed. The exception itself is logged by the caller, not here. Nothing at `Information` or above. Values that exist only for a message are not built when `Debug` is off.
14. **Tests.** New projects `AiSandBox.Simulation.UnitTests` and `AiSandBox.Decision.UnitTests`. The whole path with the real Random brain is tested in `AiSandBox.Host.UnitTests` through Host's own registration.
15. **Docs.**
    - `docs/architecture/glossary.md`: turn, step (changed), state, episode setup (what Decision gets of it), grid object, transparent, passable, block, exit, coordinates.
    - ADR 0003: "Rerun guarantee" leaves "Still open" with the decision of requirement 12; the open items that belong to series and results name features 0007 and 0008 instead of 0004; SharedKernel also holds the generator.
    - `.claude/rules/shared-kernel.md`: the generator. `.claude/rules/simulation.md`: turns and steps; the events come with feature 0007. `.claude/rules/frontend.md`: only the drawing code flips Y.
    - `docs/architecture/overview.md`: what exists after this feature.

## Acceptance criteria
"Equal" for states, steps and results means equal content: the same size, the same objects by id, kind and position in any order, the same steps in the same order. Tests may use their own decision service that plays a given list of actions ("scripted"); no new production brain is made for them.

- AC-1 [test]: Given the reference seed and sequence (42, 54), when the generator gives six numbers, then they are `0xa15c02b7 0x7b47f409 0xba1d3330 0x83d2f293 0xbfa4784b 0xcbed606e`. Given the bound 2147483649, for which about half of the numbers are rejected, then the first six bounded numbers from the same start are `559678134 974992175 64156306 1067743306 1273847917 1069982636` (the second number, `0x7b47f409`, is rejected).
- AC-2 [test]: Given many seeds, including 0, negative ones and both ends of the 64-bit range, and several sizes (including 2x1, 2x2, 3x3, 2x10, 10x10, 100x100) with block shares 0, 20 and 50, when maps are generated, then in each the actor is in the first column, the exit in the last, no two objects share a cell, and an independent search finds a path.
- AC-3 [test]: Given a 10x10 grid with a block share of 20, when maps are generated from many seeds, then each has exactly 19 blocks. Given 4x1 with 50, then there are no blocks. Given a map with fewer blocks than the target, then no free cell is left where a block would keep a path.
- AC-4 [test]: Given a fixed list of 100 seeds on a 10x10 grid, when maps are generated, then the actor's row, the exit's row and the blocks each take more than one value over the list.
- AC-5 [test]: Given an actor in a free area, when it does each of the five actions, then its position changes as requirement 5 says; up increases Y.
- AC-6 [test]: Given an actor next to a block and an actor at each edge, when it moves into it, then its position is the same, the step is *blocked* with an empty list of changes, one step of the turn is used, and the next observation has *blocked* as the previous result.
- AC-7 [test]: Given speed 3, when the brain decides right, right, up, then the actor moves three cells in one turn, and the brain got three observations with 3, 2 and 1 steps left. With speed 1 every step is a turn.
- AC-8 [test]: Given speed 3, a maximum of 2 turns and an actor next to a block, when the brain decides blocked move, stay, stay, then the result is *turn limit reached*, 2 turns, 3 steps, 1 blocked step; no step has changes; the observations had 3, 2, 3 steps left and the previous results none, *blocked*, *stayed*.
- AC-9 [test]: Given an exit two cells away and speed 3, when the actor enters it on its second step, then the episode ends at once with *exit reached*, 1 turn and 2 steps. When this happens in the last allowed turn, it is a success too.
- AC-10 [test]: Given each setting just outside its limits, an unknown brain, or both or none of the two world sources, when an episode is started, then a typed error names the setting and no step is run. Each limit value itself is accepted.
- AC-11 [test]: Given each invalid ready state of requirement 10, when an episode is started from it, then there is a typed error and no step is run. A valid one with the actor and the exit in middle columns is accepted and its layout is unchanged.
- AC-12 [test]: Given a small hand-written ready world and a scripted sequence with a move, a blocked step, a stay and the step into the exit, when the episode runs, then the initial state comes first, and the initial state plus the changes gives the hand-written expected state after every step, including both objects in the exit's cell at the end. The same holds after the initial state and the steps were written to JSON and read back.
- AC-13 [test]: Given a state in the middle of a turn of a finished episode, when a new episode starts from it, then its first observation has all steps of a turn left and no previous result, and its counters start from zero.
- AC-14 [test]: Given the real Host registration and the Random brain, when the same setup runs twice, also at the same time as other episodes, then the initial states, all steps and the results are equal. Over a fixed list of seeds more than one sequence of actions occurs. On 2x1, 2x2 and 3x3 grids with block shares 0, 20 and 50 every episode of the list ends with one of the two outcomes and without an error.
- AC-15 [test]: Given the same seed and settings and two scripted decision services, one of which also uses many random numbers of its own sequence, when both episodes start, then their initial states are equal.
- AC-16 [test]: Given a fixed setup and seed, when the episode runs, then the initial state, the steps and the result are equal to a reference stored with the tests. (It guards old seeds against an unnoticed change; that the rules are right is checked by the other criteria.)
- AC-17 [test]: Given 100,000 decisions of the Random brain with a fixed seed, when they are counted, then each action has between 19% and 21% of them.
- AC-18 [test]: Given a decision service that returns no action, two actions, an unknown action, or one valid action for another actor id, when the episode runs, then the caller gets a typed error and nothing of that step is applied. When the service or the caller's step handling throws, then the caller gets the original exception.
- AC-19 [test]: Given a call that is already cancelled, a cancellation while a decision is held back by the test, and a cancellation from the caller's handling of a step, when the episode runs, then no further step is applied and the caller gets `OperationCanceledException` and no result. When the cancellation comes with the step into the exit, then the result is given. The tests use no delays.
- AC-20 [test]: Given an observation, a state and a step result kept from the first step, when the episode goes on, then they are unchanged. Two episodes started at the same time from the same ready state give the same as when run alone, and the ready state is unchanged.
- AC-21 [test]: Given a scripted decision service that records what it gets, when an episode starts from a ready state, then the setup of the session has only actor ids, brains and the seed; an empty cell is listed in the observation.
- AC-22 [test]: Given the engine's log categories and `Debug` on, when an episode finishes, is cancelled or fails, then there is one start message, one message per applied step and one end message that names which of the three it was, and nothing at `Information` or above. Given `Debug` off, then there are no messages.
- AC-23 [one-off]: Given a Release build and a fixed list of seeds, when the same episodes run after a warm-up with the committed log levels and with `Debug` written to the file, then the report has for both: the number of steps, the time and the allocated memory per step, without map generation. The same is measured for a ready world of 10x10 and of 100x100, which shows whether a step copies the grid. There is no limit; the numbers are for the design of feature 0007.
- AC-24 [one-off]: Given the solution, when it is built and `engineering/check-references.ps1` runs, then there are 0 warnings, 0 errors and no violations, `AiSandBox.slnx` contains both new test projects, and `Domain/` and `Application/` of the contexts do not use `System.Random`.

## Constraints and assumptions
- Constraints:
  - The boundaries of ADR 0002: Decision uses only Simulation's `Contracts/`; `Domain/` has no external libraries.
  - A step must not copy the whole grid for the observation: a 100x100 grid has 10,000 cells.
- Trial build: passed 2026-12-21 on a copy of the repository, SDK 11.0.101: both new test projects (MSTest 4.5.3) with `InternalsVisibleTo` and a source-generated `Debug` message in each context. 0 warnings, 0 errors, no reference violations, the tests ran. No new packages.
- Verified 2026-12-21 with a throwaway program in C#:
  - PCG32 written from the reference gave the output of AC-1 ([reference output](https://github.com/imneme/pcg-c/blob/master/test-high/expected/check-pcg32.out));
  - the bounded numbers of AC-1 come from a separate port of the reference code (JavaScript), which also gives the six reference numbers;
  - the placement of requirement 4 always left a path. On grids of 10x10 and larger every share up to 60% fitted; at 50% about 2% of the 2x10 grids got fewer blocks. A 100x100 map with 50% blocks took about 60 ms, a 10x10 map less than 0.1 ms;
  - the Random brain with the default settings reached the exit in 39% of 2,000 episodes (18% with 100 turns, 74% with 500). 200 turns leave room for a better and for a worse brain.
- Documented: the same seed can give other numbers in another major version of .NET ([System.Random](https://learn.microsoft.com/en-us/dotnet/fundamentals/runtime-libraries/system-random)).
- Feasibility checks for the plan stage: none.

## Open questions
- None. The user confirmed the defaults, the limits, the 64-bit seed, the random rows and that *stay* ends the turn (2026-12-21). External review: `reports/spec-review.md`.
