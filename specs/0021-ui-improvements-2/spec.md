---
id: 0021-ui-improvements-2    # <feature>: folder name; dependencies live only in specs/queue.md
status: draft          # draft | approved
approved:              # date, set by the architect only after the user's explicit approval
---
# Small improvements of the UI, part 2

> Points marked **(proposed)** are not decided by the user yet.

## Problem
Old trainings, series and recordings pile up, and today they can only be removed one by one (recordings: only all of a series). A few other places of the UI mislead or lack information: the name of a new training stops following the settings once the user has typed one, the preset buttons seem to belong to the brain, a running training does not say how long it will still take, and to repeat a training or run with one change, all its settings have to be typed again.

## Scope
- In scope:

  | Id | Wish | Requirement |
  |---|---|---|
  | W-1 | Select several rows in every list and delete them together (2026-12-27) | 1 to 6 |
  | W-2 | New training: the name changes when the conditions change (2026-12-27) | 7 |
  | W-3 | Preset: save and delete stand where they belong (2026-12-26, confirmed) | 8 |
  | W-4 | Running training: about how much time is left (2026-12-26, confirmed) | 9 |
  | W-5 | New training: the default threshold of found exits is 55% instead of 80% (user decision, 2026-12-27) | 10 |
  | W-6 | Start a new training or run from an existing one, with its parameters filled in and free to change (2026-12-27) | 11 |
- Out of scope:
  - Undo, a recycle bin, or deletion by a filter ("all failed").
  - Stop or resume of several rows at once.
  - Changes of the page Charts. Its lists and those of its dialogs choose what is drawn; nothing is deleted there.
  - Other names: existing trainings keep theirs, series have none.

## Requirements

### Delete several rows
1. **Where.** Every list of saved things has a tick box per row and the button *Delete selected*:

   | Page | What is deleted |
   |---|---|
   | Trainings | the training with its data and models, as *Cancel* on its page |
   | Executions, *Series runs* and *Live runs* | the series with its results and recordings, as *Cancel* in its row |
   | Series figures | the same series; the ticks that exist there for *Compare selected* are used |
   | Recordings of a series **(proposed, easy to drop: only this row, the last sentence of requirement 3 and AC-8 depend on it)** | the recordings of the ticked episodes; the series and its figures stay |

2. **Ticking.** A click on the box does not open the row. The box in the header ticks or unticks all rows of the shown page. When the list has more pages, *Select all N* then ticks the rows of all of them, as they are at this moment; a row that is added later is not ticked. Ticks stay when the list is read again and on another page; the two lists of Executions have their own. The page says how many rows are ticked and has *Clear selection*. A row that no longer exists loses its tick. Leaving the page forgets the ticks. *Delete selected* is disabled without a tick.
3. **Unfinished rows** (user decision, 2026-12-27). All rows can be ticked and are deleted in one batch: queued, running, stopped and interrupted ones too, as *Cancel* already deletes them in every state. The dialog of requirement 4 names them separately. A running one is ended first. For recordings the existing rule stays: not while their series is running.
4. **Confirmation.** One dialog for all: how many are deleted, what goes with them, which of them are not finished, and that it cannot be undone. Up to 10 are listed by name or id, then *and N more*. The button is red.
5. **Result.** The rows are deleted one after another, each completely or not at all; one refusal does not stop the others.
   - Newer trainings go before older ones, so that a waiting training that plays against the model of another ticked training does not block it.
   - While it runs, the page shows *N of M*, and no second deletion can be started there.
   - At the end one message says how many are deleted. Those that were refused stay ticked and are named with the reason, for example the series, presets or trainings that still use the model (`ModelInUse`).
   - A row that somebody else has deleted in the meantime counts as deleted.
   - When Host or the database cannot be reached, the rest is not tried. The message says that the outcome of the last one is not known, and the list is read again. Nothing is sent twice.
   - Leaving the page sends no further deletions; what was sent is finished.
6. **Existing buttons** stay: *Cancel* of a series and a training, *Delete all recordings*.

