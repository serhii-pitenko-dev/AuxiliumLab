---
id: 0023-enemy-share    # <feature>: folder name; dependencies live only in specs/queue.md
status: draft          # draft | approved
approved:              # date, set by the architect only after the user's explicit approval
---
# Enemies as a share of the cells

> Points marked **(proposed)** are not decided by the user yet.

## Problem
Today the number of enemies is a fixed number for a whole training (spec 0014). Three enemies on 10x10 and three on 50x50 are two very different situations, but a training with stages of different sizes has the same three in all of them. So a model learns on a crowded small map and then on a nearly empty large one. The user wants to set the enemies as a percentage of the cells (2026-12-27).

## Scope
- In scope: the share of enemies as the setting for trainings, Run, series and presets; the number that follows from it, shown wherever the share is set.
- Out of scope:
  - A share of its own for every stage. Stages without enemies stay as they are (spec 0014, requirement 19).
  - More enemies than today, unless the user decides otherwise (open question 1).
  - Ready maps: their enemies are on the map, nothing is set.
  - Changes of the rules, of the placing and of the order of the random numbers.

## Requirements
1. **Setting.** *Enemies, % of cells* replaces *Number of enemies* (user decision, 2026-12-27, for trainings; **(proposed)** also for Run, series and presets, so that a model can be tried under the conditions it learned with). 0 to 50 with at most 2 decimals; default 0, which means no enemies, as today. A mode of training that needs enemies starts with 1.
2. **Number.** Enemies = width x height x share / 100, rounded to the nearest whole number, a half up, and at least 1 when the share is above 0. All cells of the map count, also blocks. It is calculated in decimal or whole numbers, so that no rounding error of a binary fraction changes it.

   | Share | 10x10 | 20x20 | 30x30 | 50x50 | 100x100 | 150x100 |
   |---|---|---|---|---|---|---|
   | 0.1% | 1 | 1 | 1 | 3 | 10 | 15 |
   | 0.5% | 1 | 2 | 5 | 13 | 50 | 75, too many |
   | 1% | 1 | 4 | 9 | 25 | 100, too many | 150, too many |
   | 2% | 2 | 8 | 18 | 50 | 200, too many | 300, too many |
   | 3% | 3 | 12 | 27 | 75, too many | 300, too many | 450, too many |

3. **At most 50 enemies** on a map, as today **(proposed)**. A share that gives more is refused (400) and is an error at the field, which names the map or stage, the number and the largest share that is possible there. It is never lowered silently: then the large stages would again have fewer enemies per cell than the small ones. In a training it holds for every stage with enemies.
4. **Other limits** use the calculated number: the 100,000 steps of an episode (spec 0014, requirement 2), and in a training this for every stage with its own number. The proposal of the stages lowers the turns of a stage by its own number. Fewer places than enemies still gives fewer enemies and is no error.
5. **Same maps.** A setup with a share gives exactly the map and episode that the same number gives today with the same seed.
6. **Forms.** At the field stands what the share means: in Run and Start series the number for the size of the map, in New training a column *Enemies* in the table of the stages with the number of each, 0 for a stage without them. Both follow every change of share and size at once. The pages keep their layout (spec 0010, requirements 2 and 4).
7. **Shown** is the share with the number: *1% (9 enemies)* for a series, a live run or a preset; for a training the share, and the number in the table of its stages. *Against 9 x Chaser* in the lists stays. The automatic name of a training has the share, `e1%` instead of `e2`; the names of existing trainings do not change.
8. **Charts and comparison.** The charts of runs get the axis *Enemies, % of cells*; *Number of enemies* stays. For the warning about different series (spec 0019, requirement 21) an equal share on maps of different size is no difference; when the axis is *Number of enemies*, a different share is not named either. *Same conditions* compares size and number as today, so old and new series can be compared.
9. **What exists already.**
   - Trainings, series and live runs keep their fixed number, are played to their end with it, also when they wait in the queue or are resumed, and show it as today, without a share. On the axis *Enemies, % of cells* a series has the share calculated from its number, rounded to 2 decimals.
   - Presets are changed by a migration to the share that is nearest to their number on their map. On maps up to 10,000 cells the number stays exactly the same; on larger ones it can differ by one.
   - *Start similar* (spec 0021) of a training with a fixed number fills in the share of its largest stage with enemies and says that smaller stages get fewer.
