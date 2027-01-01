---
id: 0022-experiments    # <feature>: folder name; dependencies live only in specs/queue.md
status: approved        # draft | approved
approved: 2026-12-31    # date, set by the architect only after the user's explicit approval
---
# Experiments: several trainings that differ only in the chosen settings

> Points marked **(proposed)** are choices of the architect. The user approved them with the whole text on 2026-12-31.

## Problem
The user wants to find out under which conditions a model learns best, for example with which reward for the exit. Today every training has to be started by hand with one value changed, and its result has to be compared with the others by hand. It is easy to change a second setting by mistake, and nothing shows which trainings belong together or what differs between them.

## Scope
- In scope:

  | Part | Content | Requirements |
  |---|---|---|
  | A | New training with several variants | 1 to 8 |
  | B | Start, queue, stop and delete | 9 to 13 |
  | C | Lists, the page of an experiment, *Start similar* | 14 to 21 |
  | D | Data, API, documents; built with the part that needs them | 22 to 24 |

- Out of scope:
  - All combinations of lists of values, built by the program. The user sets every variant.
  - Repeats of a variant, mean and spread, and a start seed of its own for a variant (user decision). There is one training per variant.
  - An automatic test series after a training (user decision). The user can start a series with a model by hand, as today.
  - Variants that differ in who learns, in the stages (map, episodes, turns, marks, typed numbers of enemies), in the way of setting the enemies, or in whether there are enemies at all.
  - Experiments of series. Trainings that exist already are not put into an experiment, and an experiment gets no further variants after its start.
  - Starting a failed variant again inside its experiment. *Start similar* of this training makes an ordinary training.
  - New charts; ticking and deleting several experiments at once.

## Requirements

### A. New training with several variants
1. **Switch.** New training has the switch *Several variants*, off by default. While it is off, the page, its request and its result are exactly those of today. Switched on, the page shows the number of variants and the table of the variants; the button is then *Start N trainings*. Switching it off and on again keeps the table **(proposed)**.
   - While it is off, the table counts for nothing: not for checks, name, proposals or the request, and the common fields are free. When it is switched on again, rows that no longer fit are removed by the rule of requirement 4, before anything is checked.
   - An answer to a proposal counts only for the switch, the settings and the rows it was asked with (spec 0023, requirement 1).
2. **Number of variants.** The user sets it first: 2 to 10, at the start 2 **(proposed)**. Ten trainings are also the most that one chart can show. A higher number adds variants at the end with the common values; a lower one takes the last ones away.
3. **Table.** Columns are the variants, numbered from 1; rows are the settings that vary. *Add setting* offers the settings of requirement 4 that are not in the table yet.
   - A new row has in every variant the value that the form has now. The user changes those that shall differ.
   - The common field of a setting in the table is disabled and says *varies*. When the row is removed, the field has its value from before again; in a form filled by *Start similar* that is the value of the first variant.
   - Every cell has the same limits, decimals, texts and tooltip as the common field. An error stands at its cell.
4. **Settings that can vary**: every ordinary field of the form, each only where the form has it today.

   | Setting | When |
   |---|---|
   | Block share, speed of the hero, vision radius of the hero | always |
   | Threshold | one side learns |
   | Learnings per phase | both learn in turns |
   | Brain of the hero | the hero does not learn |
   | Reward for the exit, penalty for an episode without the exit, penalty for one hit into a wall | the hero learns |
   | Penalty for being caught | the hero learns, with enemies |
   | Value of the enemies, their smallest distance, speed, vision radius | with enemies |
   | Brain of the enemies | with enemies that do not learn |
   | Reward and bonus for a catch, penalty when the hero reaches the exit, penalty for an episode without a catch, penalty for one hit into a wall | the enemies learn |

   - Name, seed, who learns, the way of the enemies and the stages are common.
   - The value of the enemies must be above 0 in every variant **(proposed)**: without enemies a training has other settings, marks and another input of the model, so it would not be a variant of the same training. To have no enemies at all, the user removes this row and sets the common value to 0.
   - When a change of a common setting (who learns, enemies on or off) takes a setting out of the form, its row disappears and a remark names it. When the way of the enemies changes, their row disappears too, because its values have another meaning.
   - A brain can be a trained model; two models are two values, also with the same name or radius. The vision radius of a model is no setting: it is shown with the brain in the cell and in the table of the experiment, also without a row for the radius. The common radius, or a row for it, counts only for the variants with a simple brain; the cells of the others show the radius of the model and cannot be changed. When a simple brain is chosen again, the cell has its earlier value. With a model in every variant, the radius of this side is not offered as a row, and one that exists is removed.