### New training
7. **Name** (user decision, 2026-12-27; replaces requirement 11 of spec 0010). The automatic name is made as today (specs 0014, 0015) from who learns, the largest stage, the block share, the radius and the number of enemies, for example `PPO hero 30x30 b20 r5 e2`.
   - By default the name follows the settings, also after the user has typed one: every change of a setting of the form sets the automatic name again. So a typed name counts only when typing it was the last change. A setting that is left without a change, and an error of the server, do not touch the name.
   - A small checkbox at the field, *Keep my name*, is off by default. While it is on, no setting changes the name. Switching it on keeps the text that is there; switching it off sets the automatic name at once.
   - The hint under the field says what holds now: the name follows the settings and gets the number of the training; or a typed name that the next change of a setting replaces; or a name that is kept.
   - An emptied field gets the automatic name when it is left; with *Keep my name* it is an error of the form, *Enter a name or switch off Keep my name*.
   - Only the automatic name is made by Host and gets the number of the training. A typed or kept name is sent as it is.
   - **(proposed)** The automatic name also has the speed of the learning side, `s3`, after the radius: `PPO 30x30 b20 r5 s3`.
   - The name that Host makes and the one in the form are always the same text, except for the number. It has at most 50 characters with the largest values.

### Presets
8. **Buttons** (Run, Start series). *Delete* is inside the open list of presets, at each name; it asks first, does not choose the preset, and is disabled for the last one. *Save as preset* stands directly at the field *Preset*, and a clear gap separates both from *Brain*. Both can be reached by keyboard and have a label for screen readers. The limits of lines and rows of spec 0010 (requirements 2 and 4) still hold.

### Page of a running training
9. **Time left.** The current stage shows about how much time it still needs.
   - It is the episodes that are missing in this stage, multiplied by the time per episode in the *window*: the latest whole learnings of this stage, with the playing before each and the pauses for learning, as few as contain at least 3 learnings and at least 30 ended episodes. Thirty episodes alone can lie inside one rollout and would miss the pauses.
   - A tooltip says from how many episodes and learnings it is calculated, that it is for the current stage only because later stages have other maps, and that the last rollout is played to its end.
   - While the window is not full, *not known yet* is shown. When the number of episodes is reached and the last rollout still plays, *finishing* is shown. Without a running stage nothing is shown.
   - It is rounded so that it does not pretend to be exact: to minutes from 2 minutes on, to 5 minutes from 1 hour on.

### Default threshold
10. **Threshold, % of found exits.** The default for a new training without enemies is 55 instead of 80, in the form and for a request without a threshold. This changes spec 0013, requirement 2 and spec 0014, requirement 19 only in this number.
   - Existing trainings, also waiting ones, keep the threshold they were started with. A value typed by the user stays.
   - The default of a training with enemies stays 30.
   - **(proposed)** The fixed 80% that marks a stage without enemies in a training with enemies stays: it is not a setting, does not decide about the early end, and is calculated when a training is read, so another number would also change the marks of old trainings.

### New one from an existing one
11. **Start similar.** A training, a series run and a saved live run have the button *Start similar*, in every state. It opens the form of a new one, filled with the settings of the existing one; the user can change everything, and nothing starts before *Start* or *Run* is pressed. The existing one does not change.

    | From | Where the button is | Opens |
    |---|---|---|
    | Training | its page and its row in Trainings | New training |
    | Series run | its row in Executions | Start series with one row |
    | Saved live run | its row in Executions | Run |

    - Copied is everything that the form has: for a training who learns, map settings, brain or model of the opponent, enemies, rewards, threshold and the table of stages as it was started, not a new proposal; for a series the episode settings, brain or model, number of episodes, threads and recording; for a live run the episode settings and brain or model. Results, progress and state are not copied. The values are the saved ones, also where today's defaults differ.
    - The name of a training is not copied, because names are unique: the field has the default name of requirement 7, which follows the settings, and *Keep my name* is off. The form says from which one it was filled.
    - **(proposed)** The seed is copied and stands in its field, which can be emptied with one click for a new one. With an equal seed and equal maps the effect of one changed setting can be compared; a hint at the field says that an equal seed gives equal maps.
    - When a model that was used is deleted, its field is empty and marked, and the form cannot be sent before another brain is chosen. A value that is no longer allowed is shown with its error; it is not corrected silently.
    - A series on a ready map cannot be started in the UI yet (spec 0016), so its button is disabled with this reason.
    - When the existing one was deleted in the meantime, the form says so and has its defaults.
    - A reload of the page fills the form again from the same one.

