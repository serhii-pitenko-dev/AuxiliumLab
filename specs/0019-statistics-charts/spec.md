---
id: 0019-statistics-charts    # <feature>: folder name; dependencies live only in specs/queue.md
status: approved       # draft | approved
approved: 2026-12-26   # date, set by the architect only after the user's explicit approval
---
# Charts in the statistics

## Problem
The user wants to find out under which conditions a model learns, with the finished program. Today a training keeps only the last figures of each stage: every save replaces the one before, so nothing shows how it got there or why it does not learn. Series can be compared only as a table of at most 10 columns, which does not show how brains compare over different maps.

## Scope
- In scope:
  - Recording how a training goes, one point after every learning.
  - A page *Charts* in the menu *Statistics* with two kinds of charts: of trainings and of runs (completed series). The user chooses what is on both axes.
- Out of scope:
  - Saving charts that were set up (an own optional spec, user decision).
  - Curves of trainings from before this feature; their data was never saved.
  - Steps, maps and recordings of training episodes; the parameters of PPO; figures of other algorithms (spec 0018).
  - A limit for the time that recording takes (user decision: the data are needed).
  - Export of data or pictures; smoothing of the lines (user decision: a line that jumps shows the process).

## Requirements

### Points of a training
1. **When.** A *point* sums up what has happened since the point before, at most about 100 per stage (user decision, 2026-12-26):
   - After a message in which at least one side has learned, a point is made if at least 1/100 of the episodes of the stage's setting, rounded up, have ended since the point before (or since the start of the stage). With 10,000 episodes these are 100. Otherwise the next learning decides again.
   - The end of a stage makes a last point when episodes have ended or a side has learned since the point before, also without any learning. A point never covers two stages.
   - The cut is after the completions of the message and its learnings, before the next actions. It is the same for all values of a point.
   - Points are never changed or joined later.
2. **Game figures** of the episodes that have ended in the point:
   - number of episodes, exits, catches, turn limits (the last three add up to the first); sum of the steps of the hero;
   - for every learning side the sum of the rewards of these episodes and the number of episodes in it. The reward of an episode is everything that its actors earned by spec 0014, requirement 17, from its start, not discounted, whether or not the trainer used the decision; so in `BothInTurns` both sides have it in every point. An actor that never decided has 0. For the enemies it is the sum of all enemies divided by the number placed in this episode; an episode without a placed enemy is not in their sum and number.
   - An episode counts whole in the point in which it ended.
3. **Figures of the algorithm** for every learning side, over its learnings in the point, weighted by the decisions of each learning (its real rollout, every decision once):
   - *Randomness*: `train/entropy_loss` of the library with the opposite sign, divided by ln 9. 1: all nine actions equally likely; 0: always one certain action.
   - *Prediction*: `train/explained_variance` of the library: the share of the variance of the returns that the values explain. 1: all of it; 0: none; below 0: worse than none.
   - The trainer sends both, with the number of decisions, in the message that reports the learning, taken right after `train()` of this side. A value that is not finite is not sent and is left out of the mean, with its weight; without any there is no value, which is not 0.
   - The contract is changed; Host and trainer are updated together.
4. **Place** of a point: stage, number (from 1, without gaps over the training), and since the start of the training at the cut: running time in milliseconds (as the running time of the training page, without the queue), ended episodes, steps of the hero in them. Counters have 64 bits.
5. **Saving.** In the schema of Simulation, key training and number, values fixed at the cut.
   - A point is saved with the next progress save, the last one of a stage in the transaction of its result and model. So after a crash or a failure at most the last point that was made is missing. *Failed* saves a point that is waiting together with the failure; what has ended since is dropped.
   - A save that succeeded without an answer makes no second point. *Cancel* deletes the points with the training, and nothing of it is saved later (spec 0013, requirements 11 and 12).
   - Reading and saving the figures does not change what a model learns.