5. **Stages.** The one table of the stages holds for all variants.
   - A proposal of stages uses the common values; for a setting that varies, those of variant 1 **(proposed)**.
   - Calculated values of the form (enemies and their limit, longest episode, penalty per step, steps per game, games, highest cost of hits) are calculated for every variant and side with all its values, and only then shown as the lowest and the highest, for example *3 to 9*. Extremes of single settings are never combined.
   - A number of enemies that was typed for a stage (spec 0023) holds in every variant. When the value of the enemies varies, the page says for which stages it has no effect. When every stage with enemies has a typed number, the row is an error. Values that only by rounding give the same number are allowed.
6. **Checks.** Every variant is checked as the ordinary training that it will be, also against the stages: number of enemies, distance, longest episode, steps of all actors. An error that comes from stages and variant together names the stage and every variant that has it.
   - Without a row, *Start* is refused: *Add at least one setting that varies*.
   - A row with the same value everywhere, and two variants with equal values in all rows, are a warning and no error. Equal values are compared as numbers: 1 and 1.00 are equal.
7. **Seed.** One start seed for all variants (user decision). When the field is empty, one random seed is made at the start and used for all.
   - Next to the field stands *One start seed for all variants*.
   - The tooltip adds: every episode still has a seed of its own, made from the start seed; with the same map settings episode 1, 2, 3... have the same maps in all variants. A later stage can begin with another episode number, so its maps can be shifted. The same seed does not promise the same model.
8. **Size of the experiment.** Before the start the page shows the number of trainings, and the episodes per training and in all, for example *4 trainings, at least 30,000 episodes each, 120,000 in all*, or fewer when a training ends early. No time is shown there, because the speed is not known before something runs. The page of the experiment has it (requirement 19).

### B. Start, queue, stop and delete
9. **Start.** One request creates the experiment and all its trainings, or nothing at all: also when only one variant is not valid, a name is taken, a model was deleted or the trainer cannot be reached.
   - The request has the common settings, the stages and, for every setting that varies, one value per variant. So a variant cannot differ in anything else. The stages are resolved once, with the values of variant 1 where the request leaves out stages, turns or marks, and this one list holds for all.
   - Refused with 400 and the field: no row, an unknown setting, one that is twice or does not fit the training, a row with too few or too many values, and a common value in the request for a setting that varies.
   - The trainings stand in the common queue one behind the other in the order of the variants. Everything that is started later waits behind them. Only when the database did not answer a start in time and saved it later, another start of this moment can stand between them; the order of the variants stays also then.
   - A repeated request with the same key gets the same experiment (id, name, seed), also at the same time, with the trainer off by then, or after a variant was renamed or deleted; it never adds a variant. The key is looked for again before an error of the trainer or a taken name is answered. After the experiment is deleted the key is free, as with a training (spec 0013). Keys of trainings and of experiments do not know each other.
   - The form sends it as New training does today: while the answer is unknown, request and key stay the same, and neither the switch nor a field can be changed.
   - After the start the page of the experiment opens.
