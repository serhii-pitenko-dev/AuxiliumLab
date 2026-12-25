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
| W-5 | 2026-12-25 | Run | All settings fit in two lines | Four lines on a wide screen (about 2,575 px in the screenshot of the user): the preset with its buttons; six number fields; the brain alone; the seed alone. The number fields are about 400 px wide for values of up to five digits |
| W-6 | 2026-12-25 | New training | The user types width and height of the largest map, also different ones, e.g. 50x10. The stages are proposed, by default at most four of equal steps: 100x100 gives 25, 50, 75 and 100. This is only the default: it can be configured, and the user can change it in the form, for example to only two stages, or none before the map itself | A list of 10x10 to 100x100 in steps of 10 (0013, requirement 2), because the choice also sets the stages: one for every side 10, 20, 30... up to it. **Not only the UI:** the API and the simulation refuse other sizes, and a training stores one side of a square. So by the scope below it gets its own spec; it stays here until that one is written |
| W-7 | 2026-12-25 | New training | The number of episodes is set once for all stages, e.g. 20,000, and can still be changed for a single stage | Every stage has its own field *Episodes* (default 10,000), so the same number is typed once per stage |
| W-8 | 2026-12-25 | New training, page of a training | A very short remark on both pages: the number of episodes is a minimum, and how many more are played depends on the size of the rollout | The page of a training shows 10,177 / 10,000 without a reason. A stage ends with the rollout in which its number is reached (0013, requirement 3) |
| W-9 | 2026-12-25 | New training | The default name stands in the field as real text that can be edited | The name is only a grey placeholder (*PPO 30x30 b20 r5*): it disappears when the user types, so a small change means typing the whole name |
| W-10 | 2026-12-25 | Every page with a map size | A map can be up to 150 cells wide and 100 high (user decision; first 250 on a side, reduced after a comparison with the largest map of Civilization V, 128x80) | At most 100x100 (0004; for trainings 0013). **Not only the UI:** the limit is in the simulation (`EpisodeLimits`, `TrainingLimits`) and is checked by the API. It gets its own spec, perhaps together with W-6 |
| W-11 | 2026-12-25 | Run, journal of the player | The journal is narrower, at least by a third | On a wide screen it takes about 40% of the width (`.journal` in `app.css`: 2 parts, the map 3 parts) |
| W-12 | 2026-12-25 | Every page | The header and the buttons have a blue like the one of Microsoft Azure | The violet that MudBlazor uses as its default primary color |

## Scope
- In scope: the wishes above; only the UI.
- Out of scope: changes of the API, the database or the simulation. A wish that needs one gets its own spec.

## Requirements
Not written yet. Proposals of the Architect, not agreed:
1. W-1: both fields and *As fast as possible* are also next to the settings before the start; the player begins with these values, and they stay changeable while it plays.
2. W-2: the columns of the comparison are in ascending order of the id; the table of the page keeps the newest first.
3. W-3: the settings of a row in one line on a wide screen, with inputs as wide as their numbers need; the range of a value is shown in the field that has the focus or an error, not under every field. The goal could be: four rows without scrolling at 1700 x 950.
4. W-5: line 1 has the preset with its buttons, the brain and the seed; line 2 has the six number fields. The compact form of the fields is the same as for W-3, because both pages use the same component.
5. W-7: one field *Episodes per stage* over the table. A new value there goes into every stage, also into those changed by hand before; after that a single stage can be changed again.
6. W-8: the form has under *Episodes* the text "Minimum; the last rollout is played to its end", the page of a training has the same remark at the column *Episodes*. The word is *rollout*, as in the form and the glossary: *series* and *batch* already mean something else.
7. W-9: while the user has not changed the text, it follows the settings (another largest map gives another name) and Host adds the number of the training as today, e.g. *#17*, because the number is not known before the start. A changed text is taken as it is and no longer follows the settings; an emptied field gives the default again.
8. W-11: the journal takes about a quarter of the width, and the map gets the rest. A line that does not fit is cut as today, with its whole text as a tooltip.
9. W-12: the theme of the application (`UiTheme.cs`) gets the primary color #0078D4 (the blue of the Azure portal) for the header, the buttons, the links and the progress bars; no colors in the pages themselves. Red stays for *Delete* and *Cancel*. Check that the marks and the tint on the map can still be told apart from it.

## Acceptance criteria
Not written yet.

## Constraints and assumptions
- Constraints: the UI rules of ADR 0005 (MudBlazor first, logic outside of `.razor` files).
- Trial build (only for architecture changes, see `stages/spec.md`): not needed.

## Open questions
- W-3: which screen size counts for "fits on the screen"?
- W-4: can the UI get the explored cells of any shown step, also after a jump, from what the API of 0009 gives? If it needs a change of the API, the scope above gives the wish its own spec.
- W-6 (for its own spec), proposals of the Architect, not agreed: a small map gets fewer than four stages, so that a step is not under 10 (30x30 stays 10, 20, 30); a side that cannot be divided evenly is rounded (50x10: 13, 25, 38, 50 by 10); every size can be changed by hand. To measure: does a model that starts on 25x25 instead of 10x10 still learn, and how long does it take?
- W-10 (for its own spec): the same limit for all pages (live run, series, preset, training)? Proposal of the Architect: yes. To consider: the input of a model divides width and height by the limit of the width (`ModelInput.LargestSide`), so with another limit every trained model would get other numbers than it has learned with; the divisor must stay 100, or the input gets a new version. To measure: the drawing of a map with 15,000 cells, the time to generate it, the time of a training.
