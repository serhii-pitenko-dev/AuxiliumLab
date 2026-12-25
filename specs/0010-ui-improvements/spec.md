---
id: 0010-ui-improvements    # <feature>: folder name; dependencies live only in specs/queue.md
status: draft          # draft | approved
approved:              # date, set by the architect only after the user's explicit approval
---
# Small improvements of the UI

## Problem
The user has tried the UI of 0005 to 0013 and likes it, but some places waste space or clicks: settings that need four lines on a wide screen, a journal that is too wide, the same number typed for every stage. And on a large map nobody can see where the actor has already looked.

## Scope
- In scope: the wishes of the user, collected from 2026-12-23 to 2026-12-25:

  | Id | Wish | Requirement |
  |---|---|---|
  | W-1 | Run: the speed can be set before the start | 3 |
  | W-2 | Compare series: from the earliest to the latest | 6 |
  | W-3 | Start series: rows are so compact that four fit on the screen | 4 |
  | W-4 | The map shows the cells that the actor has explored | 7, 8 |
  | W-5 | Run: all settings in two lines | 2 |
  | W-7 | New training: episodes for all stages at once | 9 |
  | W-8 | Training: a remark that the number of episodes is a minimum | 10 |
  | W-9 | New training: the default name is real text | 11 |
  | W-11 | The journal of the player is narrower | 5 |
  | W-12 | The blue of Microsoft Azure | 12 |
- Out of scope:
  - Maps up to 150x100 and free stages (W-6, W-10): spec 0015.
  - Explored cells of enemies (spec 0014): too many colours on one map.
  - A dark theme; layouts for phones. Narrow windows only have to stay usable: the fields go on in the next line.

## Requirements
Sizes are measured in a browser window with 1700 x 950 pixels for the page and 100% zoom.

### Forms of an episode
1. **Compact fields** in Run and Start series. A field is as wide as its largest value and its label need, labels are short (*Speed* for *Actor speed, steps per turn*), and the full label is the tooltip and the name for screen readers. The range of a value, or another hint, is shown only while the field has the focus; an error is always shown. Neither moves another field. *Save as preset* and *Delete preset* are icons with a tooltip.
2. **Run.** The settings have two lines: preset with its buttons, brain, seed; then the six numbers and the fields of requirement 3.
3. **Speed before the start.** *Steps per second*, *Pause between turns* and *As fast as possible* are also in the settings of Run, there also without a live run. They are the same values as at the player: a change in one place is shown in the other, and the next live run begins with them. The defaults stay.
4. **Start series.** A row has all its fields in one line: preset, brain, the six numbers, episodes, threads and, when it is not common, the seed. Four rows, with *Record episodes* off and without messages, fit in the window without scrolling, with the button *Add a row*.

### Player and comparison
5. **Journal.** It takes a quarter of the width of the player, the map gets the rest. A line that does not fit is cut as today and has its whole text as the tooltip. When the journal does not fit next to the map, it goes under it, as today.
6. **Comparison.** The columns are in ascending order of the id of the series. The table of *Series figures* stays newest first.
7. **Explored cells.** The map marks every cell that the actor has seen in the episode up to the shown step and does not see now. The episode begins with its initial state, also when that is a step of a recording.
   - They are light grey: darker than cells that were never seen, clearly lighter than a block, and not blue. Cells that are visible now look as today.
   - It works at every step, also after a jump and backwards, in live runs and recordings, also in old recordings.
   - A switch *Show explored* next to *Show vision*, on at first, kept by the page like that one. The two do not depend on each other: with vision off, all cells seen so far are grey. When the actor sees the whole map, the switch is disabled and nothing is marked.
   - It is only for the viewer. No brain gets anything new, and nothing of it is stored.
8. **API of the explored cells.** The answer with the map after a step gets `explored`: all cells seen from the initial state up to this step, those visible now included. A step gets `newlySeen`: the cells that were seen for the first time in this step. Both in runs like `visible`, both null when the actor sees the whole map. So the browser can go forward and back without asking again.
   - Host calculates them only when somebody reads, each step at most once per opened episode; the play itself does not get slower.

### Training
9. **Episodes per stage.** A field over the table of the stages, with the limits of the field in the table and the same default. When it is left or *Enter* is pressed with a valid new value, the value goes into all stages, also into those changed by hand before. After that a single stage can be changed again. Stages that appear later, with a larger map, have this value too.
10. **Remark.** Under the table of New training and of the page of a training: *The number of episodes is a minimum: the last rollout is played to its end.*
11. **Name.** The field has the default name as text (*PPO 30x30 b20 r5*). While the user has not changed it, it follows the settings, and Host makes the name with the number of the training as today; the hint says that the number is added. A changed text is sent as it is and no longer follows. An empty field, when it is left, or the default typed again is the default again.