10. **Names.** The field *Name* is the name of the experiment. Every training is called like it, with its number: `<name> v1`, `<name> v2`...
    - The automatic name is that of spec 0021 and 0023 from the common settings, without the parts that vary, and with the number of the experiment at the end, for example `PPO hero 30x30 b20 r5 s3 #12` when the enemies vary **(proposed)**. The `m` belongs to the part of the enemies and goes with it.
    - When this is longer than 46 characters, the last parts before the number are left out until it fits. The form shows the text without number and without this shortening.
    - A name of an experiment has 1 to 46 characters, so that the name of a training stays within 50. It is unique among the experiments, ignoring case; the names of its trainings must be free among the trainings. When a typed name or one made from it is taken, the start is refused and says which. With an automatic name the next number is taken.
    - Neither *Keep my name* nor the rename of a single training changes. A renamed training stays in its experiment, and its number of the variant does not change: it is saved and never read from the name.
11. **Trainings of an experiment are ordinary trainings.** They run, learn, fail, are saved and can be used as every other. The experiment changes nothing in what a training does: the same settings and seed give the same as when they are started alone.
    - A failed variant does not stop the others.
12. **Stop.** *Stop experiment* deletes the variants that wait or run and keeps those that have ended, also the failed ones. The dialog names both groups, and says when nothing would be left and that a variant can end until then. It is there only while a variant waits or runs.
    - First all waiting variants are deleted together, in one transaction. Then the running one is ended and deleted. Between the two no other series or training starts, so no waiting variant can ever begin.
    - A running variant that ends by itself before it is ended is kept with its result.
13. **Delete.** *Delete experiment* deletes it with all its trainings, their data and models, after a question, in every state.
    - First all variants that wait or have ended are checked and deleted together, in one transaction. When a preset, a series or training that has not ended (also a stopped or interrupted series) uses a model of one of them, nothing is deleted, the running variant goes on, and the message names each such training and everything that uses it. Then the running one is ended and deleted. Its model cannot be used by anything before it has ended, so it is no reason to refuse.
    - When it ends by itself in this moment and its model is taken into use before it is deleted, it stays as the only variant, and the message says so.
    - What the deletion of a single training does for others is done for each: ended series and trainings keep the last name of the model, and a live run that plays with it can no longer be saved (specs 0013, 0014).
    - Both commands: when Host or the database goes down between the two steps, the experiment is left with the variant that ran, which is then *Failed*; the command can be given again. When the answer is lost, the page reads the state again and sends nothing twice.
    - One training of an experiment can be deleted on its own, as today. The experiment then has a gap: its page says *Variant 2 was deleted*; the others keep their numbers. With its last training the experiment is deleted too, in the same transaction **(proposed)**.

### C. Lists and page of an experiment
14. **Trainings.** Every variant is a row of its own as today, with everything that a row can do. A new column *Experiment* links to the experiment, with the number of the variant; it is empty for other trainings. The page of a training has the same link.
15. **Experiments.** A new entry in the menu *Training* with the list of all experiments, newest first, in pages: name, what varies, number of variants, state, created. A click opens the page.
    - The state is made from the trainings that are still there: *Ended* when none waits or runs, *Queued* when all wait, otherwise *Running* (also in the moment between two variants). With it stand the number that have ended, of those that are there, and in addition *1 failed* and *2 deleted*, for example *Running, 2 of 3 ended, 1 failed, 1 deleted*. A stopped experiment is *Ended*.
    - The number of variants is the one of the start. The order is by creation, then id, both descending.
16. **Page.** It shows name, state, what varies, the common settings and stages, the buttons *Show charts*, *Stop experiment* and *Delete experiment*, and the table of the variants. It follows the progress as the other pages do, also between two variants, and reads once more after the last one has ended.
    - Everything on the page comes from one answer that Host reads at one moment: variants, settings, progress, points, results. An answer from before a command or from another experiment changes nothing. When the experiment is gone, the page says so; after another error the last data stay.
    - Common settings and stages are those of any remaining variant, so they are there also when variant 1 is deleted.
