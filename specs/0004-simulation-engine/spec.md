---
id: 0004-simulation-engine    # <feature>: folder name; dependencies live only in specs/queue.md
status: draft          # draft | approved
approved:              # date, set by the architect only after the user's explicit approval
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

   An actor also has a speed and a brain. A cell holds at most one object that is not passable.
3. **Settings of an episode.** Values outside the limits are a typed error (`AppException`) that names the setting; nothing is run.

   | Setting | Default | Limits |
   |---|---|---|
   | Width | 10 | 2 to 100 |
   | Height | 10 | 1 to 100 |
   | Block share, % of the cells without the actor's and the exit's | 20 | 0 to 50 |
   | Maximum number of turns | 200 | 1 to 10,000 |
   | Actor speed, cells per turn | 3 | 1 to 10 |
   | Actor brain | Random | a known brain |
   | Seed | none, always given by the caller | any 64-bit signed integer |

4. **Map generation.**
   - The actor is in the first column (X = 0) and the exit in the last one (X = width - 1), each in a random row.
   - The number of blocks is the block share, rounded down. Blocks are placed one at a time in random free cells. A cell is skipped when a block there would close the last path from the actor to the exit; a path uses the four move directions.
   - So a path always exists. On very small or narrow grids the path itself can take the space: then fewer blocks are placed. This is not an error.
5. **Actions.** Up (Y + 1), down (Y - 1), left (X - 1), right (X + 1), stay.
   - A move goes one cell. A move into a cell with an object that is not passable, or over the edge, leaves the actor where it is; the result of the step is *blocked*. This is a normal result, not an error.
6. **Turn and step.** A *step* is one decision and its action. A *turn* is up to *speed* steps of the actor.
   - Before every step the brain gets a new observation and decides again.
   - Every step uses one of the turn's steps, also a blocked one.
   - *Stay* ends the turn at once.
7. **End of an episode.**
   - *Exit reached* (success): the actor enters the exit's cell. The episode ends at once, also in the middle of a turn; that turn counts.
   - *Turn limit reached* (failure): the maximum number of turns is used up without reaching the exit.
   - The result holds: outcome, number of turns, number of steps, number of blocked steps, seed.
8. **Observation.** The brain knows the world only through it and cannot change the world with it. It contains:
   - the actor's id and position, and how many steps are left in the turn;
   - the result of the actor's previous step (none before the first one);
   - the grid size and the visible cells with their objects (kind, transparent, passable). In this feature every cell is visible. A cell that is not listed is not visible, so limited vision will not change the contract.
9. **Decision.**
   - `IDecisionService.StartEpisode(setup)` gives a session for one episode; `DecideAsync(observations)` takes the observations of all actors that act and returns exactly one action for each. A missing, extra or unknown action is a typed error and ends the episode with that error.
   - The Random brain chooses one of the five actions with equal probability and does not look at the map.
10. **State and changes.**
    - An episode starts either from the settings of requirement 4 or from a ready initial state: the grid size and all objects with their positions and characteristics. Limits of requirement 3 apply to it as well.
    - A ready state is rejected with a typed error when it has no or several actors or exits, an object outside the grid, two objects that are not passable in one cell, the actor already on the exit, or no path to the exit. In a ready state the actor and the exit can be in any column.
    - Every step returns its number, turn, action, result and the list of changes in the world (none for *stay* and for a blocked step).
    - The initial state plus the changes of steps 1 to N gives exactly the state after step N. That state can be the initial state of a new episode, with any seed; its counters start from zero.
    - The state and the step results are plain data that can be written to JSON and read back without loss (feature 0008 stores them).
11. **Running an episode.** Simulation offers one public operation in its `Contracts/` that runs an episode from a setup:
    - the caller gets every step result as it happens, and the episode result at the end. The engine keeps no list of past steps;
    - it can be cancelled between steps; a cancelled episode has no result;
    - an exception in a brain ends the episode and reaches the caller unchanged;
    - two episodes share no mutable state.
12. **Randomness.**
    - Our own generator, PCG32 (XSH-RR, 64-bit state) with its published reference output, and bounded numbers without bias (the reference rejection method). `System.Random` is not used.
    - Every episode has separate sequences for the map and for each actor's brain, all derived from the episode seed. So the map does not depend on the brain.
    - Guarantee: the same setup, the same seed and the same version of our code give the same episode, step by step, when the brain is deterministic. A change of the rules or of the brain can change what a seed gives, so old episodes are viewed from a recording, not run again.
    - The generator is in `AiSandBox.SharedKernel`, because Simulation and Decision both need it.
13. **Logging** (rule of feature 0003). `Debug`: the start of an episode (settings, seed), every step (observation in short: position and steps left; decision; result), the end (result). Nothing at `Information` or above. Values that exist only for a message are not built when `Debug` is off.
14. **Tests.** New projects `AiSandBox.Simulation.UnitTests` and `AiSandBox.Decision.UnitTests`. The whole path with the real Random brain is tested in `AiSandBox.Host.UnitTests` through Host's own registration.
15. **Docs.**
    - `docs/architecture/glossary.md`: turn, step (changed), grid object, transparent, passable, block, exit, coordinates.
    - ADR 0003: "Rerun guarantee" leaves "Still open" with the decision of requirement 12; the open items that belong to series and results name features 0007 and 0008 instead of 0004; SharedKernel also holds the generator.
    - `.claude/rules/shared-kernel.md`: the generator. `.claude/rules/simulation.md`: turns and steps; the events come with feature 0007. `.claude/rules/frontend.md`: only the drawing code flips Y.
    - `docs/architecture/overview.md`: what exists after this feature.

