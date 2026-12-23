---
id: 0011-diagonal-movement    # <feature>: folder name; dependencies live only in specs/queue.md
status: approved       # draft | approved
approved: 2026-12-23   # date, set by the architect only after the user's explicit approval
---
# Diagonal movement

## Problem
An actor moves only in four directions. The user wants it to move diagonally too. The number of actions shapes an AI model, so it is changed before the first one is trained.

## Scope
- In scope:
  - Four new actions in the engine and in the Random brain.
  - The shortest path and the check of a ready map with diagonals.
  - The new actions in recordings, API, journal and trail.
  - A migration that deletes all earlier series.
- Out of scope:
  - A setting that switches diagonals off: they are always there.
  - Another price of a diagonal move (perhaps with stamina, later).
  - Vision (0009), other brains, other defaults for the size or the block share of maps.

## Requirements
1. **Actions.** Four new ones; with the five of spec 0004 there are nine. Written `up-left`, `up-right`, `down-left`, `down-right` in recordings, the API and the UI.

   | Action | X | Y |
   |---|---|---|
   | up-left | -1 | +1 |
   | up-right | +1 | +1 |
   | down-left | -1 | -1 |
   | down-right | +1 | -1 |

2. **Rule of a move.** A diagonal move follows the rules of every other move (spec 0004, requirements 5 to 7): one cell, one step. Only the target cell decides: when it is inside the grid and has no object that is not passable, the actor moves, otherwise the step is *blocked*. The two cells beside the diagonal are not looked at, so the actor also passes between two blocks that touch only by their corners:

   ```text
   # .
   A #     up-right is allowed
   ```
3. **Random brain.** It chooses one of the nine actions with equal probability and still does not look at the map. So the same seed can give another episode than before this feature.
4. **Map generation does not change.** A block is still skipped when it would close the last path in the four straight directions. The same settings and seed give the same map as before this feature, and every generated map can also be solved without diagonals.
5. **Shortest path.** The smallest number of steps with all eight directions, each move counting 1. It is still one value of the episode result: the figures and the recording filter of spec 0008 keep their definitions and use it.
6. **Ready map.** It is accepted when there is a path with the eight directions. A map whose only way is diagonal was refused before and is valid now. All other checks of spec 0004, requirement 10, stay.
7. **Recordings.** The format version of a recording becomes 2, because its steps can have the new actions.
   - Every new recording has version 2, also one without a diagonal step.
   - Version 1 can still be read (rule of ADR 0003) and knows only its five actions; version 2 knows all nine. Another action, like any other version, is a recording that cannot be read (spec 0008, requirement 6).
   - The format of a ready map does not change and stays at version 1.
8. **UI.**
   - Journal: `Step 12 · Turn 4 · Actor 1: up-right (2,3) → (3,4)` and `... up-right, blocked at (3,3)`. As before, *blocked at* names the cell where the actor is and stays.
   - Trail: a diagonal move is a straight line from the centre of one cell to the centre of the next. The arrow points in the direction of the move; its tip touches the circle of the actor, as with a straight move. A blocked diagonal step is a short red mark in the corner of the actor's own cell, on the side of the target and across the direction of the move. So it is inside the grid also at its edge.
9. **Earlier series.** All series made before this feature are deleted (user decision, 2026-12-23): they were played by other rules, and the program could not tell them from new ones. A migration deletes every series with its results, recordings and ready maps. Presets stay. Host is stopped during the update, and the migrations are applied before the new version is started; a series that was run in between by mistake is deleted by the migration too.
10. **Docs.** `docs/architecture/glossary.md`: Action. Comments and rules that name four directions or five actions. Specs 0004, 0005 and 0008 stay as they are; this spec replaces their rules about directions, the number of actions and the recording version.