17. **Table of the variants.** One row per training:

    | Column | Content |
    |---|---|
    | Variant | number and link to the training |
    | One column per setting that varies | its value |
    | State | state, for a running one its stage: *Running, stage 2 of 3*, before the first stage only *Running* |
    | Success | of the last finished stage: found exits when the hero learns, catches when the enemies learn, both columns when both learn |
    | Steps to the exit | average steps of the hero in the episodes that reached the exit, of the same stage; *—* without one. Also when the enemies learn |
    | Stages | finished ones of all, for example *3 of 3*, with *ended early* only when a completed one has skipped stages |
    | Running time | as in Trainings |

    - Success and steps are those that a training has today: over the last 1,000 ended episodes of the stage. Without a finished stage they are *—*.
    - The sum of the rewards is not shown, because it depends on the rewards that were set, and a tooltip at *Success* says so.
18. **Order and best.** At the start the rows are in the order of the variants; a click on a header sorts by it.
    - Sorting by success, best first: completed variants with all stages, then the other completed ones by the number of finished stages, and within the same number by success. Those that wait, run or have failed are at the end in both directions. Equal ones are in the order of the variants.
    - A variant that has finished all its stages counts as such also when the last two were below the threshold: spec 0013 marks it *threshold not reached*, but nothing was skipped.
    - The best success among the completed variants with all stages is highlighted, not by color alone, when there are at least two of them; equal ones all. Compared are the exact shares, not the rounded texts. When both sides learn, each of the two columns has its own best.
    - A remark under the table: *One training per variant: a small difference can also be chance.* **(proposed)**
    - The page says that the variants have played under different conditions, and names the settings, when the remaining variants really differ in one that changes the game itself: all of requirement 4 except rewards, penalties, threshold and learnings per phase; a different radius of a model counts too. Two values of the enemies that give the same number in every stage are no difference.
19. **Time left** **(proposed)**. While a variant runs, the page shows a rough time for the rest: R + number of waiting variants x D.
    - R is the time left of the running training (spec 0021): that of the whole training, in its last stage that of the stage; 0 while it is *finishing*.
    - D is the average running time of the completed variants that are still there, also of those that ended early. Without one it is the running time of the running variant so far + R.
    - Only the result is rounded, as in spec 0021. Without R it is *not known yet*; without a running variant nothing is shown. Series and trainings outside the experiment are not in it.
20. **Charts.** *Show charts* opens the page Charts with all variants that have points already added, in their order. It is disabled with the reason while there are none. In the legend and the tooltip a training of an experiment has the number of its variant in addition to its name, taken from the saved number, so it is right also after a rename.
21. **Start similar** **(proposed)**. The page of an experiment has the button too: it opens New training with the switch on and everything filled in, the varying settings in the table. Deleted variants are left out and the others are numbered anew from 1 in their order; when only one is left, the switch is off and the form has the settings of this one. The common radius of a side with varying brains is that of the first variant with a simple brain, otherwise the default. A deleted model is marked in its own cell only. For the rest the rules of spec 0021 hold. *Start similar* of a single training opens the form with the switch off, as today.

### Data and API
22. The experiment saves its name, the number of its variants and which settings vary. Their values are read from the trainings, so they exist only once. A training saves its experiment and its number in it, or nothing. Trainings from before this feature have none and are unchanged.
23. API: start, list, read, stop and delete of experiments. The answer of a training and of the list of trainings has the experiment (id, name, number of the variant) or `null`. Requests of today stay valid. Paths and names are fixed in the plan.
24. Documents: glossary (*experiment*, *variant*), `overview.md` (tables, flow *train a model*), the tooltips of all new fields in the way of spec 0021.

## Acceptance criteria
Tests of the training check that the code does what is set, never how well a model learns.