### Page *Charts*
6. An entry *Charts* in the menu *Statistics*. At the top the choice *Trainings* (default) or *Runs*; each keeps its own setting while the page is open, a new visit starts from the defaults. Below: what was added, with a dialog to add more and a button to remove each; the horizontal axis; the charts.
7. It starts with one chart. *Add chart* puts another one below it, at most 6; every one but the first can be removed. Each chart has its own vertical axis; the horizontal axis and what was added are common. Without anything added, or without any value to draw, the chart says so in words.
8. *Show chart* on *Series figures* opens the page with *Runs* and the ticked series; on the page of a training with *Trainings* and this training. It is disabled, with the reason, when nothing can be shown or more is ticked than allowed.
9. **Reading.** Only running trainings are polled (spec 0005, requirement 3), and only for the points after the last known number. When one ends, its rest is read once more. Everything else is read when it is added and with *Refresh*. An answer to a request from before a change of the choice does not bring anything back. What a read does not find any more disappears with one message; the rest stays. After any other error the last data stay (spec 0005, requirement 4).
10. Names of trainings and models are shown as plain text everywhere, never as markup. A long name is shortened in the legend, but its id is always visible, and the tooltip has the whole name.

### Trainings
11. A line is one learning side of one training; a joint training adds two, and each can be removed and added again. At most 10 trainings; one counts as long as one of its lines is there. A line keeps its colour in all charts until it is removed. The tooltip names training and side.
12. **Horizontal**: *Training time* (default, user decision), *Episodes*, *Steps* (of the hero). They belong to the training, not to a side. The axis starts at 0, but no point is made up there.
13. **Vertical**, calculated from the counts, not from rounded shares:

    | Value | Calculation | Lines of a joint training |
    |---|---|---|
    | *Success* (default) | hero: exits / episodes; enemies: catches / episodes | one per side |
    | *Found exits*, *Caught*, *Turn limit* | each / episodes | one for the training |
    | *Average steps* | steps of the hero / episodes | one for the training |
    | *Average reward* | rewards of the side / its episodes | one per side |
    | *Randomness*, *Prediction* | requirement 3, in percent | one per side |

    A value of the training is drawn in the colour of its first shown side and named without a side; it is there as long as one of the sides is.
14. A point without the value (no episode, no learning of the side, not finite) is left out, and the line joins its neighbours in the order of the numbers, also over stages. A single point is visible as a dot. No smoothing.
15. Shares have the fixed range 0 to 100%. *Prediction* has -100 to 100%; a lower value is drawn on the edge, the tooltip has the real one. The other axes fit the data, also below 0.
16. **Stages.** On every line the first drawn point of a stage is marked. The tooltip of a point has the line, stage, map, both values and the number of episodes, because a share over few episodes says little. Where points of several lines lie on each other, the tooltip names all of them.
17. A running training can be added; its line grows without moving what the user has chosen. The dialog lists all trainings with the number of their points; one without points cannot be added: *no data recorded* when it has ended, *no data yet* otherwise. A training that was queued before the update and runs after it has points like a new one.

### Runs
18. Only `Completed` series, at most 30. A series is one bar. The bars are grouped by the value on the horizontal axis; the colour is the pair of brains, hero and enemies; without enemies only the hero. Models are the same when their ids are, whatever their names (deleted: with the mark of the other pages). Two series of the same pair in one group are two bars; nothing is averaged. The tooltip has the id of the series, the brains, the settings that differ between the shown series, the episodes with and without a result, and the value.
19. **Horizontal**: *Map size* (default, user decision; ordered by cells, then width; 10x50 and 50x10 are two groups), *Share of blocks*, *Vision radius of the hero* (the whole map last), *Number of enemies* (as set). With a ready map, size and number of enemies are those of the map. It has no share of blocks: with this axis the series is not drawn and does not count for requirement 21, and the page names it.
20. **Vertical**: *Success* of the hero (default), *Caught*, *Turn limit*: each in percent of the episodes with a result, as the success rate of spec 0008; *Average steps of won episodes*, *Path compared with the shortest*: the figures of *Series figures*. A series without the value keeps its place, marked *—*; a value of 0 is a bar of height 0 with the text 0.
21. **Fairness.** The page names what differs between the drawn series:

    | Difference | Shown as |
    |---|---|
    | The value on the horizontal axis; brains and models | nothing |
    | Speed, vision radius, share of blocks, map size, number of episodes; with enemies in any series: their number, speed, radius and smallest distance | warning, unless it is on the axis |
    | Maximum turns | warning, except with the axis *Map size*, because it is meant to grow with the map |
    | Generated and ready maps together; different ready maps (objects and places, as *same conditions* of spec 0008) | warning, one sentence; only within a group with the axis *Map size* |
    | Seeds of generated maps | a neutral sentence |
    | Threads, recording, origin of an equal ready map | nothing |

    The comparison table and its *same conditions* stay as they are.

