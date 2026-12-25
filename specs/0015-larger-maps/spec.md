---
id: 0015-larger-maps   # <feature>: folder name; dependencies live only in specs/queue.md
status: approved          # draft | approved
approved: 2026-12-25   # date, set by the architect only after the user's explicit approval
---
# Maps up to 150x100 and free stages of a training

## Problem
A map has at most 100x100 cells, and a training knows only squares in steps of 10 with one stage for every step: the largest map 100x100 always means ten stages. The user wants larger and longer maps, and wants to decide on which maps a model learns, for example to try two stages instead of four.

## Scope
- In scope:
  - Maps up to 150 wide and 100 high everywhere: live runs, series, presets, ready maps, trainings.
  - A training with a list of stages that the user makes: any sizes, any order. The form proposes one.
- Out of scope:
  - A block share, a threshold or rewards per stage; saved lists of stages.
  - A recommendation which stages teach best: not measured, the user tries it in the product (user decision).
  - Enemies (spec 0014, built after this one).

## Requirements

### Size of a map
1. **Limits.** Width 2 to 150 (before: 100), height 1 to 100 as before, for everything that takes or reads a map. All other limits of an episode stay: at most 10,000 turns, speed 10, vision radius 100 (the whole map is still -1).
2. **Same maps as before.** For every setup that was possible before, the same seed gives the same map and the same episode. The formats of recordings and ready maps do not change.
3. **Input of a model.** Width and height are still divided by 100, now a constant of the input and no longer the limit of the width. So saved models get exactly the same numbers as before, and the version of the input stays 1. On a map wider than 100 this number is above 1, up to 1.5; that is accepted, and the trainer must take it unchanged: today it declares every number as 0 to 1.

### Stages of a training
4. **List.** A training has 1 to 10 stages in the order of the list. Each has:

   | Value | Limits |
   |---|---|
   | Width | 10 to 150 |
   | Height | 10 to 100 |
   | Episodes | 100 to 1,000,000, as before |
   | Maximum turns | 1 to 10,000, turns x speed at most 20,000, as before |

   Sizes can be repeated and can become smaller again (user decision). This replaces "one stage for every side" of spec 0013, requirement 3; everything else there stays, also the end after two stages one after another below the threshold.
5. **No largest map.** The list is the only truth: the setting *largest map* disappears from the training, the API and the database. Where a training needs one size, it is the *largest stage*: the one with the most cells, the first of several. The name of Host has it: `PPO 50x10 b20 r5 #7`; the default name in the form follows the rows of the table, not the size for the proposal. Names of existing trainings do not change.
6. **Proposal.** From the width W and the height H of a map (limits of requirement 4) Host proposes *n* stages, *n* = the longer side / 10, rounded down, at most 4.
   - Stage *k* of *n* is W x *k* / *n* wide and H x *k* / *n* high, each rounded to the nearest whole number (a half up) and at least 10. So the last one is always W x H.
   - Episodes 10,000. Turns 20 x the longer side of the stage, but not more than 20,000 / speed, rounded down.

   | Map | Stages |
   |---|---|
   | 10x10, 19x10 | the map itself |
   | 20x20 | 10x10, 20x20 |
   | 30x30 (default) | 10x10, 20x20, 30x30, as before |
   | 35x35 | 12x12, 23x23, 35x35 |
   | 50x10 | 13x10, 25x10, 38x10, 50x10 |
   | 100x30 | 25x10, 50x15, 75x23, 100x30 |
   | 100x100 | 25x25, 50x50, 75x75, 100x100 (before: ten stages) |
   | 150x100 | 38x25, 75x50, 113x75, 150x100 |

   Turns of the last row with speed 3: 760, 1,500, 2,260, 3,000; with speed 10 the last two have 2,000.
7. **Numbers of a stage.** Rollout, games and penalty per step are calculated from turns and speed as in spec 0013, requirements 4 and 5; the shape of the map has no part in it.