**A**
- AC-1 [test]: Given the switch is off, when a training is started, then the request is the one of before this feature, also with a filled table that has an invalid cell. Given 4 variants and a filled table, when the switch goes off and on again, then the table is unchanged; when in between the way of the enemies, their value (to 0) or who learns has changed, then the rows that no longer fit are gone and named. An answer to a proposal that was asked for before a change of the switch or of a value of variant 1 changes no row and no typed number.
- AC-2 [test]: Given the reward for the exit 1, when the number is 4 and this setting is added, then all four cells have 1 and the common field is disabled; when it is changed to 1, 5, 10, 10 and the number becomes 3 and then 5, then the cells are 1, 5, 10, 1, 1. When the row is removed, the common field has 1. 1 and 11 variants are refused, 2 and 10 accepted, in the form and in the API.
- AC-3 [test]: For each way of learning, with and without enemies, *Add setting* offers exactly the settings of requirement 4. A change of who learns, of the way of the enemies, or to no enemies removes exactly the rows that no longer fit and names them.
- AC-4 [test]: For every setting of requirement 4: a variant with a value of its own is saved in this training, and the other settings of the training are the common ones. The limits of the cell are those of the field; the value 0 of the enemies is refused.
- AC-5 [test]: Given a varying brain with a simple brain and two trained models of radius 3 and 5 and the common radius 7, for each side that does not learn, then the trainings have 7, 3 and 5, and the page shows 3 and 5 at the models. With a row for the radius, added before or after that of the brain, the same holds; back to the simple brain the cell has its earlier value; with models only, the row is not offered.
- AC-6 [test]: Given 2 variants with 3 and 9 enemies, then the stages show *3 to 9*. Given speed 1 with step penalty -1 and speed 2 with -2 at 100 turns, then the penalty per step is one value, -0.01. Given a price of -0.005 with speed 1 and 2 at 100 turns, then the highest cost is -0.5 to -1. Without enemies, 1,000 turns and speed 1 and 2 give 3,000 to 6,000 steps per game and 5 to 2 games. Given stage 2 with a typed number, then the page names it as without effect; given typed numbers in all stages with enemies, then the start is refused. A proposal uses the values of variant 1.
- AC-7 [test]: Given stages that are valid for variant 1, when variant 2 alone breaks one of these, then the start is refused with stage and variant, in the form and in the API, and nothing is saved: 20,000 steps of one actor; 100,000 steps of all; the room (10x10, distance 9, typed 9: fits with 0% blocks, not with 20%); the distance. A calculated number that is too high is accepted where a typed one replaces it.
- AC-8 [test]: Without a row the start is refused. A row with equal values, and two equal variants, also as 1 and 1.00, show the warning and can be started.
- AC-9 [test]: With an empty seed all trainings have the same random one; with a typed one all have this. Two variants that differ only in a reward have equal maps for equal episode numbers, also in a later stage after episodes were dropped at the end of the one before. The text stands at the field only while the switch is on.
- AC-10 [test]: The sums of requirement 8 are right with several stages and follow the number of variants and the stages.

