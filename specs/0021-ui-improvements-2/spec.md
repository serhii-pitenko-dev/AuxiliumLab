---
id: 0021-ui-improvements-2    # <feature>: folder name; dependencies live only in specs/queue.md
status: approved       # draft | approved
approved: 2026-12-31   # date, set by the architect only after the user's explicit approval
---
# Improvements of the UI, the statistics and the enemies, and faster tests

> Points marked **(proposed)** are choices of the architect. The user approved them with the whole text on 2026-12-27. Reopened and approved again by the user on 2026-12-31 for W-14 only: the place of the time left (requirement 9) and requirement 43.

## Problem
Old trainings, series and recordings pile up, and today they can only be removed one by one (recordings: only all of a series). A few other places of the UI mislead or lack information: the name of a new training stops following the settings once the user has typed one, the preset buttons seem to belong to the brain, a running training does not say how long it will still take, and to repeat a training or run with one change, all its settings have to be typed again.

Two things are missing in what the statistics and the settings say: how often actors walk into walls and into each other, and a number of enemies that fits the size of the map.

Besides, the full test run takes 15 to 22 minutes, nearly all of it in the integration tests, and it runs several times per feature. That slows every spec, this one included.

All of it is one spec by decision of the user (2026-12-27). It has five parts, built in this order; each can be built and tested alone: **T** faster tests (36 to 41), first, so that the other parts already gain from it, **A** lists and forms (requirements 1 to 8, 10; the name gets the way of setting the enemies with B), **B** ways to set the enemies (20 to 31), **C** *Start similar* and *Run* from a training (11, 32), after B because they copy its setting, **D** blocked steps, collisions and time left (9, 12 to 19), and last the tooltips, the names in lists and the one-row layout of New training (33 to 35, 42), because they cover the fields of all parts.

## Scope
- In scope:

  | Id | Wish | Requirement |
  |---|---|---|
  | W-1 | Select several rows in every list and delete them together (2026-12-27) | 1 to 6 |
  | W-2 | New training: the name changes when the conditions change (2026-12-27) | 7 |
  | W-3 | Preset: save and delete stand where they belong (2026-12-26, confirmed) | 8 |
  | W-4 | Running training: about how much time is left, for the stage (2026-12-26, confirmed) and for the whole training (2026-12-27) | 9 |
  | W-5 | New training: the default threshold of found exits is 55% instead of 80% (user decision, 2026-12-27) | 10 |
  | W-6 | Start a new training or run from an existing one, with its parameters filled in and free to change (2026-12-27) | 11 |
  | W-7 | Statistics: how often the hero walks into a wall, the hero into an enemy, an enemy into an enemy (2026-12-27) | 12 to 19 |
  | W-8 | Enemies: a dropdown with the ways to set them: fixed number, percentage of the cells, by area, by side (2026-12-27) | 20 to 31 |
  | W-9 | From a finished training open Run with the settings of the training and its model (2026-12-27) | 32 |
  | W-10 | Clear labels, and a tooltip that explains every setting (2026-12-27) | 33, 34 |
  | W-11 | Lists: readable names with a very short explanation in brackets (2026-12-27) | 35 |
  | W-12 | Tests: a much shorter full run, and only one full run per spec, at its end (2026-12-27) | 36 to 41 |
  | W-13 | New training: the settings in one row, every label on the line of its value (2026-12-27) | 42 |
  | W-14 | How long one episode takes: per stage of a training, and as a value of its own in the reports, not in a chart; the time left per stage in the same table (2026-12-27, 2026-12-31) | 9, 43 |
- Out of scope:
  - Undo, a recycle bin, or deletion by a filter ("all failed").
  - Stop or resume of several rows at once.
  - Deletion on the page Charts. Its lists and those of its dialogs choose what is drawn; nothing is deleted there.
  - Other names: existing trainings keep theirs, series have none.
  - A reward or penalty for a blocked step or a collision: not decided. A change of the rules of movement, of the placing and of the order of the random numbers.
  - Enemies that walk into blocks, the edge or the exit; other useless moves, for example walking in circles or *stay*.
  - Blocked steps of trainings, and collisions of trainings and series, from before this feature: the numbers were not saved.
  - Fewer or weaker tests, shorter waiting times inside a test, several Hosts in one test process; the tests of `ml/`.
  - A number of enemies of its own for every stage; ready maps, whose enemies are on the map.

## Requirements

### Delete several rows
1. **Where.** Every list of saved things has a tick box per row and the button *Delete selected*:

   | Page | What is deleted |
   |---|---|
   | Trainings | the training with its data and models, as *Cancel* on its page |
   | Executions, *Series runs* and *Live runs* | the series with its results and recordings, as *Cancel* in its row |
   | Series figures | the same series; the ticks that exist there for *Compare selected* are used |
   | Recordings of a series **(proposed)** | the recordings of the ticked episodes; the series and its figures stay |

2. **Ticking.** A click on the box does not open the row. The box in the header ticks or unticks all rows of the shown page. When the list has more pages, *Select all N* then ticks the rows of all of them, as they are at this moment: their ids come from Host in one consistent read of the list with its filter, not from reading page after page, because rows shift between pages while something is added, deleted or finished. N is the number of these ids. If the read fails, nothing more is ticked. A row that is added or gets into the list later is not ticked. Ticks stay when the list is read again and on another page; the two lists of Executions have their own. The page says how many rows are ticked and has *Clear selection*. A row that no longer exists loses its tick. Leaving the page forgets the ticks, and so does another series on the page of the recordings: a recording is ticked by series and episode, never by the episode number alone. *Delete selected* is disabled without a tick. What the dialog of requirement 4 confirms is a fixed set of ids; it is not calculated again.
3. **Unfinished rows** (user decision, 2026-12-27). All rows can be ticked and are deleted in one batch: queued, running, stopped and interrupted ones too, as *Cancel* already deletes them in every state. The dialog of requirement 4 names them separately. A running one is ended first. For recordings the existing rule stays: not while their series is running.
4. **Confirmation.** One dialog for all: how many are deleted, what goes with them, which of them are not finished, and that it cannot be undone. Up to 10 are listed by name or id, then *and N more*. The button is red.
5. **Result.** The rows are deleted one after another, each completely or not at all in the database; one refusal does not stop the others. A running one is ended before it is deleted, so when its deletion then fails, it stays as an ended one (as with *Cancel* today).
   - Newer trainings go before older ones, so that a waiting training that plays against the model of another ticked training does not block it.
   - While it runs, the page shows *N of M*, and no second deletion can be started there.
   - At the end one message says how many are deleted. Those that were refused stay ticked and are named with the reason, for example the series, presets or trainings that still use the model (`ModelInUse`).
   - A row that somebody else has deleted in the meantime counts as deleted.
   - Recordings: each deletion waits for the queue like *Delete all recordings*, so a series that is resumed in between refuses the rest. The results of the episodes and the copies of ready maps stay. The freed places can be filled when the series is resumed (spec 0008), a deleted recording can no longer be played, and the saved number of recordings follows.
   - When Host or the database cannot be reached, the rest is not tried. The message says that the outcome of the last one is not known, and the list is read again: a row that is gone loses its tick, the last one and those not tried keep it. If that read fails too, the bar *unavailable* stays. Nothing is sent twice.
   - Leaving the page sends no further deletions; what was sent is finished.
6. **Existing buttons** stay: *Cancel* of a series and a training, *Delete all recordings*.

### New training
7. **Name** (user decision, 2026-12-27; replaces requirement 11 of spec 0010). The automatic name is made as today (specs 0014, 0015) from who learns, the largest stage, the block share, the radius and the enemies, for example `PPO hero 30x30 b20 r5 e3` (`e3`: 3 enemies, requirement 26).
   - By default the name follows the settings, also after the user has typed one: every change of a setting of the form sets the automatic name again. So a typed name counts only when typing it was the last change. A setting that is left without a change, and an error of the server, do not touch the name.
   - A small checkbox at the field, *Keep my name*, is off by default. While it is on, no setting changes the name. Switching it on keeps the text that is there; switching it off sets the automatic name at once.
   - The hint of the field (requirement 42: with the focus and in the tooltip) says what holds now: the name follows the settings and gets the number of the training; or a typed name that the next change of a setting replaces; or a name that is kept.
   - An emptied field gets the automatic name when it is left; with *Keep my name* it is an error of the form, *Enter a name or switch off Keep my name*.
   - Only the automatic name is made by Host and gets the number of the training. A typed or kept name is sent as it is.
   - **(proposed)** The automatic name also has the speed of the learning side, `s3`, after the radius: `PPO 30x30 b20 r5 s3`.
   - The name that Host makes and the one in the form are always the same text, except for the number. The text has at most 39 characters with the largest values, so with a number of up to 9 digits it stays within 50.
   - When both sides learn, radius and speed are those of the hero, as today the radius. Decimals have a point. Without enemies (value 0) there is no `e`, in every way.
   - Whether a name is automatic, typed or kept is remembered, not guessed from its text: a typed name that equals the automatic one is a typed one.

