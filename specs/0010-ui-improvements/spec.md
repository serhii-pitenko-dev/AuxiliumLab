---
id: 0010-ui-improvements    # <feature>: folder name; dependencies live only in specs/queue.md
status: draft          # draft | approved
approved:              # date, set by the architect only after the user's explicit approval
---
# Small improvements of the UI

**This draft collects wishes.** New ones are added to the table until the user decides to build them; only then the requirements and the acceptance criteria are written and agreed.

## Problem
The user has tried the UI of 0005 and likes it. Some places can be more convenient. They are not important enough to reopen 0005, and too small for a spec each.

## Wishes
| Id | Date | Page | Wish of the user | Now (0005) |
|---|---|---|---|---|
| W-1 | 2026-12-23 | Run | The speed can be set before the start | *Steps per second* and *Pause between turns* are over the map, so they are there only after *Run* |
| W-2 | 2026-12-23 | Series figures | The series of *Compare selected* go by id, from the earliest to the latest | The highest id is first (series 9, then series 6) |
| W-3 | 2026-12-23 | Start series | The rows are more compact: four of them already do not fit on the screen. Perhaps one line per row, or less space between the lines; the inputs for width, height, block share and so on do not need to be so wide | At 1700 x 950 one row is 280 px high, and the page with four rows 1,511 px. A row has a title, a line with the preset and two lines of fields |
| W-4 | 2026-12-24 | Map of the player | The map shows the cells that the actor has already explored: every cell it has seen so far in the episode, apart from the ones it sees now | Not shown. Builds on 0009, which tints only the cells that are visible at the shown step and leaves explored ones out |

## Scope
- In scope: the wishes above; only the UI.
- Out of scope: changes of the API, the database or the simulation. A wish that needs one gets its own spec.

## Requirements
Not written yet. Proposals of the Architect, not agreed:
1. W-1: both fields and *As fast as possible* are also next to the settings before the start; the player begins with these values, and they stay changeable while it plays.
2. W-2: the columns of the comparison are in ascending order of the id; the table of the page keeps the newest first.
3. W-3: the settings of a row in one line on a wide screen, with inputs as wide as their numbers need; the range of a value is shown in the field that has the focus or an error, not under every field. The goal could be: four rows without scrolling at 1700 x 950.

## Acceptance criteria
Not written yet.

## Constraints and assumptions
- Constraints: the UI rules of ADR 0005 (MudBlazor first, logic outside of `.razor` files).
- Trial build (only for architecture changes, see `stages/spec.md`): not needed.

## Open questions
- W-3: is the compact form also wanted for the settings on Run, which use the same component?
- W-3: which screen size counts for "fits on the screen"?
- W-4: can the UI get the explored cells of any shown step, also after a jump, from what the API of 0009 gives? If it needs a change of the API, the scope above gives the wish its own spec.
