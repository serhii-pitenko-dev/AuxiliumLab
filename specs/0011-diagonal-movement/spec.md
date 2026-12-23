---
id: 0011-diagonal-movement    # <feature>: folder name; dependencies live only in specs/queue.md
status: draft          # draft | approved
approved:              # date, set by the architect only after the user's explicit approval
---
# Diagonal movement

## Problem
An actor moves only in four directions. The user wants it to move diagonally too. The number of actions shapes an AI model, so it is changed before the first one is trained.

## Scope
- In scope:
  - Four new actions in the engine and in the Random brain.
  - The shortest path and the check of a ready map with diagonals.
  - The new actions in recordings, API, journal and trail.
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
3. **Random brain.** It chooses one of the nine actions with equal probability. The same seed therefore gives another episode than before this feature.
4. **Map generation does not change.** A block is still skipped when it would close the last path in the four straight directions. The same settings and seed give the same map as before this feature, and every generated map can also be solved without diagonals.
5. **Shortest path.** The smallest number of steps with all eight directions, each move counting 1. The figures of spec 0008 keep their definitions and use it.
6. **Ready map.** It is accepted when there is a path with the eight directions. A map whose only way is diagonal was refused before and is valid now.
7. **Recordings.** The format version of a recording becomes 2, because its steps can have the new actions. Version 1 can still be read. The format of a ready map does not change and stays at version 1.
8. **UI.**
   - Journal: `Step 12 · Turn 4 · Actor 1: up-right (2,3) → (3,4)` and `... up-right, blocked at (3,3)`.
   - Trail: a diagonal move is a straight line between the centres of the two cells; its arrow points in the direction of the move and ends at the edge of the actor. A blocked diagonal step is a short red mark at the corner of the cell it bumped into, across the direction of the move.
9. **Earlier series.** Series made before this feature are not supported: the user cancels them before the update. The program does not recognize them. It would call an old and a new series *same conditions*, and would continue a stopped old one with the new rules.
10. **Docs.** `docs/architecture/glossary.md`: Action. Comments and rules that name four directions or five actions. Specs 0004 and 0008 stay as they are; this spec replaces their rules about directions, the number of actions and the recording version.

## Acceptance criteria
- AC-1 [test]: Given an actor in a free area, when it does each of the nine actions, then its position changes as requirement 1 and spec 0004 say, and a move uses one step of the turn.
- AC-2 [test]: Given an actor whose diagonal target is a block, or is outside the grid (each diagonal direction, also in a corner of the grid), when it moves there, then its position is the same and the step is *blocked* with an empty list of changes.
- AC-3 [test]: Given a free diagonal target with none, one or both of the cells beside the diagonal taken by blocks, when the actor moves there, then it has moved, in each of the four diagonal directions.
- AC-4 [test]: Given an exit diagonally next to the actor, when the actor moves there, then the episode ends with *exit reached* after 1 step.
- AC-5 [test]: Given 90,000 decisions of the Random brain with a fixed seed, when they are counted, then each of the nine actions has between 10.5% and 11.7% of them.
- AC-6 [test]: Given stored maps that the code before this feature generated for a fixed list of settings and seeds, when the maps are generated again, then they are equal.
- AC-7 [test]: Given small hand-written maps, among them one where only a diagonal way exists and one where the diagonal way is shorter than the straight one, when an episode runs, then its shortest path is the known number. For generated maps it equals the result of an independent search with eight directions.
- AC-8 [test]: Given a ready map with only a diagonal way to the exit, when an episode or a series is started from it, then it is accepted. Given one without any way, then it is refused as in spec 0004.
- AC-9 [test]: Given an episode with all nine actions, moved and blocked, when it is recorded and read, then the steps are equal, the saved version is 2 and the names are those of requirement 1. Given a stored recording of version 1, then it is read as before. An unknown version is still an error.
- AC-10 [test]: Given such an episode as a live run and as a recording, when its steps are read through the API, then the actions have the names of requirement 1.
- AC-11 [test]: Given diagonal steps, when the journal and the trail are built, then the texts are those of requirement 8, the line goes through the centres of the cells, and the mark of a blocked step is at the right corner for each of the four directions.
- AC-12 [one-off]: Given the default settings and the Random brain, when a series of 10,000 episodes has run, then its success rate is between 60% and 66% (an independent model gave 63%, see below).
- AC-13 [manual]: Given a live run with diagonal steps, when the user watches it, then the trail, the arrow and the marks are easy to understand.

## Constraints and assumptions
- Constraints: the boundaries of ADR 0002; no new packages.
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
- Requirement 9: does the user agree that earlier series are not supported? The alternative is to save a version of the rules with every series. Proposed because the database with the earlier series seems to be gone already.