### API, limits, docs
22. `GET /api/trainings/{id}/points?after=`: the points after a number (default 0), in their order; an existing training without points gives an empty list, an unknown id 404. The list of trainings gets the number of points. The figures of the runs come from the existing query, now for up to 30 series; the comparison table of the UI stays at 10. For the warnings Statistics also says which of the series have the same ready map.
23. Docs: `overview.md` (flows *train a model*, *read the figures*), glossary (*point*, *randomness*, *prediction*), ADR 0006 (figures of the algorithm in the contract), the rules that change.

## Acceptance criteria
Whether a model learns well is never checked (user decision, 2026-12-26). The checks prove that points and charts say what has happened. Expected numbers are written in the tests or come from an independent record of the scripted episodes, never from the code under test.
- AC-1 [test]: Given a stage of 1,000 episodes (a point needs 10) and scripted learnings after 6, 4, 15 and 0 more episodes, then points are made after the second and the third learning, and the last at the end of the stage; counts, sums and places are those calculated by hand. Given a stage without any learning, then it has one point. Given a last learning that has already covered everything, then no empty point follows. The next stage starts anew, the numbers and places go on.
- AC-2 [test]: Given an episode that lasts over a point and over a change of the phase, when it ends, then all its rewards are in the later point, for both sides. Given one episode with one enemy that earns 1 and one with three that earn 1, 0 and 0, then the average reward of the enemies is 2/3; an episode without a placed enemy does not change it, and a point of only such episodes has none.
- AC-3 [test]: Given `Enemies`, `BothInTurns` and `BothAtOnce`, when one side, the other, or in `BothAtOnce` both in one message learn, then the figures of the algorithm are those of the right side. Given two learnings in a point with 100 and 300 decisions and predictions of -3 and 1, then it has 0; when the second is missing, -3; when both are, none.
- AC-4 [test, trainer]: Given a rollout of 328 decisions (batches of 256 and 72) with different inputs and several epochs, when the side learns twice, then every message has the values that the library logged for this learning of this side, not those of the one before or of the other side. Equal logits give a randomness of 1 within 0.001, equal returns give no prediction.
- AC-5 [test]: Given a missing value, 0 and -3 sent over gRPC, when the point is read through the API, then they are still missing, 0 and -3.
- AC-6 [test]: Given an independent record of the points that were made, when the database is lost before, during or after a save (also a commit without an answer), Host ends, or the trainer fails, then the saved points are the record without at most its last one, each once. A finished stage always has its last point. Given a cancel during a save, then no point is left.
- AC-7 [test, trainer]: Given the same seed, inputs and rewards on one thread, when a side learns three times with and without reading the figures, then actions, weights and optimizer are equal after each.
- AC-8 [test]: Given stages of 100, 101, 250 and 1,000,000 episodes with a learning after every episode, then they have at most 100 points and the last one, and the counts of the points add up to the episodes.
- AC-9 [test]: Given a prepared training with uneven distances between its points, equal places, a missing value, a negative reward and a prediction of -150%, when each horizontal and vertical value is chosen, then the *positions in the drawing* match a table calculated by hand: for x = 1, 2 and 101 the distances are 1 to 99, and points of two lines with the same x lie above each other.
- AC-10 [test]: Given a joint training, then the lines are those of the table in requirement 13. Given one side is removed, then the lines of the training stay; given both are, then it is gone and another training can be added; added again, a side has the same points.
- AC-11 [test]: Given two charts and three trainings, when the horizontal axis changes or a training is added or removed, then both charts follow and the other lines keep their colours; the vertical axis of one chart does not change the other. An eleventh training and a seventh chart cannot be added. *Trainings* and *Runs* keep their choices when the user goes from one to the other.
- AC-12 [test]: Given a running training, when points are saved, then the next poll asks only for the new ones and the line gets each once; after its end the last point comes too. Given a slow answer and a line that was removed meanwhile, then it does not come back. Given one of three series or trainings was deleted, when they are read again, then only it disappears. Given a 503, then the lines stay.
- AC-13 [test]: Given trainings without points (ended before this feature, failed at once, queued, just started), then the dialog has the right reason for each.
- AC-14 [test]: Given series with two pairs of brains on 10x50, 50x10 and 20x20, one pair twice on one map, a deleted and a renamed model with the same name, and a series without a won episode, then groups, order, colours, bars and marks are as in requirements 18 to 20. Given 10 episodes with 3 exits, 4 catches, 2 turn limits and 1 failed, then the values are 33.3%, 44.4% and 22.2%.
- AC-15 [test]: Given series for every row of the table in requirement 21, alone and with the value on the axis, then the page names exactly what the table says; a ready map that is not drawn with *Share of blocks* causes no warning and is back after a change of the axis.
- AC-16 [test]: Given ticked series or the page of a training, when *Show chart* is pressed, then the page has exactly these. The API accepts 30 series and refuses 31 with 400; the comparison table still takes at most 10.
- AC-17 [test]: Given a database from before this feature with ended and queued trainings, when it is migrated, then they are unchanged and have no points, and a queued one gets them when it runs.
- AC-18 [test]: Given names with markup and long names that differ only at the end, then legend, list and tooltip show them as text and they can be told apart.
- AC-19 [one-off]: Given a short real training with the container, then the sums of its points equal the episodes of each stage, and the charts show it in the browser without errors.
- AC-20 [one-off]: Given 10 trainings with 1,000 points each and 6 charts, then the page opens and changes its axis within 3 seconds.
- AC-21 [manual]: Given some trainings and series of the user, when the user opens the charts, then they are clear and readable.