10. **API.** Requests have `enemies.sharePercent` instead of `enemies.count`; a request with `count` is refused (400), not ignored. Answers have the number, and the share where there is one; the stages of a training each have their number. The query for the proposed stages takes the share and answers the number per stage.
11. **Learning.** The input of a model and the messages to the trainer do not change. Existing models can play with any share.
12. **Docs.** Glossary (*share of enemies*), `overview.md`, the rules that name the setting.

## Acceptance criteria
Whether a model learns well is never checked.
- AC-1 [test]: Given the shares and sizes of the table in requirement 2, then the numbers are those of the table; 0.01% on 10x10 gives 1, 0% gives 0, and 0.5% on 10x30 (1.5) gives 2.
- AC-2 [test]: Given a share that gives exactly 50, then it is accepted; one that gives 51 is refused with 400, and field, stage, number and largest share are named, in Run, series, presets and for one stage of a training. A stage without enemies does not refuse it. A share with 3 decimals, below 0 or above 50, and a request with `count` are refused.
- AC-3 [test]: Given a seed, when a map is made with a share and by the code of before with the number that follows, then map and episode are equal; the stored reference episodes are unchanged.
- AC-4 [test]: Given a training with the stages 10x10, 20x20 and 30x30 and 1%, when it runs, then its episodes have at most 1, 4 and 9 enemies, exactly so many where there is room, and a marked stage without enemies has 0.
- AC-5 [test]: Given stages for which the number breaks the limit of steps only in the largest one, then the start is refused for this stage; the proposal gives turns that keep the limit in every stage.
- AC-6 [test]: Given the forms (bUnit), when share, width, height or a stage is changed, then the shown numbers are those that Host uses.
- AC-7 [test]: Given a database from before this feature with trainings (ended, queued), series (ended, stopped), live runs and presets with fixed numbers, when it is migrated, then trainings, series and live runs are unchanged, the queued training plays with its number in every stage and the stopped series goes on with its number; the presets give the same number on their map as before, on 150x100 one that differs by at most one.
- AC-8 [test]: Given series with the same share on two sizes, an old series with a number, and one on a ready map, then groups, warnings and *same conditions* are those of requirement 8.
- AC-9 [one-off]: Given Run, Start series and New training in the browser, then the layout of spec 0010 holds and the calculated numbers can be seen without a tooltip.
- AC-10 [manual]: Given a new training with enemies, when the user sets the share, then it is clear how many enemies each stage gets.

## Constraints and assumptions
- Constraints: no new package; the limit of 100,000 steps per episode stays.
- Trial build: not needed, no new project, package or service.
- Found in the code on 2026-12-27 (read, not run): the number is one value of the training for all stages (`TrainingGames`, `TrainingSettings.GetStepsPerTurn`); placing takes the first *n* of shuffled cells, so only *n* changes (`MapGenerator`); the limit is `EpisodeLimits.MaxEnemies`.
- An equal share is not an equally hard map: the way to the exit is longer on a large map, and the smallest distance at the start is a number of cells. The share makes the density equal, no more.
- Calculated: with 3% a map of 50x50 would have 75 enemies. With speeds 3 and 2 this is 153 steps per turn, so at most 653 turns instead of the usual 1,000. On 150x100 it would be 450 enemies and at most 110 turns.

## Open questions
1. More than 50 enemies? Proposed: no, a share that gives more is refused. A higher limit is possible, but the speed of trainings and of the player with so many enemies has to be measured first.
2. Does the share also replace the number in Run, series and presets? Proposed: yes.
