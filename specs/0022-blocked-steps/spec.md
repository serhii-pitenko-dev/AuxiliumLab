---
id: 0022-blocked-steps    # <feature>: folder name; dependencies live only in specs/queue.md
status: draft          # draft | approved
approved:              # date, set by the architect only after the user's explicit approval
---
# Blocked steps in trainings and charts

> Points marked **(proposed)** are not decided by the user yet.

## Problem
A trained model often walks into a wall or the edge of the map. The user wants to see in the statistics how often such useless moves happen (2026-12-27), and whether a longer training makes them rarer.

Half of it is there since spec 0008: *Share of blocked steps* of a series, but only in the opened panel of *Series figures* and in the comparison. A training counts the blocked steps of every episode and then drops them.

## Scope
- In scope: the share of blocked steps in the list of series figures, on both kinds of charts and for every stage of a training.
- Out of scope:
  - A reward or penalty for blocked steps: not decided.
  - Blocked steps of the enemies. The figure of spec 0008 is that of the hero, and so are all steps in the statistics.
  - Other useless moves, for example walking in circles or *stay*.
  - Figures for trainings that ended before this feature: their numbers were not saved.

## Requirements
1. **Definition**, the same everywhere and that of spec 0008: blocked steps of the hero / all steps of the hero, over the won and lost episodes. A step is blocked when the rules of the world answer it with *blocked*, whatever was in the way. The share is calculated from the two sums, never as a mean of shares, so models with long and short episodes can be compared. Without a step there is no value, which is not 0.
2. **Series figures.** The table gets the column *Blocked steps* with the share; panel and comparison stay as they are.
3. **Charts, runs.** *Share of blocked steps* is one more value of the vertical axis (spec 0019, requirement 20). It works for all completed series, also old ones.
4. **Charts, trainings.** *Share of blocked steps* is one more value of the vertical axis (spec 0019, requirement 13), one line for the training. Every point also saves the sum of the blocked steps of the hero in its episodes. The axis has the fixed range of a share, 0 to 100%.
5. **Page of a training (proposed).** The table of the stages gets the column *Blocked steps*: the share in the latest episodes of the stage, the same up to 1,000 as *Found exits*.
6. **Old data.** Points and stages from before this feature have no value: *—* in the table, no line in the chart, and the chart says that nothing was recorded. A migration adds the columns and changes no existing value. A training that was queued before the update and runs after it has the values.
7. **Learning.** Counting changes nothing that a model gets or learns.
8. **API and docs.** The points and the stages of a training get the numbers; glossary (*blocked step*), `overview.md` where it lists the figures.

## Acceptance criteria
Whether a model learns well is never checked.
- AC-1 [test]: Given scripted training episodes with 10 steps of which 5 are blocked and 90 steps of which 0 are blocked, in one point, then its share is 5%, not 25%; the sums of all points are those of the episodes.
- AC-2 [test]: Given a stage with more than 1,000 episodes, then its share is that of the latest 1,000, calculated independently, and an episode that leaves them no longer counts.
- AC-3 [test]: Given steps into a block, over the edge and a *stay*, then the first two are counted and the last is not; blocked steps of enemies are not counted.
- AC-4 [test]: Given completed series with known results, then table, panel, comparison and chart show the same share; a series without a won or lost episode has *—*.
- AC-5 [test]: Given a database from before this feature with ended and queued trainings, when it is migrated, then they are unchanged and the ended ones show no value, not 0; a queued one has values when it runs.
- AC-6 [test]: Given a training whose points have a share and one without, when the value is chosen in the chart, then the first has the line calculated by hand and the second is named as not recorded.
- AC-7 [manual]: Given a training and a series of the user, when the user opens table, charts and training page, then it is clear how often the hero walks into something.

## Constraints and assumptions
- Constraints: no change of the messages to the trainer; Host already knows the numbers.
- Trial build: not needed, no new project, package or service.
- Found in the code on 2026-12-27 (read, not run): `EpisodeResult.BlockedSteps` exists for training episodes too, `PointRecorder` and `StageOutcomes` do not use it; the table of episode results has `blocked_steps` since spec 0007.

## Open questions
1. Is the share also wanted for every stage on the page of a training? Proposed: yes, with the latest episodes, like *Found exits*.