## Acceptance criteria
- AC-1 [test]: Given the reference seed and sequence (42, 54), when the generator gives six numbers, then they are `0xa15c02b7 0x7b47f409 0xba1d3330 0x83d2f293 0xbfa4784b 0xcbed606e`. Bounded numbers stay in range and match the reference method.
- AC-2 [test]: Given many seeds and several sizes (including 2x1, 2x10, 10x10, 100x100) with block shares 0, 20 and 50, when maps are generated, then in each the actor is in the first column, the exit in the last, no two objects share a cell, and an independent search finds a path.
- AC-3 [test]: Given a 10x10 grid with a block share of 20, when maps are generated from many seeds, then each has exactly 19 blocks. Given a grid where the blocks do not fit, then the map has fewer blocks and a path, and no error.
- AC-4 [test]: Given different seeds, when maps are generated, then the rows of the actor and of the exit and the blocks differ between them.
- AC-5 [test]: Given an actor in a free area, when it does each of the five actions, then its position changes as requirement 5 says; up increases Y.
- AC-6 [test]: Given an actor next to a block and an actor at each edge, when it moves into it, then its position is the same, the step is *blocked* with no changes, one step of the turn is used, and the next observation has *blocked* as the previous result.
- AC-7 [test]: Given speed 3, when the brain decides right, right, up, then the actor moves three cells in one turn, and the brain got three observations with 3, 2 and 1 steps left. When it decides right, stay, then the next step belongs to the next turn. With speed 1 every step is a turn.
- AC-8 [test]: Given an exit two cells away and speed 3, when the actor enters it on its second step, then the episode ends at once with *exit reached*, 1 turn and 2 steps. When this happens in the last allowed turn, it is a success too.
- AC-9 [test]: Given a brain that never reaches the exit and a maximum of N turns, when the episode runs, then it ends after exactly N turns with *turn limit reached*.
- AC-10 [test]: Given each setting just outside its limits, when an episode is started, then a typed error names the setting and no step is run. Each limit value itself is accepted.
- AC-11 [test]: Given each invalid ready state of requirement 10, when an episode is started from it, then there is a typed error and no step is run.
- AC-12 [test]: Given a finished episode, when the changes of steps 1 to N are applied to the initial state, then the result is the state after step N, for every N. A new episode can start from any of these states except one with the actor on the exit.
- AC-13 [test]: Given a state and step results, when they are written to JSON and read back, then they are equal to the originals.
- AC-14 [test]: Given the real Host registration and the Random brain, when the same setup runs twice, also at the same time as other episodes, then all steps and the result are the same. With another seed they differ.
- AC-15 [test]: Given the same seed and two different brains, when both episodes start, then their initial states are the same.
- AC-16 [test]: Given a fixed setup and seed, when the episode runs, then the map and the steps are equal to a reference stored with the tests. (A change of the rules that breaks old seeds is then noticed.)
- AC-17 [test]: Given many decisions of the Random brain with fixed seeds, when they are counted, then each action has about one fifth of them.
- AC-18 [test]: Given a decision service that returns no action, two actions or an unknown one for the actor, or throws, when the episode runs, then the caller gets a typed error in the first three cases and the original exception in the last.
- AC-19 [test]: Given a running episode, when it is cancelled, then it stops before the next step and gives no result.
- AC-20 [test]: Given `Debug` is on, when an episode runs, then there is one start message, one message per step and one end message, and nothing at `Information` or above. Given `Debug` is off, then there are no messages.
- AC-21 [one-off]: Given the default settings and a Release build, when 1,000 episodes run one after another with the committed log levels, then the report has the time and the allocated memory per step, and the same for `Debug` written to the file (fewer episodes are enough). There is no limit; the numbers are for the design of feature 0007.
- AC-22 [one-off]: Given the solution, when it is built and `engineering/check-references.ps1` runs, then there are 0 warnings, 0 errors and no violations, `AiSandBox.slnx` contains both new test projects, and `src/` has no `System.Random` in `Domain/` and `Application/`.

## Constraints and assumptions
- Constraints:
  - The boundaries of ADR 0002: Decision uses only Simulation's `Contracts/`; `Domain/` has no external libraries.
  - A step must not copy the whole grid for the observation: a 100x100 grid has 10,000 cells.
- Trial build: passed 2026-12-21 on a copy of the repository, SDK 11.0.101: both new test projects (MSTest 4.5.3) with `InternalsVisibleTo` and a source-generated `Debug` message in each context. 0 warnings, 0 errors, no reference violations, the tests ran. No new packages.
- Verified 2026-12-21 with a throwaway program in C#:
  - PCG32 written from the reference gave the output of AC-1 ([reference output](https://github.com/imneme/pcg-c/blob/master/test-high/expected/check-pcg32.out));
  - the placement of requirement 4 always left a path. On grids of 10x10 and larger every share up to 60% fitted; at 50% about 2% of the 2x10 grids got fewer blocks. A 100x100 map with 50% blocks took about 60 ms, a 10x10 map less than 0.1 ms;
  - the Random brain with the default settings reached the exit in 39% of 2,000 episodes (18% with 100 turns, 74% with 500). 200 turns leave room for a better and for a worse brain.
- Documented: the same seed can give other numbers in another major version of .NET ([System.Random](https://learn.microsoft.com/en-us/dotnet/fundamentals/runtime-libraries/system-random)).
- Feasibility checks for the plan stage: none.

## Open questions
- None from the discussion. Before approval the user confirms the values proposed by the Architect: the defaults and limits of requirement 3, *stay* ends the turn, a random row for the actor and the exit.