**B**
- AC-11 [test]: Given 3 variants, when the start succeeds, then there are one experiment and three trainings, waiting in the order of the variants; a series that is started at the same moment stands before or behind all three. Given the third is not valid, its name is taken, its model is deleted or of the other side, the trainer is off, or saving fails after the second, then nothing is saved. Sent directly to the API: every request of the list in requirement 9 is 400; on 150x100 with speeds 3 and 2, stages without turns and 5 and 50 enemies, all variants get the 3,000 turns of variant 1, so it is refused for variant 2, and with 970 turns it is accepted and both have 970.
- AC-12 [test]: A repeated start with one key gives one experiment and the same answer: at the same time, also when the first is saved while the second waits for the trainer and then finds it off; after a lost answer; after variant 1 was renamed; after variant 2 was deleted, which stays deleted. In the form: a lost answer, then 503, then success, and a double click send one key and one request and open one page; until then nothing can be edited.
- AC-13 [test]: Names: `<name> v1` to `v10`; 46 characters are accepted and 47 refused; a taken name of an experiment, in other case too, and a taken name of one of the trainings are refused with the name. Automatic names are compared with texts written by hand, in form and Host: nothing varies in the name, block share, radius, speed or enemies (with `m`) vary, and the longest one of 40 characters with the numbers 9999, 10000 and 1234567, which stays within 46 with the number whole. When it or a name of a training made from it is taken, the next number is used.
- AC-14 [test]: Given two variants that differ in the price of a hit (0 and -0.005) and each alone as an ordinary training with the same seed, with a scripted trainer whose actions contain hits, then every variant gives the trainer the same settings, inputs and rewards as its own ordinary training, and the two differ from each other by exactly the hits. The same for a varying number of enemies: the maps are those of the ordinary trainings.
- AC-15 [test]: Given variant 2 fails, then variant 3 runs. Given Host is restarted while variant 2 runs, then it is *Failed*, 1 is unchanged and 3 runs. Two experiments of which the first save is only committed after a time-out keep the order of the variants of each.
- AC-16 [test]: Given 1 completed, 2 failed, 3 running and 4 waiting, when the experiment is stopped, then 1 and 2 are unchanged with their models, 3 and 4 are deleted, 4 has never started, and the next one in the queue runs. Given 3 has completed or failed by itself just before it is ended, then it is kept with its result. Given Host goes down after the first step, then 4 is gone, 3 is *Failed*, and nothing of the experiment runs after the restart. A late message of the trainer saves nothing. Given all wait or nothing has ended, then the experiment is deleted too.
- AC-17 [test]: *Delete* removes the experiment, its trainings, stages, points and models in every state. Given models of variants 1 and 2, of either side, are used by a preset, a waiting, stopped or interrupted series and a waiting training while variant 3 runs, then the delete is refused with all users, nothing is gone, and variant 3 goes on to its next saved stage. Given a preset with the model of variant 1 is saved at the same moment, in both orders, then either the preset is refused or the delete, and in the second case variant 3 goes on.
- AC-18 [test]: Given variant 2 of 3 is deleted in Trainings, then the page has 1 and 3 and names the gap; after the last one is deleted, the experiment is gone, also when the last two are deleted at the same time. Deleting several rows (spec 0021) with trainings of an experiment gives the same. After *Delete*, ended series with models of two variants and an ended training against one of them, renamed before, show the last names with *(deleted)*, and a live run with such a model cannot be saved.

**C**
- AC-19 [test]: Trainings and the page of a training show the experiment and the number, and nothing for other trainings. The state and the counts of requirement 15 are the same in list and page for: all waiting, one running, between two variants, all completed, all failed, stopped with 1 completed and 1 failed of 4, and only waiting ones after the first was deleted. The list is in pages with a stable order; a page that has become empty goes to the last one.
- AC-20 [test]: Given variants with known results (3 of 3, 3 of 3 with *threshold not reached*, 2 of 3 with a higher success, failed after a finished stage, running and waiting), then the table has the values of requirement 17, and sorting gives the order of requirement 18 in both directions. The success is that of the last 1,000 of more episodes, and differs from that of all, of the last point and of the next, unfinished stage. 333 of 1,000 beats 332 of 997, though both show 33.3%; really equal ones are both marked; the mark is gone when only one full variant is left. The same when the enemies learn, with 100% catches and no steps to the exit, and with two different winners when both learn.
- AC-21 [test]: The remark about different conditions is there for each setting that changes the game, with its name, and not for rewards, penalties, threshold and learnings per phase. It is not there for a row with equal values, after the only different variant was deleted, or for two values that give 9 enemies in every stage; it is there for two models of different radius.
- AC-22 [test]: Time left, by hand: last stage, 120 s so far, 60 s left, two waiting, none completed: 420 s. With completed ones of 100 s and 200 s, also when one ended early, instead: 360 s. Failed and deleted ones do not count. *Finishing*, a new stage without a number, and no running variant show what requirement 19 says.
- AC-23 [test]: *Show charts* opens Charts with the variants that have points, in their order, up to 10, also with both sides learning; it is disabled without points. Variant 10, renamed to *Trial v2*, has the 10 in legend and tooltip, also after a reload. One that is deleted before the page has loaded gives one message, the others are there. The link from one training works as before.
- AC-24 [test]: *Start similar* of an experiment fills number, table, common settings, stages with typed numbers, and seed, also after the table was sorted; an unchanged start sends the same settings. With a gap the remaining ones are numbered from 1; with one left the switch is off. With a deleted model only its cell is empty and marked. *Start similar* of a variant is an ordinary form with its values.
- AC-25 [test]: Given a database of before this feature, with trainings of spec 0023 (typed numbers, prices), points, models and a waiting training, when it is migrated, then all are unchanged and have no experiment, the waiting one still runs, and the key of an old start gives its training.
- AC-29 [test]: Given held back answers, when a command is given, a variant ends or another experiment is opened, then an old answer changes nothing. In one answer never two variants run. After the last variant has ended the page shows its result without a reload; after 503 the last data stay, and an experiment that was deleted elsewhere is reported as gone.
- AC-26 [one-off]: In the browser, in light and dark theme: the way from the menu to an experiment, and from a start to its page; the table of the form with 10 variants and 5 settings and that of the page, with long names, can be used with the keyboard and scroll inside their own area, the page itself does not scroll sideways; errors stand at their cells; the tooltips of seed and success are there.
- AC-27 [one-off]: One small experiment with the real trainer, 2 variants with one stage of 100 episodes: both end, the page shows both results, and Charts shows for both what their saved points say, also when it is a single dot.
- AC-28 [manual]: The user finds New training with the switch on not overloaded, and the table of the experiment clear. If it is overloaded, a separate page is discussed in a new spec (user decision).