### API and data
8. **API.**
   - A stage has `width` and `height` instead of `side`, in requests and answers.
   - `POST /api/trainings`: `stages` is the list; without it, or with null, the stages proposed for 30x30 and the speed of the request. `largestMap` is gone. In a stage width and height are required; episodes and turns can be left out and are then those that the proposal gives a stage of this size (150x10 with speed 10: 2,000 turns). A given value is never changed. An empty list, a null in it or a wrong value is 400 with its place, counted from 0, e.g. `stages[2].width`, also when the trainer is off.
   - `GET /api/trainings/proposed-stages?width=&height=&actorSpeed=`: 200 with the stages of requirement 6; 400. The three parameters are required. One calculation on the server serves the proposal, the defaults and the check; the UI does not repeat it, and `GET /api/options` no longer has the turns per side.
   - `GET /api/options` has the limits of width, height and the number of stages of a training, and its default size 30x30, instead of the largest map and its step.
   - Host and the UI are updated together; there are no other clients.
9. **Data.** One migration: a stage gets width and height, both the old side, and loses the side; the training loses its largest map. The stages of every existing training stay as they are, also of a waiting one with ten: nothing is proposed anew, and order, episodes, turns, results, place in the queue, seed, request key, model and name do not change.

### UI
10. **New training.** Above the table is *Propose stages for a map of* with *Width*, *Height* and the button *Propose stages*; this size is not sent. The form opens with the stages of 30x30.
    - The table has a row per stage with its number, and width, height, episodes and turns as fields; the calculated values stay as they are.
    - Every row has *Remove*, not when it is the only one, and *Add below*, which puts a copy of the row under it, not when there are 10. So a stage can be added at any place.
    - A copy is a row of its own. An error of the server stands at the row that was sent, also when rows are added or removed after that; it goes away with its row or a change of its value.
    - *Propose stages* replaces the whole list. Until the answer is there the table, the button and *Start* are locked; when it fails, the rows stay and the error is shown. The first list is asked for again by itself until it is there. Nothing else replaces rows: another size or speed changes none. When the speed makes the turns of a row too many, the row shows its error as before.
    - The field *Episodes per stage* of spec 0010 sets the episodes of all rows when the user changes it. A new proposal has its own episodes; when the user has set the field, also back to its first number, this number instead. A copied row has those of its original.
11. **Other pages.** A stage is shown with its number and size (*2. 50x10*) wherever it is named, because a size can be there twice: page of a training, list of trainings, error, log of Host. An error before the first stage names none. The trainer does not know the sizes; its log keeps the number. The player shows a map of 150x100 whole, in its shape, without scrolling.
12. **Docs.** Glossary (stage, largest stage), `overview.md` where it names the limits or the stages.

## Acceptance criteria
"Scripted trainer" as in spec 0013.