### Presets
8. **Buttons** (Run, Start series). *Delete* is inside the open list of presets, at each name, as a button of its own next to the button that chooses the preset (a popup with a list of two buttons per line, because an entry of a select field cannot contain a button for a keyboard); it asks first, does not choose the preset, and is disabled for the last one. *Save as preset* stands directly at the field *Preset*, and a clear gap separates both from *Brain*. Both can be reached by keyboard and have a label for screen readers. After a deletion, a *no* or a refusal the focus is in the list again. The limits of lines and rows of spec 0010 (requirements 2 and 4) still hold.

### Page of a running training
9. **Time left.** The page shows about how much time the current stage still needs, and a rough estimate for the whole training.
   - *Stage*: the episodes that are missing in it, multiplied by the time per episode in the *window*: the latest whole learnings of this stage, with the playing before each and the pauses for learning, as few as contain at least 3 learnings and at least 30 ended episodes. A learning is one answer of the trainer in which it has learned; when both sides learn in it, it counts once. Measured are the time and the ended episodes since the answer with learning before it, also when no episode has ended. What has been played since the last one is not in the time per episode, but its episodes are no longer missing. Thirty episodes alone can lie inside one rollout and would miss the pauses.
   - *Whole training*, marked with *roughly*: the time of the stage and the episodes of all waiting stages, multiplied by the same time per episode, as if they were played at the speed of now. It gets better with every stage. With the last stage only one number is shown.
   - A tooltip says from how many episodes and learnings both are calculated, that without enemies the last rollout is played to its end, and that the rough number is usually too low while larger maps are still to come and too high when the training ends early below its threshold.
   - While the window is not full, also at the start of every stage, *not known yet* is shown for both. When the number of episodes is reached and the stage has not ended yet, it shows *finishing*, also with a window that is not full, and the whole training has the time of the waiting stages. Nothing is shown when the training is not running, also when a stage of a failed training still has the state *Running*. After a restart of Host the window begins again.
   - *Place* (user decision, 2026-12-31): the table of the stages has the column *Time left* after *Time per episode* (requirement 43). The running stage has *about* and its time, *finishing* or *not known yet*; a waiting stage *roughly* and its episodes multiplied by the time per episode of the window, or *not known yet*; every other stage, and all of them when the training is not running, a dash. The time of the whole training stands in the heading that says that the training is running. There is no line of its own above the table any more. The tooltip is at the head of the column and at the time in the heading, with the mouse and the keyboard.
   - All are rounded so that they do not pretend to be exact, halves up: *less than a minute* below 1 minute, to minutes up to 1 hour, to 5 minutes from there on.

### Default threshold
10. **Threshold, % of found exits.** The default for a new training without enemies is 55 instead of 80, in the form and for a request without a threshold. This changes spec 0013, requirement 2 and spec 0014, requirement 19 only in this number.
   - Existing trainings, also waiting ones, keep the threshold they were started with. A value typed by the user stays.
   - The default of a training with enemies stays 30.
   - The default follows the settings only until the user has typed or copied a threshold, also when the typed number equals the default.
   - **(proposed)** The fixed 80% that marks a stage without enemies in a training with enemies stays: it is not a setting, does not decide about the early end, and is calculated when a training is read, so another number would also change the marks of old trainings. Today it is the same constant as the default, so the two are separated in Host, in the options and in the form.

### New one from an existing one
11. **Start similar.** A training, a series run and a saved live run have the button *Start similar*, in every state. It opens the form of a new one, filled with the settings of the existing one; the user can change everything, and nothing starts before *Start* or *Run* is pressed. The existing one does not change.

    | From | Where the button is | Opens |
    |---|---|---|
    | Training | its page and its row in Trainings | New training |
    | Series run | its row in Executions | Start series with one row |
    | Saved live run | its row in Executions | Run |

    - Copied is everything that the form has: for a training who learns, map settings, brain or model of the opponent, enemies, rewards, threshold and the table of stages as it was started, not a new proposal; for a series the episode settings, brain or model, number of episodes, threads and recording; for a live run the episode settings and brain or model. Results, progress and state are not copied. The values are the saved ones, also where today's defaults differ.
    - Threads of a series: what was requested last, empty when it was automatic. The API gives that value next to the number that was used; today it gives only the used one. The size for *Propose stages* and *Episodes per stage* are helpers that are not saved: the size gets that of the largest stage, *Episodes per stage* the default, and neither changes the copied stages.
    - Start series: *Same seed for all* is on with the copied seed in the common field, and the recording settings are those of the series.
    - The name of a training is not copied, because names are unique: the field has the default name of requirement 7, which follows the settings, and *Keep my name* is off. The form says from which one it was filled.
    - **(proposed)** The seed is copied and stands in its field, which can be emptied with one click for a new one. With an equal seed and equal maps the effect of one changed setting can be compared; a hint at the field says for a series and a live run that an equal seed with equal map settings gives equal maps, and for a training that this holds for its first episodes, but not for later stages when their lengths or numbers of episodes change. A saved live run gives its own map again.
    - When a model that was used is deleted, its field is empty and marked, and the form cannot be sent before another brain is chosen. A value that is no longer allowed is shown with its error; it is not corrected silently.
    - A series on a ready map cannot be started in the UI yet (spec 0016), so its button is disabled with this reason.
    - When the existing one was deleted in the meantime, the form says so and has its defaults.
    - A reload of the page fills the form again from the same one.
    - The form is filled once for each source. While options, models or the source are still being read, it cannot be started; an answer that comes late, or for a page that was left, never replaces a value of the user. When the source cannot be read (503), the form says so and offers to try again; only *not found* gives the defaults.
    - Every start has a request key of its own, as today; the copied training or series is never started again.

### Watch a training
32. **Run from a training.** The button *Run* on the page of a training opens the form Run with the settings of the training, so that the user only has to press *Run* there. Today it fills in only the model and its vision radius; everything else comes from the default preset, for example another map and no enemies.

    | Field of Run | From |
    |---|---|
    | Width, height, maximum turns | the stage: the last one that has finished |
    | Block share, speed of the hero | the training |
    | Brain and vision radius of the hero | its new model; when only the enemies have learned, the brain or model that played the hero |
    | Enemies: way, value, distance, speed | the training; the value 0 when the stage was without enemies |
    | Brain and vision radius of the enemies | their new model; when only the hero has learned, the brain or model that played them |
    | Seed | empty, so that a new map is played |

    - The user can change everything before the start, and nothing starts by itself. The form says from which training and stage it was filled. A reload fills it again.
    - Every finished stage in the table of the stages has a *Run* of its own, for its map, turns and enemies. It plays with the model that the training has now, not with the one from the end of that stage, because only the latest is kept; the tooltip says so.
    - *Last finished* is the last stage in their order that is reached, missed or finished; a stage that is still *Running* in a failed training, or waiting after an early end, is not one.
    - A joint training has one *Run* with both models instead of a button for each side. When only one side has a model, the other field is marked and the user chooses a brain.
    - **(proposed)** *Start series* on the same page fills its row in the same way, also from a stage; number of episodes, threads and recording are the defaults, and the common seed is empty.
    - As today the buttons are there when the training has a model that can be chosen: *Completed*, or *Failed* with at least one finished stage, and in both cases at least one side that has learned and has a model. A training whose stages ended without any learning (spec 0014) has no *Run*, only the reason. A model or brain of the enemies is only required when the stage has enemies; when the user switches them on, a deleted one has to be replaced. A deleted model of the opponent and values that are no longer allowed are treated as in requirement 11.
    - The rewards, the threshold and the number of episodes of the training have no meaning in Run and are not taken over.

### Blocked steps and collisions
*Share of blocked steps* of a series exists since spec 0008, but only in the opened panel of *Series figures* and in the comparison. A training counts the blocked steps of the hero and then drops them. What the rules do today (spec 0014, requirements 5 and 6; they do not change):