### Look
12. **Colour.** The primary colour of the theme and the bar at the top are #0078D4, set in one place (`UiTheme`), so that buttons, links, switches, progress bars and the bar follow. Red stays for *Delete* and *Cancel*, yellow for warnings. The colours of the map do not change.

## Acceptance criteria
"In the browser": with the window of the requirements.

- AC-1 [one-off]: Given Run in the browser, then all settings are in two lines; a field in focus shows its range, a wrong value its error, and no other field moves.
- AC-2 [one-off]: Given Start series in the browser with four rows and the defaults, then every row has its fields in one line, and the four rows and *Add a row* are visible without scrolling. At a width of 1000 px every field can be reached and read.
- AC-3 [test]: Given the forms (bUnit), then a field shows its range only with the focus and its error always, also one from the server; every field and icon button has its full label for screen readers.
- AC-4 [test]: Given Run without a live run (bUnit), when speed, pause or *as fast as possible* is set and a run is started, then the player begins with it. A change at the player is in the settings, and the other way round; a value outside its limits is an error and changes neither.
- AC-5 [one-off]: Given the player in the browser with 1700 and 2560 px, then the journal has 23% to 27% of the width of the player. A cut line shows its whole text as a tooltip.
- AC-6 [test]: Given the series 9, 6 and 12 ticked in this order, when they are compared, then the columns are 6, 9, 12, each with its own figures; the table stays newest first.
- AC-7 [test]: Given hand-written episodes with blocks, a blocked step, a *stay* and a return to seen cells, then `newlySeen` of every step and `explored` after every step are those calculated by an independent union of the visible cells, for the radii 0, 1, 5 and -1 (null), whatever part is read first and also by several readers at once. A page of steps from the middle is equal to the same steps read from the start. An episode that begins from a step of a recording begins without explored cells of before.
- AC-8 [test]: Given the player (bUnit), when it goes forward, back and jumps, then the grey cells are exactly `explored` without those visible now; with *Show vision* off all of `explored`; with *Show explored* off none; with the whole map visible none and the switch is disabled. A jump that an older answer overtakes shows the cells of its own step.
- AC-9 [one-off]: Given a recorded episode of at least 10,000 steps on 100x100 with radius 100, when the map after its last step is asked for first, then the answer takes less than 1 second. Given 1,000 episodes of a series before and after the change, then no code of this feature runs in them (checked in the diff).
- AC-10 [test]: Given the form of a training (bUnit), when *Episodes per stage* is changed to 20,000, then all stages have it, also one changed by hand before; then one stage can be changed alone; a stage that appears later has 20,000; an invalid value changes no stage. The numbers that are sent are those of the table.
- AC-11 [test]: Given the form of a training (bUnit), then the name follows map, block share and radius until it is changed; unchanged it is not sent, so that the training gets its number; changed it is sent as typed and does not follow; emptied or typed back it is the default again. An error of the server about the name is shown at the field.
- AC-12 [test]: Given both pages of a training (bUnit), then the remark of requirement 10 is there.
- AC-13 [one-off]: Given every page in the browser, then nothing is violet; *Delete* and *Cancel* are red; white text on #0078D4 has a contrast of at least 4.5 to 1.
- AC-14 [manual]: Given the player on a 30x30 map, when the user watches an episode, then explored, visible and unknown cells can be told apart at a glance, and the pages look good in the new layout and colour.

## Constraints and assumptions
- Constraints: the UI rules of ADR 0005 (MudBlazor first, logic outside of `.razor` files). No new packages, no migration.
- Trial build (only for architecture changes, see `stages/spec.md`): not needed.
- Verified in the code, 2026-12-25: the browser keeps at most 1,000 steps, so it cannot know the explored cells after a jump (requirement 8). The visible cells depend only on the cell of the actor, because blocks do not move; so an episode needs at most one calculation per cell of the map, about 50 µs each at radius 100 (spec 0009, AC-7): 0.5 seconds on 100x100 in the worst case.
- Assumption: the fields of a row of Start series fit in one line at 1700 px (estimate 1,500 px with short labels and icon buttons).
- Feasibility checks for the plan stage: none.

## Open questions
- None.