## Constraints and assumptions
- Trial build: not needed, no change of the architecture. The experiment belongs to Simulation, like the trainings.
- Verified in the code on 2026-12-31, on the branch of spec 0021 (read, not run):
  - A training has one start seed, random when none is given; the seed of every episode is derived from it and the number of the episode (`EpisodeSeed.DeriveForTraining`).
  - Commands take effect one after another under one lock (`QueueCoordinator`), and a start is one transaction. So several trainings can be created together.
  - `CancelTrainingHandler` ends a running training before it looks for users of its model, and presets are saved without the lock of the queue. So requirement 13 checks and deletes the others in one transaction, which locks the presets, before the running one is ended.
  - A save that was given up after 30 seconds can still be committed (`SeriesDatabase`), and places in the queue have no unique rule; equal ones are ordered by id. This is the exception in requirement 9. A lock in the database against it would touch every start and resume, for a case that only mixes two orders.
  - A training is *ThresholdNotReached* also when the second such stage is its last one (`Training.FinishStage`).
  - Steps of won episodes are counted only for exits (`StageOutcomes`).
  - Success and average steps of a stage are those of its last 1,000 episodes (`TrainingLimits.LatestEpisodes`).
  - Names of trainings are unique and have at most 50 characters. The automatic name has at most 39 without its number (spec 0021), 40 with the `m` of spec 0023, and ` #` before the number.
- Assumptions, to be checked in the plan:
  - The address of Charts takes one training today (`Routes.GetTrainingCharts`, read on 2026-12-31), but several series. It is extended to several trainings; that the page then loads 10 of them well is not tried yet.
  - The code of the form that checks one training can check several without a copy of it.
- For the user to know:
  - An experiment takes the time of all its trainings, one after another, and a series that is started later waits behind all of them.
  - When the trainer is off while an experiment waits, its variants fail one after another, as waiting trainings do today.

- When this spec goes into the repository, `specs/queue.md` gets 0023 as a dependency of 0022, next to 0019 and 0021.

## Open questions
None. The user approved on 2026-12-31 the points marked **(proposed)**, above all:
1. No variant without enemies next to variants with enemies (4).
2. The automatic name and the names `v1`, `v2` (10).
3. With its last training the experiment is deleted too (13).
4. Time left on the page of the experiment (19).
5. *Start similar* for a whole experiment (21).