| Move | Result today | Counted today |
|---|---|---|
| Hero into a block or over the edge | *blocked*, the episode goes on | in *blocked steps* |
| Hero into an enemy | a normal move; the episode ends as *caught* | as *caught*, not who walked into whom |
| Enemy into the hero | the same | the same |
| Enemy into another enemy | *blocked*, the episode goes on | no |
| Enemy into a block, over the edge, into the exit | *blocked*, the episode goes on | no |

12. **Figures.** Always calculated from sums, never as a mean of shares, so models with long and short episodes can be compared; over the won and lost episodes.

   | Figure | Definition |
   |---|---|
   | *Blocked steps* | blocked steps of the hero / all steps of the hero, as in spec 0008. Only blocks and the edge can block the hero, so an enemy is never in it. |
   | *Walked into an enemy* **(proposed)** | episodes that ended because the hero entered the cell of an enemy that was in its view at that decision / all *caught* episodes |
   | *Enemies in each other's way* **(proposed)** | steps of enemies that were blocked by another enemy / all steps of enemies |

   - *In its view* means: before this step the cell of the enemy was visible for the hero by its vision radius and the blocks, whatever the brain or model does with it. Radius -1: always. After the move both stand in one cell, so it is decided before it. The program cannot know whether a brain did it on purpose. A model that was trained without enemies does not get them as input, so it cannot avoid them; the tooltip says so.
   - An episode has at most one *walked into an enemy*, because it ends then. The other *caught* episodes are those in which an enemy entered the cell of the hero, or the hero entered one that it did not see.
   - Without anything to divide by (no step, no *caught* episode, no enemies) there is no value, which is not 0.
   - A blocked step is counted once, also when several follow each other; *stay* is one step. The step that ends the episode counts. Failed episodes do not count, episodes that end by the maximum of turns do. All sums have 64 bits.
   - The tooltip of a value has the numbers behind it, for example *1 of 2 caught episodes*.
