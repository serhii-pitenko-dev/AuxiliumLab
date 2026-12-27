---
id: 0022-blocked-steps    # <feature>: folder name; dependencies live only in specs/queue.md
status: draft          # draft | approved
approved:              # date, set by the architect only after the user's explicit approval
---
# Blocked steps and collisions in the statistics

> Points marked **(proposed)** are not decided by the user yet.

## Problem
A trained model often walks into a wall or the edge of the map. The user wants to see in the statistics how often such useless moves happen, how often the hero walks into an enemy, and how often enemies walk into each other because they crowd (2026-12-27), and whether a longer training makes this rarer.

A part is there since spec 0008: *Share of blocked steps* of a series, but only in the opened panel of *Series figures* and in the comparison. A training counts the blocked steps of the hero and then drops them. Nothing is counted for collisions with enemies.

What the rules do today (spec 0014, requirements 5 and 6; they do not change):

| Move | Result today | Counted today |
|---|---|---|
| Hero into a block or over the edge | *blocked*, the episode goes on | in *blocked steps* |
| Hero into an enemy | a normal move; the episode ends as *caught* | as *caught*, not who walked into whom |
| Enemy into the hero | the same | the same |
| Enemy into another enemy | *blocked*, the episode goes on | no |
| Enemy into a block, over the edge, into the exit | *blocked*, the episode goes on | no |

## Scope
- In scope: three figures, each with one meaning, for series and trainings: *blocked steps* of the hero, *walked into an enemy*, *enemies in each other's way*.
- Out of scope:
  - A reward or penalty for any of them: not decided. A change of the rules of movement.
  - Enemies that walk into blocks, the edge or the exit.
  - Other useless moves, for example walking in circles or *stay*.
  - Figures for series and trainings from before this feature, except the blocked steps of series: the numbers were not saved.

## Requirements
1. **Figures.** Always calculated from sums, never as a mean of shares, so models with long and short episodes can be compared; over the won and lost episodes.

   | Figure | Definition |
   |---|---|
   | *Blocked steps* | blocked steps of the hero / all steps of the hero, as in spec 0008. Only blocks and the edge can block the hero, so an enemy is never in it. |
   | *Walked into an enemy* **(proposed)** | episodes that ended because the hero entered the cell of an enemy that was in its view at that decision / all *caught* episodes |
   | *Enemies in each other's way* **(proposed)** | steps of enemies that were blocked by another enemy / all steps of enemies |

   - *In its view* means: the cell was visible by the vision radius and the blocks in the observation for this step. The program cannot know whether a brain did it on purpose. A model that was trained without enemies does not get them as input, so it cannot avoid them; the tooltip says so.
   - An episode has at most one *walked into an enemy*, because it ends then. The other *caught* episodes are those in which an enemy entered the cell of the hero, or the hero entered one that it did not see.
   - Without anything to divide by (no step, no *caught* episode, no enemies) there is no value, which is not 0.
2. **Series figures.** The table gets the column *Blocked steps*. The panel and the comparison get the two other figures.
3. **Charts, runs.** All three are values of the vertical axis (spec 0019, requirement 20). *Blocked steps* works for all completed series, also old ones.
4. **Charts, trainings.** All three are values of the vertical axis (spec 0019, requirement 13), one line for the training. Every point saves the sums that they need. The axis has the fixed range of a share, 0 to 100%.
5. **Page of a training (proposed).** The table of the stages gets the column *Blocked steps*, and with enemies also the two others: over the latest episodes of the stage, the same up to 1,000 as *Found exits*.
6. **Old data.** What was not saved has no value: *—* in a table, no line or bar in the chart, with the reason in words. A migration adds the columns and changes no existing value. A series that is resumed after the update has episodes with and without the new numbers; the two new figures are calculated from those that have them. A training that was queued before the update and runs after it has all values.
7. **Behavior.** Counting changes nothing that happens in an episode, nor what a model gets or learns.
8. **API and docs.** The figures of a series, the points and the stages of a training get the numbers; glossary (*blocked step*, *walked into an enemy*, *in each other's way*), `overview.md` where it lists the figures.

## Acceptance criteria
Whether a model learns well is never checked.
- AC-1 [test]: Given scripted training episodes with 10 steps of which 5 are blocked and 90 steps of which 0 are blocked, in one point, then its share is 5%, not 25%; the sums of all points are those of the episodes.
- AC-2 [test]: Given a stage with more than 1,000 episodes, then its shares are those of the latest 1,000, calculated independently, and an episode that leaves them no longer counts.
- AC-3 [test]: Given a hero that steps into a block, over the edge and stays, then *blocked steps* is 2 of 3. Blocked steps of enemies do not change it.
- AC-4 [test]: Given scripted episodes in which the hero enters the cell of a visible enemy, that of an enemy it does not see (radius 0), and in which an enemy enters the cell of the hero, then all three end as *caught*, and only the first counts as *walked into an enemy*: 1 of 3.
- AC-5 [test]: Given scripted enemies that step into another enemy, a block, the edge, the exit and a free cell, and one that stays, then only the first counts as *in each other's way*: 1 of 6.
- AC-6 [test]: Given completed series with known results, then table, panel, comparison and chart show the same shares; without enemies the two figures of enemies have *—*, and with enemies but without a *caught* episode *walked into an enemy* has *—*.
- AC-7 [test]: Given a database from before this feature with ended series, a stopped series, and ended and queued trainings, when it is migrated, then they are unchanged; what was not saved shows *—*, not 0; the stopped series, when resumed, has the new figures of its new episodes; the queued training has all values when it runs.
- AC-8 [test]: Given a training whose points have the values and one without, when each value is chosen in the chart, then the first has the line calculated by hand and the second is named as not recorded.
- AC-9 [test]: Given the stored reference episodes, then they are the same step by step as before.
- AC-10 [manual]: Given a training and a series with enemies of the user, when the user opens table, charts and training page, then the three figures are clear and not mixed up.

## Constraints and assumptions
- Constraints: no change of the messages to the trainer; Host already knows everything that is counted.
- Trial build: not needed, no new project, package or service.
- Found in the code on 2026-12-27 (read, not run): the rules of the table above are in `World.CanEnter` and `Episode.Apply`; `EpisodeResult.BlockedSteps` exists for training episodes too, but `PointRecorder` and `StageOutcomes` do not use it; the results of episodes have `blocked_steps` since spec 0007. For collisions there is no number yet, so results, points and stages need new columns.

## Open questions
1. *Walked into an enemy*: is "the hero saw the enemy and stepped into its cell" the right meaning of the user's "deliberately"? Proposed: yes.
2. Are the figures also wanted for every stage on the page of a training? Proposed: yes, with the latest episodes, like *Found exits*.