## Constraints and assumptions
- Constraints: no new package without the user's approval; UI in Blazor and C# without own JavaScript where possible (MudBlazor 9.17, the map of the player is drawn as SVG by the UI itself).
- Trial build: not needed, no new project, package or service.
- Assumptions that can change the design:
  - `train/entropy_loss` and `train/explained_variance` are recorded once per `train()`, the first as the mean over all batches of all epochs, each batch with the same weight: documented (https://stable-baselines3.readthedocs.io/en/v2.9.2/_modules/stable_baselines3/ppo/ppo.html, https://stable-baselines3.readthedocs.io/en/master/common/logger.html).
  - Drawing: the charts are drawn by the UI itself as SVG in Blazor, like the map of the player, without JavaScript and without a new package. The rest of the page stays MudBlazor. Verified in a trial on 2026-12-26 (MudBlazor 9.17.0, .NET 11, Blazor Server, Release; folder deleted):
    - The scatter plot of MudBlazor with series of the type `Line` has right positions (x = 1, 2, 101: distances 1 to 99), but its lines have no points to hover and no tooltip, there is no option for the lower end of an axis (a single value of 50 gives an axis from 50 to 100), nothing marks a stage, and in the bar chart a missing value looks like 0.
    - Own SVG: 6 charts with 10 lines of 1,000 points appeared after 0.1 s (MudBlazor: 0.25 s); a tooltip with the nearest values follows the mouse in C#. In WebAssembly it is slower, not measured; AC-20 checks it.
  - Size: at most about 1,010 points per training (10 stages), about 200 bytes each, so about 0.2 MB: calculated. With the default settings a training on three maps has at most about 300.
- Feasibility checks for the plan stage: none yet.

## Open questions
- None.