13. **Series figures.** The table gets the column *Blocked steps*. The panel and the comparison get the two other figures.
14. **Charts, runs.** All three are values of the vertical axis (spec 0019, requirement 20). *Blocked steps* works for all completed series, also old ones. A share of 0 is a bar of height 0 with its value, a missing one has no bar.
15. **Charts, trainings.** All three are values of the vertical axis (spec 0019, requirement 13), one line for the training, also a joint one, as long as one of its sides is shown. A point without the value is left out and the line joins its neighbours (spec 0019, requirement 14); a training without any value has no line and is named with the reason. Every point saves the sums that they need. The axis has the fixed range of a share, 0 to 100%.
16. **Page of a training (proposed).** The table of the stages gets the column *Blocked steps*, and with enemies also the two others: over the latest episodes of the stage, the same up to 1,000 as *Found exits*.
17. **Old data.** What was not saved has no value: *—* in a table, no line or bar in the chart, with the reason in words. A migration adds the columns and changes no existing value. A series that is resumed after the update has episodes with and without the new numbers; the two new figures are calculated only from those that have them, above and below the line of the fraction, and the page says from how many episodes: with 2 old and 2 new *caught* episodes, one of the new ones by a visible enemy, it is 50%, not 25%. A training that was queued before the update and runs after it has all values.
18. **Behavior.** Counting changes nothing that happens in an episode, nor what a model gets or learns.
19. **API and docs.** The figures of a series, the points and the stages of a training get the numbers; glossary (*blocked step*, *walked into an enemy*, *in each other's way*), `overview.md` where it lists the figures.

### Ways to set the enemies
Today a training has one number of enemies for all its stages. Three enemies on 10x10 and three on 50x50 are very different situations, so a model learns on a crowded small map and then on a nearly empty large one.

20. **Setting** (user decision, 2026-12-27). In New training, Run, Start series and presets a dropdown says how the enemies are set, next to the field with the value:

    | Choice | Value | Enemies on a map |
    |---|---|---|
    | *Fixed number* | whole, 0 to 50 | the value, on every map, as today |
    | *% of cells* | 0 to 50, at most 2 decimals | width x height x value / 100 |
    | *Per 10x10, by area* | 0 to 50, at most 2 decimals | value x (width x height) / 100 |
    | *Per 10x10, by side* | 0 to 50, at most 2 decimals | value x √(width x height) / 10 |

    - The value 0 means no enemies in every way, and is the default as today. A mode of training that needs enemies starts with 1.
    - *% of cells* and *by area* always give the same numbers, because 10x10 has 100 cells: 3% is 3 per 10x10. Both are there as the user asked (choice 8 below).
    - **(proposed)** The dropdown begins with *Fixed number* in Run, Start series and new presets, because they have one map, and with *Per 10x10, by side* in New training. Choosing another way keeps the value; a value that is not possible there is an error, for example 1.5 as a fixed number.
21. **Rounding.** To the nearest whole number, a half up, and at least 1 when the value is above 0. All cells of the map count, also blocks. No rounding error of a binary fraction changes the number; by side it is 0 for the value 0, otherwise the largest whole *n* from 1 on that is 1 or has (20n - 10)² <= 4 x value² x width x height, calculated exactly and without overflow for all allowed values.

    | Value 3 | 10x10 | 20x20 | 30x30 | 50x10 | 50x50 | 100x100 | 150x100 |
    |---|---|---|---|---|---|---|---|
    | Fixed number | 3 | 3 | 3 | 3 | 3 | 3 | 3 |
    | % of cells, by area | 3 | 12 | 27 | 15 | 75, too many | 300, too many | 450, too many |
    | By side | 3 | 6 | 9 | 7 | 15 | 30 | 37 |

22. **At most 50 enemies** on a map in every way, as today **(proposed)**. A value that gives more is refused (400) and is an error at the field, which names the map or stage, the number and the largest value that is possible there: the largest one with at most 2 decimals (a whole one for a fixed number) that gives 50 after rounding, for example 2.01% on 50x50, because 2.02% gives 51. It is never lowered silently: then the large stages would again have too few enemies. In a training it holds for every stage with enemies.
23. **Other limits** use the calculated number: the 100,000 steps of an episode (spec 0014, requirement 2), and in a training this for every stage with its own number. The proposal of the stages lowers the turns of a stage by its own number. A stage without enemies is checked with 0 enemies and without their distance, but keeps the input of the model and the way of playing of a training with enemies, as today. The limit of 20,000 steps of one actor in a training (spec 0013) stays as it is. The proposal, a start without stages, stages without turns and stages with turns all use the same numbers; turns that the user gave are never lowered, they are refused. When a proposal is not possible, the table stays and the field shows why. Fewer places than enemies still gives fewer enemies and is no error.
24. **Same maps.** A setup gives exactly the map and episode that the same calculated number gives today with the same seed.
25. **Forms.** The calculated number is always visible: in Run and Start series at the field, for the size of the map, in New training in a column *Enemies* of the table of the stages, in every way, 0 for a stage without them. The number is the set one; on a crowded map there can be fewer. It follows every change of way, value and size at once. The pages keep their layout (spec 0010, requirements 2 and 4).
26. **Shown** is the setting with the number, for example *3% of cells (27 enemies)*, *3 per 10x10 by side (9 enemies)*, and only the number for a fixed one; for a training the setting, and the number in the table of its stages. *Against 9 x Chaser* in the lists stays. In the automatic name of a training: `e3` fixed, `e3%` percent, `e3a` by area, `e3s` by side.
27. **Charts and comparison.** The charts of runs get the axis *Setting of the enemies*, grouped by way and value; *Number of enemies* stays. For the warning about different series (spec 0019, requirement 21) an equal way and value on maps of different size is no difference; when the axis is *Number of enemies*, a different setting is not named either. The warning about different sizes stays in every case.
    - *Same conditions* compares size and calculated number as today, never way and value: two series with 9 enemies on the same maps have the same conditions, however the 9 was set.
    - A value with other zeros at its end (3 and 3.00) is the same setting. A series on a ready map has no setting; its group is *Ready map*.
28. **What exists already** has a fixed number and keeps it: trainings, series, live runs and presets are unchanged and shown as *Fixed number*. *Start similar* (requirement 11) copies way and value.
    - Way and value are saved as they were set, also with the value 0 and also when two ways give the same number; today the settings of the enemies are dropped at 0. The other settings of the enemies go back to their defaults at 0, as today. A chosen preset wins over the default way of the page.
29. **API.** `enemies` gets the way, *fixed number* when it is omitted. Fields and names are fixed in the plan by these rules:
    - The fixed number stays in `enemies.count`, so requests of today stay valid; the other ways have their value in a field of its own. An omitted field and `null` are the same.
    - Refused (400, with the path of the field): an unknown way, a way without its value, the field of another way (also with 0), more than 2 decimals, and way or value together with a ready map.
    - Answers of a run, series and preset have way, value and calculated number in `count`; a ready map has its real number and no way. A training has way and value, its stages each have their number, and its `count` is only there for a fixed number.
    - The query for the proposed stages takes the same way and value next to the `enemyCount` of today and answers the number per stage.
30. **Learning.** The input of a model and the messages to the trainer do not change. Existing models can play with any number.
31. **Docs.** Glossary (the four ways), `overview.md`, the rules that name the setting.

### Explanations of the settings
33. **Labels and tooltips** (user decision, 2026-12-27). Every setting of New training, Run and Start series, with their presets, has a tooltip that explains it in simple English: what it does, and what a larger or smaller value changes.
    - It opens with the mouse over the field after a short delay, and with the keyboard focus; it closes when the mouse or the focus leaves and never covers the field or an open list. It is there for locked fields too: because a locked field gets no focus, its label or an icon next to it does. A screen reader reads it as the description of the field.
    - It begins with the full label. In a compact field it also has what is cut there today: the chosen name or the error. It replaces the tooltip of the browser on these fields, so there are never two. The limits stay in the hint of the field; in New training, where the hint is shown only with the focus (requirement 42), the tooltip ends with them.
    - The same setting has the same text everywhere; the texts stand in one place in the code.
    - In a table the head of the column has the tooltip, and the fields of the column have it with the focus.
    - The labels that were not clear change. When a label does not fit into the layout of spec 0010, the shorter form is allowed, but never again only *Distance* or *Radius*.

      | Today | New **(proposed)** |
      |---|---|
      | *Distance* | *Min distance to hero at start* |
      | *Radius* of the hero | *Vision radius* |
      | *Speed*, *Actor speed, steps per turn* of the hero | *Hero speed* |
      | *Speed*, *Radius* of the enemies | *Enemy speed*, *Enemy vision radius* |

    - **(proposed)** The learning parameters on the page of a training, which can only be read, have tooltips too. A parameter without a text, for example of a later version of the trainer, is shown without one.
34. **Texts (proposed)**.

    *Map and episode*

    | Setting | Tooltip |
    |---|---|
    | Preset | Fills the form with saved settings. You can change every value afterwards; the preset itself does not change. |
    | Width, Height | Size of the map in cells. On a larger map the way to the exit is longer, so the hero usually needs more turns. |
    | Block share, % | How many of the cells are walls. More walls make more detours. There is always a way to the exit, so a map can get fewer walls than set. |
    | Maximum turns | After this many turns the episode ends as lost. Too few turns make a far exit impossible to reach; many turns make lost episodes long. |
    | Hero speed | How many steps the hero can make in one turn, before the enemies move. A larger value makes it easier to escape. |
    | Vision radius | How far the hero sees, in cells. Walls hide what is behind them. A larger value shows more of the map at once. -1: it sees the whole map, also behind walls. |
    | Brain, Brain of the hero | Who decides the steps of the hero. Random: every step by chance. Go right: looks for the exit on the right side and remembers what it has seen. A trained model: what it has learned. |
    | Seed | The start number for everything random. The same seed with the same map settings gives the same maps. Empty: a new number is drawn. |

    *Enemies*

    | Setting | Tooltip |
    |---|---|
    | Enemies: the way | How the number of enemies is calculated. Fixed number: the same on every map. % of cells: this share of all cells. Per 10x10, by area: twice the width and height gives four times as many. Per 10x10, by side: twice the width and height gives twice as many. |
    | Enemies: the value | How many enemies there are, in the way chosen next to it. 0: no enemies. More enemies make it harder to reach the exit. |
    | Min distance to hero at start | No enemy starts closer to the hero than this many cells. It is counted along the longer of the two directions, so a diagonal neighbour is 1 away. It counts only at the start; later the enemies can come as close as they want. A larger value gives the hero more time, but on a small map there may be room for fewer enemies. |
    | Enemy speed | How many steps every enemy can make in one turn, after the hero has moved. If it is larger than the speed of the hero, running away hardly helps. |
    | Enemy vision radius | How far an enemy sees during the game, in cells. Walls hide the hero. If it is smaller than the distance at the start, no enemy sees the hero at first (not with -1). -1: enemies see the whole map. |
    | Enemy brain | Who decides the steps of the enemies. Random: every step by chance. Chaser: goes to the hero when it sees it, then to the place where it saw it last. A trained model: what it has learned. |

    *New training*

    | Setting | Tooltip |
    |---|---|
    | Name | The name of the training and of its model. It follows the settings until you type your own, and again after the next change of a setting. |
    | Keep my name | On: your name stays when you change settings. Off: every change of a setting sets the automatic name again. |
    | Who learns | Hero: only the hero learns. Enemies: only the enemies learn, all with one common model. Both in turns: one side learns while the other one stays as it is, then they change. Both at once: both learn in the same games. |
    | Learnings per phase | Only for *Both in turns*: how often one side learns before the other one goes on. A small value changes sides often; a large one gives a side more time to adapt. |
    | Plus: reward for the exit | What the hero gets when it reaches the exit. Compared with the minus values it says how much the exit is worth. |
    | Minus: hero is caught | What the hero loses when it is caught. A stronger minus makes it more careful; too strong, it may only run away. |
    | Minus: whole episode without the exit | The cost of all steps of the longest episode together. Every step costs its part, so a quick exit is worth more than a slow one. A stronger minus gives more reason to hurry. |
    | Plus: catch, for every enemy | What every enemy gets when any of them catches the hero. It rewards working together. |
    | Plus: bonus of the one that catches | What the enemy that catches the hero gets in addition. A larger bonus makes the enemies compete. |
    | Minus: hero reaches the exit | What every enemy loses when the hero reaches the exit. |
    | Minus: whole episode without a catch | The cost of all steps of an enemy in the longest episode together. Every step costs its part, so a quick catch is worth more. |
    | Propose stages: Width, Height | The size of the last and largest map. *Propose stages* fills the table with maps that grow up to this size and replaces what is there. |
    | Threshold | How many of the latest episodes (at most 1,000) must be a success for the stage to count as reached. After two stages one after another below it the training ends early; stages without enemies in a training with enemies do not count for that. It does not change how the model learns. |
    | Episodes per stage | Sets the number of episodes of all stages at once. You can change single stages afterwards. |
    | Stage: Width, Height | Size of the maps in this stage. Small maps first are easier: the model finds the exit by chance more often. |
    | Stage: Episodes | How many episodes are played at least. More episodes give the model more to learn from and take longer. |
    | Stage: Maximum turns | After this many turns an episode ends. It also sets how much one step costs: more turns, smaller cost per step. |
    | Stage: With enemies | Off: this stage is played without enemies, for example to learn the way to the exit first. |
    | Stage: Enemies | The number of enemies on the map of this stage, calculated from the setting above. |
    | Stage: Longest episode, steps | Maximum turns x speed: the most steps one actor can make in an episode. |
    | Stage: Penalty per step | The minus for a whole episode divided by the steps of the longest one. |
    | Stage: Steps per game in a rollout | How many steps every game plays before the model learns once. |
    | Stage: Games at the same time | How many games are played side by side. The model learns from all of them together. |

    *Run and Start series*

    | Setting | Tooltip |
    |---|---|
    | Steps per second | How fast the player shows the steps. It changes only what you see, not the game. |
    | Pause between turns | How long the player waits after every turn. 0: no pause. |
    | As fast as possible | The player shows the steps without waiting. Speed and pause are not used. |
    | Episodes | How many episodes the series plays. More episodes give more reliable figures and take longer. |
    | Threads | How many episodes are played at the same time. More threads are faster and use more of the processor; the results stay the same. |
    | Same seed for all | On: all series of this page get the same seed, so with the same map settings they play the same maps and can be compared fairly. |
    | Record episodes | Saves episodes step by step, so that you can watch them later. It needs space in the database. |
    | Recording: Outcome | Only episodes that end like this are recorded. |
    | Recording: Steps from, to | Only episodes with this many steps of the hero are recorded. Empty: no limit. |
    | Recording: Path from, to | Only won episodes are recorded whose way was this many times as long as the shortest one. 1: the shortest way; 2: twice as long. |
    | Recording: Maximum recordings | At most this many episodes of the series are recorded. |

    *Learning parameters on the page of a training*

    | Parameter | Tooltip |
    |---|---|
    | algorithm | The method of learning. PPO improves the model in small, careful steps. |
    | policy, net_arch, activation_fn | The neural network: its kind, the size of its hidden layers, and the function between them. |
    | optimizer | The method that changes the weights of the network. |
    | learning_rate | How strongly one update changes the weights. Larger learns faster, but less steadily. |
    | batch_size | How many decisions are used for one update of the weights. |
    | n_epochs | How often the same collected decisions are used in one learning. |
    | gamma | How much later rewards count. With 0.99 a reward 100 decisions later counts about 37%. |
    | gae_lambda | How far the real rewards are followed before the estimate of the model is used. Larger: less bias, but more noise. |
    | clip_range | Beyond this change of the probability of an action, one learning gets no further reward for changing it more. It is no hard limit. Smaller is usually more careful. |
    | clip_range_vf | The same for the estimate of the rewards. None: not used. |
    | normalize_advantage | Whether the advantages of a batch are brought to a common scale. It usually makes learning steadier. |
    | ent_coef | The extra reward for staying random. Larger makes the model try more. 0: none. |
    | vf_coef | How much the error of the estimate of the rewards counts in an update. |
    | max_grad_norm | The largest size of the gradient before an update; a larger one is scaled down. It helps against jumps. |
    | target_kl | A learning stops early when the model has changed by more than about 1.5 times this value (an estimate). None: never. |

35. **Names in lists** (user decision, 2026-12-27, for *Who learns*; **(proposed)** for the others). The lists of the forms show words instead of the names of the code, with a very short explanation in brackets:

    | List | Today | New |
    |---|---|---|
    | Who learns | Hero | Hero (only the hero learns) |
    | | Enemies | Enemies (only the enemies learn) |
    | | BothInTurns | Both in turns (one learns, the other waits) |
    | | BothAtOnce | Both at once (both learn in the same games) |
    | Brain of the hero, enemy brain | Random | Random (every step by chance) |
    | | GoRight | Go right (looks for the exit on the right) |
    | | Chaser | Chaser (goes to the hero when it sees it) |
    | Enemies: the way (requirement 20) | - | Fixed number (the same on every map) |
    | | - | % of cells (a share of the whole map) |
    | | - | Per 10x10, by area (2 x the side: 4 x as many) |
    | | - | Per 10x10, by side (2 x the side: 2 x as many) |

    - The open list has the whole text. The closed field has it where there is room, and only the name in a compact field.
    - Everywhere else the name stands without the brackets, for example *Both in turns* on the page of a training and *Go right* in tables, charts, texts and error messages.
    - Trained models and presets keep the names that the user gave them. The outcomes of a recording and the axes of the charts have readable names already.
    - Only the texts of the UI change. Saved values, the API and the log keep `BothInTurns`, `GoRight` and so on. A value that the UI does not know is shown as it is. Only known values are translated, never the name of a model, training or preset, also when it is `Random` or has brackets.

### New training in few rows
42. **One row** (user decision, 2026-12-27). In New training the label stands to the left of its field, on the same line, and a field is only as wide as its value needs. **(Details proposed)**

    | Block | Row | Fields |
    |---|---|---|
    | Settings | 1, always the same | *Name*, *Keep*, *Who learns*, *Blocks, %*, *Hero speed*, *Vision radius*, *Seed*, *Enemies* (way and value) |
    | Settings | 2, only with enemies | *Learnings per phase* or *Brain of the hero* when the mode has it, *Min distance to hero at start*, *Enemy speed*, *Enemy vision radius*, *Enemy brain* |
    | Reward | one per learning side | its rewards; the sentence with the reward after half of the episode stays below |
    | Stages | 1, above the table | *Propose stages for a map of* with *Width*, *Height* and the button, the threshold, *Episodes per stage* |

    - Each of these rows is one line in a window of 1700 px, the width of spec 0010. In a narrower one it wraps between fields, never between a label and its field.
    - *Learnings per phase* and *Brain of the hero* stand in row 2, because only modes with enemies have them. So row 1 does not change with the mode.
    - Short labels: *Keep* for *Keep my name*, *Blocks, %* for *Block share, %*. The full label is the beginning of the tooltip and the name for screen readers.
    - Range and hint are shown only with the focus, and in the tooltip (requirement 33). An error is always shown, and so is the reason why a field is locked. None of them moves another field.
    - A text that does not fit, for example a name of 50 characters or a seed of 19 digits, is cut and is whole in the tooltip.
    - The table of the stages, Run and Start series keep their layout; there the label stays above the field.

### Time per episode
43. **Average time per episode** (user decision, 2026-12-31): the running time divided by the ended episodes. It is a value of its own and in no chart.
   - *Stages*: the table on the page of a training has the column *Time per episode* after *Running time*, for every stage with at least one ended episode, also the running one; otherwise a dash. The pauses for learning are in it, because the running time contains them.
   - *Training*: the settings on its page have *Average time per episode* after *Running time*: the running time of all stages divided by all their ended episodes.
   - *Series*: the details of a series in *Series figures* have *Average time per episode*, with the number of threads in the same value, for example *12.3 ms with 12 threads*. The episodes are the won, lost and failed ones. A resumed series counts the time and the episodes of all its runs; the threads are those of the last one.
   - A tooltip says that several episodes are played at the same time, so that one episode alone takes longer than this average: with *n* threads, or games at the same time, up to about *n* times.
   - Host calculates it from the exact running time, not from the whole seconds that are shown, so short series do not get 0. The values are there for old trainings and series too; nothing new is saved.
   - Shown with three significant digits: in milliseconds below 1 second, for example *0.416 ms* (user decision, 2026-12-31, so that quick series can be compared), in seconds below 1 minute, and like the running time from 1 minute on. Below 0.001 ms it is *less than 0.001 ms*.

### Faster tests
Where the time goes, from the log of the last passed full run (2026-12-26, 253 integration tests, 15:10; times to 1 to 3 s) and a measurement of 2026-12-25 with 156 tests:

| Tests | Number | Time |
|---|---|---|
| `TrainingBySpecTests` | 7 | about 3 min |
| `LostDatabaseLosesAtMostTheLastPoint` (in `TrainingPointsStorageTests`) | 15 | about 1 min 50 s |
| `GoRightLongWayTests` | 1 | about 1 min |
| the other integration tests | 230 | about 9 min, much of it preparation: about 2 of 3 s per test in the measurement of 2026-12-25 |

36. **Database by copy** (user decision, 2026-12-27). The integration tests run the real migration runner once per PostgreSQL server of the tests. Every test that needs a migrated database gets its own copy of that result (`CREATE DATABASE … TEMPLATE …`) instead of running all migrations again. Tests never share a database, and none changes the template.
    - Several tests that ask at once start the runner once and wait for it. A copy is made only when the runner has ended successfully and nothing is connected to the template (PostgreSQL refuses otherwise). A template that failed or was cancelled is never used.
    - Tests that stop, pause or restart their server, or make it read-only, have a server of their own.
    - Tests of the migrations and of the runner go on running the real runner on their own database.
    - If the migration of the template fails, the tests that need it fail with the output of the runner; none is skipped.
37. **Heavy tests in parallel** (user decision, 2026-12-27). The three groups named in the table move to a test project of their own **(name proposed: `AiSandBox.Heavy.IntegrationTests`)**. `dotnet test` runs the projects at the same time, each in its own process.
    - Inside each of the two projects the tests with a Host still run one at a time, because the log of Serilog is one per process.
    - What both projects need is shared source in `tests/Shared`, not a copy.
    - The project is part of `AiSandBox.slnx`, of `check-references.ps1` and of every full run: `full-tests.ps1` does not pass without it. It is not a `*.UnitTests` project, so preflight and the hook do not run it.
    - The new project gets what the moved tests need today: the access to internal types of `Integrations.AI`, the path of the migration runner and its build order, the shared fixtures, and setup, cleanup and *do not run in parallel* of the class that is split.
38. **Same checks.** In part T every test and every data row of before still exists and checks the same. Only the preparation and the place of a test change, not its assertions, sizes, seeds or limits of time.
39. **During the work** only the tests of the changed part run, for the UI and for the backend (user decision, 2026-12-27; it replaces the full run in the first test round and after every change of the backend). **(Details proposed)**
    - `full-tests.ps1 affected` runs the test projects of the UI as today. For a change of the backend it runs the unit test projects that reach the changed project through project references. A changed test file runs its own project; for integration tests see the next point. A file that several projects link (`tests/Shared`, a test file of another project, a table of cases in `specs/`) counts for all of them.
    - Its base is the last commit of this feature on which the affected tests passed, in the first round the base commit of the feature, also in a batch. Uncommitted and new files count.
    - Integration tests run by class: the caller (implementer or tester) gives the script the classes that the plan names and those that are new or changed. When a change of the backend or of an integration test has none named, both integration projects run completely. A name that matches no test is an error.
    - A change that belongs to no single project, for example of `Directory.Build.props`, `global.json` or the solution, a deleted or renamed file that no project can be found for, or an unknown one, runs everything. Several changes run the union.
    - It says which projects and classes ran and why, and fails when one of them fails. It still records nothing. The hook of the implementer goes on running all unit tests.
40. **One full run per spec, at its end** (user decision, 2026-12-27). It comes after the last review round and before the merge, also for every single spec of a batch, and before *done*, so that a failure points to one spec. **(Details proposed)**
    - The main session starts it with `full-tests.ps1 run` in the background, not the tester, so no agent waits for it.
    - When it fails, the failing tests are findings: back to *implement*, only the affected tests and a new review of the fix, then the full run again. So "one" means one successful run; a failure costs another one.
    - The end of a batch does not repeat it when the last run already covers the final commit (`full-tests.ps1 check`).
    - The gate stays: no merge into `main` without a passed full run on exactly this code. Changes only in documents need none, as today. **Part T closes these gaps in it:**
        - Files under `specs/` that a test project uses as input (today `vision-cases.md` and `brain-cases.md`) count as code in `affected`, `check` and `merge`. The script finds them in the project files.
        - A run passes only when both integration projects and every other test project are there and have run at least one test, and no test was skipped. The projects that must be there are named in the script, so a deleted one is noticed.
        - A run is recorded as *not finished* when it starts. A run that is stopped or crashes so never leaves an older pass valid.
        - In a batch `batch.ps1 merge` refuses a feature without a passed full run that covers it. A pass of an earlier commit with the same tested files is enough.
    - The price: a test outside the changed part that breaks is seen only at the end of the spec, not in the first test round.
41. **Docs.** The rules follow in the same change: `CLAUDE.md`, `.claude/rules/tests.md`, the agents `implementer` and `tester`, the stages `test`, `review` and `batch` of the architect skill, `overview.md`. The number *about 3 minutes* for the integration tests in the text of the implementer is corrected with the measured one.

## Acceptance criteria
Whether a model learns well is never checked.
- AC-1 [test]: Given each list of requirement 1 (bUnit), when rows are ticked on two pages and the list is read again, then the ticks and their number stay; the box in the header changes only the shown page; *Select all N* ticks the rows of all pages, but not one that is added afterwards; a click on a box does not open the row; *Clear selection* removes all; a row that is gone is not counted. With rows that are added, deleted and finished during *Select all N*, on PostgreSQL, the ticked ids are exactly those of one moment, none twice and none missing. A failed read ticks nothing more. Recordings: after a change to another series no episode with the same number is ticked.
- AC-2 [test]: Given Executions, when rows are ticked in *Series runs* and the user switches to *Live runs*, then none of them is ticked or deleted there.
- AC-3 [test]: Given 12 ticked rows, 2 of them not finished, when *Delete selected* is pressed, then the dialog has the number, 10 names, *and 2 more* and the unfinished ones; after *no* nothing is sent. An unfinished row that is not among the 10 names is named too. A list that is read again while the dialog is open does not change what is deleted: the sent ids are the confirmed ones. 40 rows can be deleted at once.
- AC-4 [test]: Given 3 ticked trainings, the second one with a model in use by a preset, when they are deleted, then two are gone, the second stays ticked, and the message names it and the preset.
- AC-5 [test]: Given a training and a newer queued one that plays against its model, when both are ticked and deleted, then both are gone.
- AC-6 [test]: Given 3 ticked rows and a connection that breaks at the second, then the third is not sent, the message says that the outcome of the second is not known, and nothing is sent twice. A row answered with *not found* counts as deleted. A 503 of the database behaves the same. An answer that is lost after the deletion was saved: the row is gone after the list is read again. Leaving the page after the first of three sends no further one. A double click sends one deletion.
- AC-7 [test]: Given a running, a queued and a completed series on PostgreSQL, when they are deleted together, then all three are gone with results and recordings, and the queue goes on with the next one.
- AC-8 [test]: Given a series with recordings that is not running, when two of them are deleted, then only these are gone, and series, figures and the other recordings are unchanged. While the series runs, it is refused and nothing changes. On PostgreSQL: a stopped series that had all its recordings gets exactly the freed places again when it is resumed; a series that is resumed between two deletions refuses the second; a deleted recording cannot be played any more; a missing one counts as deleted.
- AC-9 [test]: Given the form of a training with *Keep my name* off, when any setting is changed, also after a name was typed, then the name is the automatic one for the new settings and equals the name of Host without the number. A name typed last is sent as typed. Given it on, then no setting changes the name; switched off, the automatic name is there at once. An emptied field gets the automatic name, or the error with *Keep my name*. A refused start changes no name. With the largest values in every way and the number 999,999,999 the automatic name has at most 50 characters. A typed name that equals the automatic one is replaced by the next change, and with *Keep my name* it is sent as typed. A setting left without a change does not touch the name.
- AC-10 [test]: Given the list of presets, when *Delete* at a preset that is not chosen is confirmed, then this one is deleted and the choice stays; the last one cannot be deleted. Everything works with the keyboard alone: open, choose, delete, *no*, close, and the focus is in the list again.
- AC-11 [one-off]: Given Run and Start series in the browser with 1700 x 950 pixels, then *Save as preset* is at the field *Preset* with a clear gap before *Brain*, and the limits of lines and rows of spec 0010 hold.
- AC-12 [test]: Given calculated learnings with known times and episodes, then the time left of the stage is the one calculated by hand: with 30 episodes in one learning (3 learnings are used), with 3 learnings of 5 episodes (more are used), after the start of a new stage (*not known yet*), and in the last rollout (*finishing*). The whole training has in addition the episodes of the waiting stages at the same time per episode; in the last stage only one number is shown. With a fake clock and uneven times: a slow old learning drops out of the window; both sides learning in one answer count once; time without an ended episode is in it; an early end, a failed training with a stage still *Running* and a change of the stage show what requirement 9 says. Both with and without enemies.
- AC-14 [test]: Given the options, the form and a request without a threshold, then a new training without enemies has 55 and one with enemies 30. A training saved before with 80 is still judged and shown by 80; so is a stage without enemies in a training with enemies. A stage without enemies with 60% success is still *missed* (80), not *reached* (55). A typed 55 stays 55 when enemies are switched on, an untouched one becomes 30. A joint training has no threshold.
- AC-15 [test]: Given a training whose every setting differs from the default, with a changed table of stages, when *Start similar* is pressed, then the form has all its values, the name is the default one for them, and an unchanged start sends the same settings and seed. The same for a series with recording and a trained model, and for a saved live run. Nothing is sent before the start, and the existing one is unchanged. A series with automatic threads that has run is copied with automatic ones, a resumed one with the threads requested last. The common seed and the recording settings are the copied ones in what is sent. A saved live run started again has the same first map.
- AC-16 [test]: Given a training or series whose used model is deleted, then the brain is marked and the start is not possible before another one is chosen. Given a value outside the limits of today, then it is shown with its error. Given a series on a ready map, then the button is disabled with the reason. Given an id that does not exist, then the form says so and has the defaults. Given options, models and source that answer in every order, and one that answers after the user has changed a field, then the values of the source are there and the change stays. Given a 503 for the source, then the form offers to try again and has no defaults; it can be started only when all is read.
- AC-13 [manual]: Given the lists, the forms and a running training, when the user works with them, then selection, preset buttons and time left are clear.
- AC-17 [test]: Given scripted training episodes with 10 steps of which 5 are blocked and 90 steps of which 0 are blocked, in one point, then its share is 5%, not 25%; the sums of all points are those of the episodes.
- AC-18 [test]: Given a stage with more than 1,000 episodes, then its shares are those of the latest 1,000, calculated independently, and an episode that leaves them no longer counts. An episode in which the learning side decided nothing counts with its steps.
- AC-19 [test]: Given a hero that steps into a block, over the edge and stays, then *blocked steps* is 2 of 3. Blocked steps of enemies do not change it. Two blocked steps in one turn are 2. *Stay* with steps left is 1 step.
- AC-20 [test]: Given scripted episodes in which the hero enters the cell of a visible enemy, that of an enemy it does not see (radius 0), and in which an enemy enters the cell of the hero, then all three end as *caught*, and only the first counts as *walked into an enemy*: 1 of 3. The same with radius -1 and 1, in the second step of a turn, with an enemy that has just come into view, and with a model that does not get enemies as input. A cell that an enemy has just left does not count.
- AC-21 [test]: Given scripted enemies that step into another enemy, a block, the edge, the exit and a free cell, and one that stays, then only the first counts as *in each other's way*: 1 of 6.
- AC-22 [test]: Given completed series with known results, then every page that shows a figure (requirements 13 to 16) shows the same share; without enemies the two figures of enemies have *—*, and with enemies but without a *caught* episode *walked into an enemy* has *—*.
- AC-23 [test]: Given a database from before this feature with ended series, a stopped series, and ended and queued trainings, when it is migrated, then they are unchanged; what was not saved shows *—*, not 0; the stopped series, when resumed, has the new figures only from its new episodes: with 2 old and 2 new *caught* episodes and 1 visible enemy it shows 50%, and with 100 old and 4 new steps of enemies of which 1 was blocked by an enemy 25%; without a new *caught* episode it shows *—*; the queued training has all values when it runs.
- AC-24 [test]: Given a training whose points have the values and one without, when each value is chosen in the chart, then the first has the line calculated by hand and the second is named as not recorded. A point without a value between two others is left out and the line joins them; a value 0 is drawn as 0. A joint training has one line, which stays when one of its sides is removed. Sums above the range of 32 bits are right.
- AC-25 [test]: Given the stored reference episodes, then they are the same step by step as before. The input, rewards, actions and messages of a training with scripted actions are the same as before too.
- AC-26 [manual]: Given a training and a series with enemies of the user, when the user opens table, charts and training page, then the three figures are clear and not mixed up.
- AC-27 [test]: Given the ways and sizes of the table in requirement 21, then the numbers are those of the table. By side 0.25 on 20x20 (0.5) gives 1 and 0.75 (1.5) gives 2; 0.5% on 10x30 (1.5) gives 2; 0.01 on 10x10 gives 1 in every way but the fixed one; 0 gives 0. For every size and value *% of cells* and *by area* are equal. 2.01% on 50x50 gives 50 and 2.02% gives 51, by side 10.09 there gives 50 and 10.10 gives 51. A slow, independent calculation gives the same for every size of a map and a set of values that has 0.01, 50 and those at every half.
- AC-28 [test]: Given each way, when a value gives exactly 50, then it is accepted; one that gives 51 is refused with 400, and field, stage, number and largest value are named, in Run, series, presets and for one stage of a training. A stage without enemies does not refuse it. A fixed number with decimals, another value with 3 decimals, one below 0 or above 50, and a request with the fields of two ways are refused. A request of today with only `count` works as before. The named largest value is accepted, and 0.01 more is refused. Raw requests to every endpoint with an unknown way, a missing value, `null`, 0 in the field of another way, and way or value with a ready map give what requirement 29 says, and nothing is started or saved.
- AC-29 [test]: Given a seed, when a map is made with each way and by the code of before with the number that follows, then map and episode are equal; the stored reference episodes are unchanged.
- AC-30 [test]: Given a training with the stages 10x10, 20x20 and 30x30 and the value 3, when it runs, then its episodes have at most 3, 3 and 3 enemies with a fixed number, 3, 12 and 27 by percent and by area, 3, 6 and 9 by side, exactly so many where there is room, and a marked stage without enemies has 0. The stage without enemies still sends the input of a training with enemies.
- AC-31 [test]: Given stages for which the number breaks a limit of steps only in the largest one, or only in one in the middle, then the start is refused for this stage; with enemies switched off in it, it is accepted. The proposal, a start without stages and stages without turns give the same turns, which keep both limits (20,000 of one actor, 100,000 of all) in every stage. With speeds 2 and 2 and 49 enemies 1,000 turns are accepted and 1,001 refused. Given a proposal that is not possible, then the table stays and the field shows the reason.
- AC-32 [test]: Given the forms (bUnit), when way, value, width, height or a stage is changed, then the shown numbers are those that Host uses. Given the change to *Fixed number* with 1.5 in the field, then the text stays, is an error, and nothing can be started.
- AC-33 [test]: Given a database from before this feature with trainings (ended, queued), series (ended, stopped, saved live runs) and presets, when it is migrated, then all have their number as a fixed one; the queued training plays with it in every stage and the stopped series goes on with it. Given new ones in every way, also with the value 0 and with % and *by area* of the same value, then way and value are the same after a restart of Host, in *Start similar*, in a preset, and from a live run to its saved run.
- AC-34 [test]: Given series with the same way and value on two sizes, with the same number set in two ways, an old one, and one on a ready map, then groups, warnings and *same conditions* are those of requirement 27. Different sizes are warned about in every case. Two series with 9 enemies set in two ways have the *same conditions*; with another seed, distance or size they have not. 3 and 3.00 are one group.
- AC-35 [one-off]: Given Run, Start series and New training in the browser, then the layout of spec 0010 holds and the calculated numbers can be seen without a tooltip.
- AC-36 [manual]: Given a new training with enemies, when the user sets the enemies in each of the four ways, then it is clear how many enemies each stage gets.
- AC-37 [test]: Given finished trainings of the hero, of the enemies and of both, with settings that all differ from the defaults, when *Run* is pressed, then the form has every value of the table in requirement 32 for the last finished stage, the seed is empty, and what is sent on *Run* is exactly this. The same with the *Run* of an earlier stage and of one without enemies, and with *Start series*. Nothing is sent before.
- AC-38 [test]: Given a failed training with one finished stage of three, then *Run* takes this stage. Given one without a finished stage, then there is no *Run*. Given a deleted model of the opponent, or a joint training with the model of one side, then the field is marked and the start is not possible before a brain is chosen. Given a training whose stages ended without any learning, then there is no *Run* and the reason is shown. Given a failed training with a stage still *Running*, or one that ended early, then the last finished stage is taken. Given a deleted model of the enemies and a stage without enemies, then *Run* can be started at once.
- AC-39 [manual]: Given a finished training of the user, when the user presses *Run* on its page and *Run* in the form, then the player shows the model under the conditions of the training.
- AC-40 [test]: Given New training in every mode, Run and Start series with everything switched on (bUnit), then every field, switch and column of requirement 34 has its text, the same setting has the same one on all pages, and there is no setting without a text. The texts for the distance (diagonal), the threshold and -1 are checked against what the code does. The full label is in it and is the name for screen readers, the text their description.
- AC-41 [one-off]: Given the forms in the browser, when the mouse rests on a field or it gets the focus by keyboard, then exactly one tooltip opens, also for a locked field; it does not cover the field or its open list and is gone afterwards. The layout of spec 0010 holds with the new labels. A locked field shows it by keyboard too, and there is no second tooltip of the browser.
- AC-42 [test]: Given a training with all parameters of today and an unknown one, then those of requirement 34 have their text and the unknown one is shown without a tooltip.
- AC-43 [manual]: Given the forms, when the user reads the tooltips, then every setting is clear, above all the distance at the start and the vision radius.
- AC-44 [test]: Given the lists of requirement 35 (bUnit), then every entry has its new text, the chosen one is sent and saved with the name of today, and pages, tables and charts show the name without brackets, also for trainings, series and presets from before this feature. An unknown value is shown as it is. A preset named `Random` and a model named `BothInTurns (x)` keep their names.
- AC-45 [test]: Given two databases copied from the template, when one gets rows and a changed table, then the other and a later copy do not have them, and each has the same tables, views, seeds and migration history as a database that the runner has migrated itself. Given 8 tests that ask at once, and later ones, then the runner has run once for this server. Ids, constraints, indexes and the rows of the views are compared too. A stopped or read-only server disturbs no test of another class.
- AC-46 [one-off]: Given a migration that fails on purpose (scratch copy), then the tests that need a migrated database fail with the output of the runner and none is skipped. The output has no password.
- AC-47 [one-off]: Given the lists of tests with their data rows before and after part T, then every one of before is there exactly once, by method and data, apart from its project; the comparison of the moved tests shows no changed assertion, size, seed or limit of time.
- AC-48 [one-off]: Given the full run after part T, then it passes three times in a row, with both integration projects at the same time and all tests run; both can also be run alone after a clean build, and never two Hosts live in one process. Given, each in a scratch copy after an older pass: a failing and a skipped data row in the new project, the project deleted together with its line in the solution, left out of the solution only, and without a test, and a run that is killed, then `run`, `check` and `merge` refuse.
- AC-49 [one-off]: Given an idle PC, when `full-tests.ps1 run` is measured on the commit before part T and on the one after it, with the same number of runs in turn (method in the plan), then the median after is **at most half (proposed)** of the median before. Both are measured after the same warm-up and build. The three runs of AC-48 and these runs are the exception to *one full run per spec*; they are done once, for part T alone. The report has both times, in total and per project.
- AC-50 [one-off]: Given a scratch copy with a change only in the UI, only in `Decision`, only in `SharedKernel`, in `tests/Shared`, in `brain-cases.md`, in an integration test with and without its class named, in a new uncommitted test, in the UI and the backend together, in `global.json`, and only in documents, then `affected` starts exactly the projects and classes of requirement 39 and names them; a failing test and an unknown class make it fail. After each of them, except that only in documents, `check` and `merge` refuse, also with an older pass.
- AC-51 [one-off]: Given the changed rules, when they are read from *implement* to the merge, single and in a batch, then exactly one place starts the full run for the verdict, the main session at the end of the spec, plus the repetition after a failure. Given a finished feature without a pass, with a killed and with a failed run (scratch copy), then `batch.ps1 merge` refuses it.
- AC-52 [one-off]: Given New training in the browser with 1700 px, in all four modes with enemies and for *Hero* also without, with the longest automatic name and the largest values, then every row of requirement 42 is one line, the label is on the line of its value, and nothing overlaps or is cut without a tooltip. With 1000 px every field can be reached and read, and no label is parted from its field.
- AC-53 [test]: Given New training (bUnit), then a range is shown only for the field with the focus, an error and the reason of a locked field always, and every field has its full label as its name for screen readers.
- AC-54 [manual]: Given New training, when the user sets up a training with and without enemies, then the form is compact and clear.
- AC-55 [test]: Given a running training with a finished, a running and two waiting stages, then the column *Time left* has a dash, *about*, and *roughly* with the episodes of each waiting stage multiplied by the time per episode of the window, and the heading has the time of the whole training. Before the window is full there is *not known yet*, in the last rollout *finishing*. Given a queued, completed or failed training, also with a stage still *Running*, then every stage has a dash and the heading has no time. There is no line with the time left above the table.
- AC-56 [test]: Given stages, a training and series with known running times and episodes, then the average time per episode is the one calculated by hand, also with failed episodes, a resumed series and a running time below 1 second; without an ended episode it is a dash. A series shows its threads next to it. No chart offers the value.

## Constraints and assumptions
- Constraints: deletion uses the existing commands and their rules (specs 0007, 0013, 0014); no new rule about what may be deleted. No change of the messages to the trainer: Host already knows everything that is counted. No new package; one new test project (requirement 37). The limit of 100,000 steps per episode stays.
- Trial build: not needed, the architecture does not change.
- What spec 0014 allows stays: with enemies there is one line more in Run and Start series.
- Found in the code on 2026-12-27 (read, not run):
  - Trainings and series each have a command that deletes one; the UI can send them one after another. Whether that or a common command is used is decided in the plan.
  - Recordings can only be deleted all at once, so deleting single ones needs a new command and API.
  - The ticks of Series figures are kept by the page itself, because the selection of MudTable forgets rows of other pages (comment in `SeriesFiguresPage.razor`).
  - The rules of the table about moves are in `World.CanEnter` and `Episode.Apply`; `EpisodeResult.BlockedSteps` exists for training episodes too, but `PointRecorder` and `StageOutcomes` do not use it; the results of episodes have `blocked_steps` since spec 0007. For collisions there is no number yet, so results, points and stages need new columns.
  - The number of enemies is one value of the training for all stages (`TrainingGames`, `TrainingSettings.GetStepsPerTurn`); placing takes the first *n* of shuffled cells, so only *n* changes (`MapGenerator`); the limit is `EpisodeLimits.MaxEnemies`.
  - *Run* and *Start series* on the page of a training give only the model and its side in the address (`Routes.GetRun`), and the form takes only the vision radius from it (`EpisodeForm.Choose`).
  - Compact fields have the tooltip of the browser (`title` in `CompactField`) with the full label and the hint or error, but no explanation; other fields have none. `MudTooltip` of MudBlazor 9.17 can open with the mouse and with the focus (`ShowOnHover`, `ShowOnFocus`: documented in the package).
  - The texts of requirement 34 were compared with the rules in the code (`TrainingReward`, `EpisodeLimits`, `MapGenerator`, `learner.py`) and with specs 0007 to 0014. What a larger or smaller value changes in learning is general knowledge about PPO, not measured here.
- One row in New training: a drawing in plain HTML (Edge, Segoe UI, 1700 px, not MudBlazor) needs 1,547 of 1,604 px for row 1 and at most 1,243 for the others. With the labels *Keep my name* and *Block share, %*, a wider name field and the fields of the mode in row 1 it did not fit (1,681 to 1,994). The rest is small: if the real fields are wider, the name field gets narrower first.
- Tests, found in the code on 2026-12-27 (read, not run):
  - `PostgresServer.CreateMigratedDatabaseAsync` is the one place where tests get a migrated database, and it starts the runner as a process each time. Most classes start a PostgreSQL container of their own, so with requirement 36 alone the migrations still run once per class; whether classes can share a server is decided in the plan. Tests that stop or pause the server need their own.
  - `GoRightLongWayTests` may already run in parallel, but MSTest runs such tests before those marked `[DoNotParallelize]` (assumption, check in the plan), so all others wait for it.
  - `LostDatabaseLosesAtMostTheLastPoint` is one method of a class with other tests; only it moves.
- Estimates, not measured: requirement 36 saves 4 to 5 minutes, 37 up to 5; together 15 minutes become 5 to 7. The heavy project alone needs about 5 to 6, so it sets the lower limit.
- Risk: with two integration projects at once the processor load rises, and tests that wait for something can reach their limit of time. AC-48 checks it; a longer limit is a change of a test and needs the user.
- What the ways mean for the hero (reasoning, not measured): by percent or area the density is equal, but the way to the exit gets longer, so the hero meets more enemies on every larger map. By side the density falls in the measure in which the way gets longer, so the number of enemies near the way stays about the same.
- Calculated, speeds 3 and 2: 15 enemies on 50x50 are 33 steps per turn, so the usual 1,000 turns fit into the limit; 50 enemies are 103, so at most 970 turns.
- Assumption to check in the plan: the points of spec 0019 are not enough for requirement 9, because one point can cover several learnings; Host then has to keep the latest learnings of the running stage.

## Open questions
None. The user agreed on 2026-12-27 with the content, with these choices as proposed:
1. Automatic name of a training: shall it also have the speed? Proposed: yes.
2. Recordings: single recordings too, or only trainings and series? Proposed: single recordings too, because the wish says every list.
3. *Start similar*: is the seed copied, or left empty? Proposed: copied, as the wish says all the same parameters, and it can be emptied with one click.
4. More than 50 enemies on a map? Proposed: no, a value that gives more is refused. By percent and area this happens early: on 50x50 from 2.02 on, on 100x100 from 0.51 on. A higher limit is possible, but the speed of trainings and of the player has to be measured first.
5. With which way does the dropdown begin? Proposed: *Per 10x10, by side* in New training, *Fixed number* everywhere else.
6. *Walked into an enemy*: is "the hero saw the enemy and stepped into its cell" the right meaning of the user's "deliberately"? Proposed: yes.
7. Are blocked steps and collisions also wanted for every stage on the page of a training? Proposed: yes, with the latest episodes, like *Found exits*.
8. *% of cells* and *by area* are the same calculation. Merge them into one choice, or keep both? Kept: both, as the user asked for them; they always give the same number.
9. *Start series* on the page of a training: filled in the same way as *Run*? Proposed: yes.
10. The new labels, the texts of requirement 34, tooltips for the learning parameters, and the names of the brains and ways in requirement 35: as proposed there? Proposed: yes.
11. Faster tests: are the details right that the user has not decided: the name of the project, at most half of the time as the goal, which tests run during the work (39), and that the main session starts the full run (40)? Proposed: yes.
12. One row in New training: are the short labels *Keep* and *Blocks, %* right, and shall Run and Start series keep the label above the field? Proposed: yes to both.