## Acceptance criteria
- AC-1 [test]: Given an actor in a free area, when it does each of the nine actions, then its position changes as requirement 1 and spec 0004 say, and a move uses one step of the turn.
- AC-2 [test]: Given an actor whose diagonal target is a block, or is outside the grid (each diagonal direction, also in a corner of the grid), when it moves there, then its position is the same, the step is *blocked* with an empty list of changes, and one step of the turn is used.
- AC-3 [test]: Given a free diagonal target with none, one or both of the cells beside the diagonal taken by blocks, when the actor moves there, then it has moved, in each of the four diagonal directions.
- AC-4 [test]: Given speed 2 and an exit two moves away, when the brain decides a blocked diagonal move, a free move and then a diagonal move into the exit, then the episode ends at once with *exit reached*, 2 turns, 3 steps and 1 blocked step, and the brain is not asked a fourth time.
- AC-5 [test]: Given 90,000 decisions of the Random brain with a fixed seed, when they are counted, then each of the nine actions has between 10.5% and 11.7% of them. Given the fixed setup and seed of spec 0004, AC-16, then the episode equals a new stored reference, whose initial state is the old one.
- AC-6 [test]: Given maps stored before the search was changed, for a fixed list of settings and seeds with a narrow grid, a block share of 50 and a map where a block was skipped because only a diagonal way would have been left, when they are generated again, then they are equal by id, kind and position. Given many seeds, when maps are generated, then an independent search with four directions finds a path in each.
- AC-7 [test]: Given small hand-written maps, among them one where only a diagonal way between two blocks exists and one where the diagonal way is shorter than the straight one, when an episode runs, then its shortest path is the known number. For generated maps it equals the result of an independent search with eight directions.
- AC-8 [test]: Given a ready map with only a diagonal way to the exit, when an episode or a series is started from it, then it is accepted. Given one without any way, then it is refused as in spec 0004.
- AC-9 [test]: Given an episode with *stay* and with each of the eight moves both moved and blocked, when it is recorded and read, then the steps are equal, the saved version is 2 and the names are those of requirement 1. An episode without a diagonal step is saved with version 2 too. A recording of version 1 stored before this feature is read as before. A diagonal action in version 1, an unknown action in version 2 and an unknown version are the error of spec 0008.
- AC-10 [test]: Given such an episode as a live run and as a recording, when its steps are read through the API, then the actions have the names of requirement 1.
- AC-11 [test]: Given diagonal steps in each of the four directions, moved, blocked by a block and blocked by the edge of the grid, also a blocked step followed by another move in the same turn, when the journal and the trail are built, then the texts, the line, the tip of the arrow at the circle of the actor and the corner of the mark are those of requirement 8.
- AC-12 [one-off]: Given the default settings, the Random brain and series seed 11, when a series of 10,000 episodes has run, then none has failed and the success rate is between 60% and 66% (an independent model gave 63%, see below). The report has the rate.
- AC-13 [manual]: Given a live run with diagonal steps, when the user watches it, then the trail, the arrow and the marks are easy to understand.
- AC-14 [test]: Given a ready 3x3 map without blocks, the actor at (0,0) and the exit at (2,2), and the steps right, up, up-right, when a series plays and records it, then the saved shortest path is 2 and the path figure 1.5. With the filter *path to 1.5* the episode is recorded and counted as matching, with *path to 1.49* neither. A series started from step 2 of this recording begins at (1,1) and has the shortest path 1.
- AC-15 [test]: Given a database of the version before this feature with series in the states `Completed`, `Stopped`, `Interrupted` and `Queued`, with results, recordings and a ready map, and with a preset of the user, when the migrations are applied, then there is no series, result, recording or ready map left and the presets are unchanged. Applying them again changes nothing.

## Constraints and assumptions
- Constraints: the boundaries of ADR 0002; no new packages. The migration changes data only, not the schema.
- Speed: no limit and no measurement. A step costs the same; the shortest path is searched once per episode, with eight neighbours instead of four.
- Trial build (only for architecture changes, see `stages/spec.md`): not needed.
- Verified 2026-12-23 with a throwaway program in JavaScript, 20,000 random maps with the default settings (it gives the 39% of spec 0004 for four directions, so the model fits):

  | | Four directions | Eight directions |
  |---|---|---|
  | Random reaches the exit | 39% | 63% |
  | Average shortest path | 13.3 | 9.1 |
  | Blocked steps | 22% | 28% |

  On a 10x10 map no path is shorter than 9, so with 20% blocks there is almost nothing to walk around. To tell good brains apart, larger or denser maps will be needed. This changes no default here.
- Verified in the code: map generation, the check of a ready map and the shortest path share one search (`PathSearch`). Requirement 4 needs it to know both sets of directions.

## Open questions
- None.