## Acceptance criteria
- AC-1 [test]: Given each list of requirement 1 (bUnit), when rows are ticked on two pages and the list is read again, then the ticks and their number stay; the box in the header changes only the shown page; *Select all N* ticks the rows of all pages, but not one that is added afterwards; a click on a box does not open the row; *Clear selection* removes all; a row that is gone is not counted.
- AC-2 [test]: Given Executions, when rows are ticked in *Series runs* and the user switches to *Live runs*, then none of them is ticked or deleted there.
- AC-3 [test]: Given 12 ticked rows, 2 of them not finished, when *Delete selected* is pressed, then the dialog has the number, 10 names, *and 2 more* and the unfinished ones; after *no* nothing is sent.
- AC-4 [test]: Given 3 ticked trainings, the second one with a model in use by a preset, when they are deleted, then two are gone, the second stays ticked, and the message names it and the preset.
- AC-5 [test]: Given a training and a newer queued one that plays against its model, when both are ticked and deleted, then both are gone.
- AC-6 [test]: Given 3 ticked rows and a connection that breaks at the second, then the third is not sent, the message says that the outcome of the second is not known, and nothing is sent twice. A row answered with *not found* counts as deleted.
- AC-7 [test]: Given a running, a queued and a completed series on PostgreSQL, when they are deleted together, then all three are gone with results and recordings, and the queue goes on with the next one.
- AC-8 [test]: Given a series with recordings that is not running, when two of them are deleted, then only these are gone, and series, figures and the other recordings are unchanged. While the series runs, it is refused and nothing changes.
- AC-9 [test]: Given the form of a training with *Keep my name* off, when any setting is changed, also after a name was typed, then the name is the automatic one for the new settings and equals the name of Host without the number. A name typed last is sent as typed. Given it on, then no setting changes the name; switched off, the automatic name is there at once. An emptied field gets the automatic name, or the error with *Keep my name*. A refused start changes no name. With the largest values the automatic name has at most 50 characters.
- AC-10 [test]: Given the list of presets, when *Delete* at a preset that is not chosen is confirmed, then this one is deleted and the choice stays; the last one cannot be deleted.
- AC-11 [one-off]: Given Run and Start series in the browser with 1700 x 950 pixels, then *Save as preset* is at the field *Preset* with a clear gap before *Brain*, and the limits of lines and rows of spec 0010 hold.
- AC-12 [test]: Given calculated learnings with known times and episodes, then the time left is the one calculated by hand: with 30 episodes in one learning (3 learnings are used), with 3 learnings of 5 episodes (more are used), after the start of a new stage (*not known yet*), and in the last rollout (*finishing*).
- AC-14 [test]: Given the options, the form and a request without a threshold, then a new training without enemies has 55 and one with enemies 30. A training saved before with 80 is still judged and shown by 80; so is a stage without enemies in a training with enemies.
- AC-15 [test]: Given a training whose every setting differs from the default, with a changed table of stages, when *Start similar* is pressed, then the form has all its values, the name is the default one for them, and an unchanged start sends the same settings and seed. The same for a series with recording and a trained model, and for a saved live run. Nothing is sent before the start, and the existing one is unchanged.
- AC-16 [test]: Given a training or series whose used model is deleted, then the brain is marked and the start is not possible before another one is chosen. Given a value outside the limits of today, then it is shown with its error. Given a series on a ready map, then the button is disabled with the reason. Given an id that does not exist, then the form says so and has the defaults.
- AC-13 [manual]: Given the lists, the forms and a running training, when the user works with them, then selection, preset buttons and time left are clear.

## Constraints and assumptions
- Constraints: deletion uses the existing commands and their rules (specs 0007, 0013, 0014); no new rule about what may be deleted.
- Trial build: not needed, the architecture does not change.
- Found in the code on 2026-12-27 (read, not run):
  - Trainings and series each have a command that deletes one; the UI can send them one after another. Whether that or a common command is used is decided in the plan.
  - Recordings can only be deleted all at once, so deleting single ones needs a new command and API.
  - The ticks of Series figures are kept by the page itself, because the selection of MudTable forgets rows of other pages (comment in `SeriesFiguresPage.razor`).
- Assumption to check in the plan: the points of spec 0019 are not enough for requirement 9, because one point can cover several learnings; Host then has to keep the latest learnings of the running stage.

## Open questions
1. Automatic name of a training: shall it also have the speed? Proposed: yes.
2. Recordings: single recordings too, or only trainings and series? In the draft: yes, because the wish says every list; not confirmed by the user, easy to drop.
3. *Start similar*: is the seed copied, or left empty? Proposed: copied, as the wish says all the same parameters, and it can be emptied with one click.