- AC-1 [test]: Given 150x100, then a live run, a series, a preset, a ready map and a stage of a training are accepted; given 151 wide or 101 high, then each is 400 (a ready map in the way it is refused today) and nothing is saved.
- AC-2 [test]: Given the stored reference episodes of specs 0011 and 0012 and the maps of the seeds 1 to 1,000 with 100x100 and 30x30 and a block share of 20 and 50, when they are made again, then they are unchanged. The expected values (a hash per map over its ordered objects) are made with the code before this feature and stored.
- AC-3 [test]: Given the hand-written inputs of spec 0013, AC-4, then all numbers are unchanged. Given maps with the width 100, 101 and 150, then the numbers are 1, 1.01 and 1.5. With radius 5 the window at the right edge of 150x100 is right.
- AC-4 [test]: Given maps of 150x100 with the block shares 0, 20 and 50 and 100 seeds each, then every map has a way to the exit, and the shortest path of the result is that of an independent search. GoRight plays on them to the end of the episode, and a recording of the episode is read and gives the position of every step, also after a jump back. On an open map of 150x1 radius 100 sees from X 0 up to X 100, and -1 the whole map. A ready map of 150x100 with 14,998 blocks is saved, read and played; one with 15,001 objects is 400.
- AC-5 [test]: Given the maps of the table of requirement 6, and 10x50, when stages are proposed, then they are exactly those of the table (10x50 mirrored), with the turns named there for speed 3 and 10. For every width from 10 to 150 and height from 10 to 100, with speed 1 and 10, the proposal passes the check of a training (in memory, nothing is started), has 1 to 4 stages, does not get smaller from stage to stage, and ends with the map.
- AC-6 [test]: Given 0 and 11 stages, a size of 9, a width of 151, a height of 101, or turns x speed of 20,001 in the third stage, when a training is started, then the answer is 400 with the place of the field and nothing is saved. 1 and 10 stages and each limit value are accepted. Without `stages` a training has 10x10, 20x20 and 30x30. A stage 150x10 without turns and speed 10 has 2,000; with 2,001 it is 400. A null in the list, a missing width and speed 0 are 400.
- AC-7 [test]: Given the stages 20x20, 50x10, 20x20 and the scripted trainer, when the training runs, then the maps have these sizes in this order, the results of the first and the third stage are apart, and all three are played. Given the results below, reached, below, below for four stages, then it ends after the fourth with *threshold not reached*; given below, below at the start, after the second. The same after a reload from the database.
- AC-8 [test]: Given the stages 10x50, 50x10 and 20x20, then the name of Host has 10x50. Given the version before with a waiting training of ten stages with numbers of its own, a failed one with a model and one that was running, when the migration has run, then every stage has its old side as width and height, everything else of requirement 9 is unchanged, the waiting one plays its ten stages, the running one is *interrupted*, the model can be chosen and plays the same episode as before, and a repeated start with an old key gives the old training.
- AC-9 [test]: Given the form (bUnit), then it opens with three rows. *Add below* the first gives a copy in second place, *Remove* takes away the row it belongs to, the buttons are disabled at 1 and 10 rows. Another size or speed changes no row and not the name; *Propose stages* replaces all, with the user's *Episodes per stage* when set. During the request everything is locked; after an error the rows are as before. Given two equal rows, when only the second is changed, refused and the first removed, then value and error stay with it, and the rows are sent in their order. The default name follows a removed or changed largest row.
- AC-10 [test]: Given a training with the size 20x20 in two stages, then its page, the list and an error name the stage by number and size, and so do the lines of Host about its end and its error. An error before the first stage has no size.
- AC-11 [one-off]: Given a recorded episode on 150x100 in the browser at 1700 x 950, when 300 steps are played with 5 steps per second, radius 5 and no pause, then the whole map with its corners is visible in its shape and this takes at most 63 seconds.
- AC-12 [one-off]: Given the real trainer, when a training with the stages 25x10 and 150x100, 100 episodes each, runs, then it ends as `Completed` and its model plays a live run on 150x100. How well it plays is not judged.
- AC-13 [test, trainer]: Given inputs with 1.01 and 1.5 as the width, first, in the middle and at the end of an episode, then the declared range of the trainer contains them, they reach the model unchanged, and the exported model gives the same numbers in Host as in Python (the limit of spec 0013, AC-16).

## Constraints and assumptions
- Constraints: none new. No new packages.
- Trial build (only for architecture changes, see `stages/spec.md`): not needed.
- Verified in the code, 2026-12-25: `ModelInput.LargestSide` is `EpisodeLimits.MaxWidth`, so raising the limit alone would silently change the input of every saved model (requirement 3). No column, constraint or saved format has the limit of a size.
- Assumption: everything is fast enough on 150x100, which has 1.5 times the cells of today's largest map; the ways are longer too, so some work can take more than 1.5 times as long. AC-11 checks the player; there is no limit for series and trainings.
- Not measured, on purpose: whether a model learns as well when it begins on 25x25 instead of 10x10. The user can put a stage of 10x10 in front.
- Feasibility checks for the plan stage: none.

- Verified in the code: `ml/trainer/games.py` declares the numbers of the input as 0 to 1. That a model goes on through stages with fewer and more games is tested since spec 0013, AC-28 (the plan adds a growing number, which could not happen before).

## Open questions
- None.
