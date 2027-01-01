---
id: 0023-training-settings    # <feature>: folder name; dependencies live only in specs/queue.md
status: approved       # draft | approved
approved: 2026-12-31   # date, set by the architect only after the user's explicit approval
---
# Training settings: enemies per stage, small maps, a price for walking into walls, and the probabilities of a move

> Points marked **(proposed)** are choices of the architect. The user approved them with the whole text on 2026-12-31.

## Problem
- A training has one rule for the number of enemies (spec 0021). When it gives a number that does not suit one stage, the user can only change the rule for all stages.
- A stage cannot be smaller than 10x10, although Run and series play on maps from 2x1 on. So a model cannot begin with a very easy map.
- A map can be asked for more enemies than it has room for. The game then silently has fewer, and a training learns under other conditions than those that were set.
- An actor that walks into a wall pays only the normal price of a step. Nothing tells the model that the move itself was useless.
- The player shows what an actor did, but not how sure its model was. A bad move by chance and a bad habit look the same.

## Scope
- In scope:

  | Part | Content | Requirements |
  |---|---|---|
  | A | Number of enemies by hand for every stage | 1 to 4 |
  | B | Smaller stages; the enemies must fit on the map | 5 to 9 |
  | C | Penalty for a hit into a wall | 10 to 14 |
  | D | Player: one chosen actor, probabilities of its moves | 15 to 22 |

  Order: A, B, C, D. B uses the numbers of A; C and D do not depend on the others.
- Out of scope:
  - A mode that excludes impossible moves from the choice of the model (spec 0018, with MaskablePPO).
  - New charts. Gamma (the trainer already reports it as a learning parameter; it is no setting of the form).
  - Another distance, block share or speed for every stage.
  - A change of the placing of hero, exit, blocks and enemies, of the order of the random numbers, or of the input of a model.
  - Stamina in the panel of the actor (spec 0017).
  - Probabilities for brains without a trained model, during a training, or calculated later for old recordings.

## Requirements

### A. Number of enemies by hand
1. **Field.** In New training the column *Enemies* of the table of the stages becomes a field. It starts with the number that the rule of spec 0021 (way and value) gives for the map of the stage.
   - As long as the user has not typed in it, it follows every change of the way, the value and the size.
   - A typed number stays when the way, the value, the size or another stage changes, also when it is equal to the calculated one.
   - A typed number is recognizable, and one click in the field sets it back to the calculated one **(proposed)**. Emptying the field does the same **(proposed)**.
   - The field is there only for a stage with enemies. A training or stage without enemies shows 0 and no field. Switching the mark *With enemies* off and on again keeps the typed number **(proposed)**.
   - Moving or deleting another stage keeps the number with its own row. *Add below* copies it with the row, as every other value.
   - A typed number is a change of the table by the user. So, as today after any such change, the form no longer reads proposals by itself; the turns stay as they are and an error at the field says when they no longer fit. After the last typed number is set back and nothing else is changed, the form follows the settings again. A proposal that the user asks for replaces all rows and the typed numbers.
   - An answer to an automatic proposal counts only when neither the rows nor the settings that it was asked for have changed in the meantime. Otherwise it is dropped; an answer never overwrites a typed number.
   - While a stage is without enemies its typed number is only kept in the form: it is not checked, not sent and not in the name.
2. **Values.** Whole, 1 to 50, and it must fit (requirement 7). 0 is refused: a stage without enemies is set with its mark, so there is only one way to say it **(proposed)**. The value of the rule must be above 0 in a training with enemies, as today, also when every stage has a typed number.
3. **Meaning.** The number that counts for a stage is the typed one, otherwise the calculated one. This one number is used everywhere: the maps, the limit of 100,000 steps of all actors, the default turns of a stage that is sent without turns, the checks of requirement 7 and all pages. Turns that the user gave are never lowered, they are refused (spec 0021, requirement 23).
   - When the rule gives more than 50 or more than fit for a stage with a valid typed number, that is no error: the rule is not used there.
   - A proposal knows no typed numbers; it uses the rule. It also gets the block share and leaves out stages in which the enemies of the rule do not fit, as it leaves out those that are too narrow today. When they do not fit on the largest map, the proposal is refused and the table stays. A start without stages uses the same proposal.
4. **Saved and shown.** A stage saves whether its number was typed, and the number. Stages from before this feature have no typed number and are unchanged.
   - The page of a training shows the number of each stage and marks typed ones.
   - *Start similar* copies typed numbers as typed. *Run* and *Start series* from a stage with a typed number are filled with *Fixed number* and this number; from any other stage as today.
   - The automatic name gets an `m` after the part of the enemies when at least one stage with enemies has a typed number, for example `e3sm` **(proposed)**.
   - API: an optional number per stage; omitted or `null` means calculated. Requests of today that fulfil requirement 7 stay valid and mean the same. The number on a stage without enemies is refused (400).

### B. Small maps and room for the enemies
5. **Smallest stage** is 2x1 instead of 10x10, the same limits as in Run and series. The largest stays 150x100.
   - Only the limits of a stage change. The proposal keeps its own smallest size of 10x10, for the size that is asked for, for its stages and for the first stage without enemies **(proposed)**, so every proposal of today stays the same; smaller stages are typed. The two limits are separate, in Host and in the form.
   - *Start similar* of a training whose largest stage is below 10x10 copies the stages unchanged; the size for a new proposal then shows at least 10 per side.
6. **Distance in a training.** The rule stays: the smallest distance of the enemies to the hero is less than the width of every stage with enemies. The message names the stage, its width and the distance, and says what to do: a smaller distance, a wider stage, or a stage without enemies. The default distance is 5, so stages up to 5 wide always need one of these. Run, series and presets do not have this rule, as today; there only requirement 7 decides.
7. **The enemies must fit**. For a generated map with enemies the API calculates the most enemies that are possible and refuses more (400, with the field and, in a training, the stage). It applies to every stage with enemies, to Run, to Start series and to saving a preset.
   - With width W, height H, distance d and block share s in percent, all divisions rounded down:

     ```
     cells = max(0, max(0, W - d) x H + min(W, d) x max(0, H - 2d + 1) - 1)
     most  = cells - cells x s / 100        when H > 1
     most  = cells                          when H = 1
     limit = min(50, most)
     ```

   - `cells` are the cells at least d away from the hero, without the exit, for the rows of hero and exit that leave the fewest. The hero starts in column 0 and the distance is the larger of the two directions, so all columns from d on count; the second term are the cells of the nearer columns that are far enough above or below. On a map with one row no block can stand, because it would close the only way.
   - It is a limit for what can be asked for, not a promise: blocks can leave more or less room on a single map (requirement 9).
   - It is an integer calculation without rounding errors. Host and UI use the same function.
   - Examples, to be used as test data:

     | Map | d | Blocks | cells | most | limit |
     |---|---|---|---|---|---|
     | 2x1 | 1 | 20% | 0 | 0 | 0, no enemies possible |
     | 3x1 | 1 | 50% | 1 | 1 | 1 |
     | 2x2 | 1 | 20% | 2 | 2 | 2 |
     | 3x3 | 1 | 50% | 7 | 4 | 4 |
     | 5x5 | 1 | 20% | 23 | 19 | 19 |
     | 5x5 | 3 | 20% | 9 | 8 | 8 |
     | 10x1 | 2 | 20% | 7 | 7 | 7 |
     | 10x10 | 5 | 20% | 54 | 44 | 44 |
     | 10x10 | 9 | 20% | 9 | 8 | 8 |
     | 10x10 | 1 | 20% | 98 | 79 | 50 |
     | 2x10 | 3 | 0% | 9 | 9 | 9 (not possible in a training) |
     | 5x5 | 5 | 20% | 0 | 0 | 0, no enemies possible |

   - Order of the checks: the limits of the single values, then in a training the distance (6), then the number. A number above the limit gives one error, not one for 50 and one for the room.
   - The largest possible value that the error names for a rule (spec 0021, requirement 22) is the largest one that gives this limit, not 50: on 10x10 with distance 9 and 20% blocks it is 8.49% of the cells.
   - A ready map is not checked: its enemies are on it. A setup with 0 enemies is not checked.
   - Only new work is checked: a new start and saving a preset. The check is not a part of the checks that run for every episode. What was saved before is shown and can be deleted; a stopped series among it can be resumed and a queued series or training is played to its end. A form filled from such a source shows the error at the field.
   - A repeated request with the key of a start that exists already gets this start as today, also when the same values would now be refused. So the check comes after the lookup of the key.
8. **Forms.** New training shows the limit for every stage with enemies, Run and Start series for their map: *at most N*. It follows the size, distance and block share at once. When N is 0, the form says that no enemy fits. With a way other than *Fixed number* the error names the calculated number and the limit.
9. **Fewer than set** (the count is **(proposed)**). The limit cannot promise the number: blocks lie by chance, can gather far from the hero and can close off cells. The placing stays as it is, so such a map gets fewer enemies and the game is played.
   - A training counts for every stage the ended games whose first state had fewer enemies than the number of the stage (requirement 3), over all ended games of the stage, not over the last 1,000. A game that is broken off at the end of the stage does not count in either number. Both numbers are saved together. It counts also when the enemies do not learn, or none of them has acted. Its page shows it in the table of the stages, for example *Fewer enemies: 12 of 4,000 games*, also as 0. A stage without enemies has *—*, one without an ended game *no games yet*.
   - Old stages have no number: *—*, with the reason in words. A training that was queued before the update and starts after it has it.
   - Counting changes nothing in a game or in what the model gets.

### C. Penalty for a hit into a wall
10. **Setting.** *Penalty for one hit into a wall*, separately for the hero and for the enemies, in the rewards of the side that learns. The price is for ONE hit, for example -0.005, not a sum for the episode.
    - From -1 to 0, at most 4 decimals **(proposed)**, everywhere: field, request, database, answer, pages and copy. The other rewards keep their 2 decimals. The default is 0, which changes nothing.
    - A side that does not learn has no such setting; giving it is refused, as with the other rewards.
    - Omitted in a request means 0. Trainings from before this feature have 0 for the sides that learned, and nothing for the others: a training of only the hero gets no rewards of the enemies by the migration.
11. **What is a hit.** A step into a block or over the edge of the map, whose result is *blocked*. It is the *blocked step* of the glossary, now also for the enemies.
    - No hit: a move into the exit by an enemy, a move into another enemy, the catch, and *stay* **(proposed** for the exit and the other enemy**)**: neither is a wall.
    - Whether the actor could see the wall does not matter.
    - What was in the way is taken from the step itself, when it is made, and kept with this decision of this actor in this game until the decision is completed. It is not derived later from the map: another actor can have moved away by then.
    - The result *blocked*, the input of the model and the figures *blocked steps* (only the hero) and *in each other's way* do not change.
12. **Reward.** The price is added to the reward of the decision that made the hit, together with its share of the step penalty, and with the reward of the end when the episode ends before the actor decides again. The sum of an episode is therefore: shares of the steps + number of hits x price + reward of the end.
    - Every hit of every actor counts for this actor only. The average reward of the enemies stays the average over all placed ones.
    - The reward is calculated in Host, as today. The trainer gets only the finished sum; `trainer.proto` and the Python code do not change.
13. **Form.** The label and tooltip say *for each hit*; those of the step penalty say *for all steps of the longest episode together*, so the two cannot be mixed up. Next to the price the form shows the highest cost of hits for one actor in an episode, without steps and end: price x turns x speed, for the stage with the most turns, for example *at worst -15 per episode (1,000 turns x speed 3)* for -0.005. For 0 it shows nothing. It is information, not a limit. The two examples of a win and a catch after half of the episode, which the form has today, say that they are without hits.
14. **Shown.** The page of a training shows the price with the other rewards of the side, also 0; an old training shows 0. *Start similar* copies it. The average reward of an episode contains the hits, as it contains every other reward. The automatic name does not change.

### D. Player: one actor and its probabilities
15. **Chosen actor.** The player of Run and of recordings has one chosen actor or *All*. It is chosen in a dropdown (*Hero*, *Enemy 1*, *Enemy 2*..., *All*) or by a click on the actor on the map. Names and numbers are those of the journal today. The list has every actor of the first state, also one that never acts.
    - The hero is chosen at the start. A new run or recording starts with the hero again; moving through the steps, playing and pausing keep the choice.
    - The chosen actor is highlighted on the map at every step, not by color alone, and also where its cell is not visible to the hero. A click on a cell without an actor changes nothing. When two actors are in one cell (the catch), the click chooses the enemy **(proposed)**.
    - Everything that a click can do can be done in the dropdown with the keyboard.
    - The switch *Only the hero* goes away: the dropdown replaces it.
    - Without enemies the dropdown is not shown **(proposed)**; the one actor is the chosen one.
16. **Journal.** With a chosen actor the journal has only its moves up to the shown step, the newest first; with *All* the common journal of today. The numbers of the steps and the jump by a click on a line stay. It must work for every actor as fast as for the hero today: only the needed lines are read, also when hundreds of steps of others lie between two of them. When the chosen actor has not moved yet, the journal says so.
17. **Probabilities in the journal.** With a chosen actor every line shows the probabilities of its nine actions at this move, in whole percents, and marks the action that was made. In *All* the lines stay as they are.
18. **Panel of the actor.** It names the chosen actor and shows the probabilities of its next move: those of its first step after the shown one.
    - It is found also when hundreds of steps of others lie before it, with one bounded read for this actor and not by paging through all steps. *Next* is always the first later step, also when it has no data and a later one has.
    - They are the ones that the model really had when it made that move. Other actors can move in between, so they can belong to a later situation than the one on the map; the panel names the number of that step.
    - It says so in words when there is nothing to show: the actor does not move any more in this episode; the next move is not played yet; the actor has no trained model; no data were recorded. A read that failed is shown as failed, not as *no data*. With *All* the panel asks to choose an actor.
    - When several reasons are true, the first of these counts: no trained model, does not move any more, not played yet, no data.
    - *Does not move any more* is only said when the episode has ended and all its steps were looked at: an answer from before the end is asked for again. It works also while the player is paused.
    - An answer or an error that belongs to another actor, another shown step or another episode than the ones chosen now changes nothing, in the panel and in the journal.
19. **Which numbers.** The nine probabilities from which the action was drawn, in the order of the actions in the code, each rounded to the nearest whole percent, a half up. They are not corrected to a sum of 100 (96 to 104 is possible). 0 is shown as *<1%*. The order in recordings and in the API is fixed: up, down, left, right, stay, up-left, up-right, down-left, down-right.
    - Recording them changes no game: same seed, same moves, with and without them, and the same moves as before this feature. The action is drawn from the exact numbers of the model, never from the rounded ones, and with the same one random number.
    - Random, GoRight and Chaser have none: *No probabilities: this actor has no trained model*. In one game one side can have them and the other not.
20. **Recording.** Saved with the step, not recalculated from the model, so they stay when the model is deleted.
    - Run always keeps them. *Save* of a run plays it again as a series with one recording (spec 0008); this series has the setting on, so its recording has them.
    - A series has the checkbox *Record move probabilities* in its recording settings, off by default because of the memory. Without recording it has no effect and is not available. It is saved with the series, shown with its settings, kept on a resume and copied wherever the recording settings are copied. A series that existed before and records gets *off*; one that does not record still has no recording settings.
    - In memory one byte per action, 9 per step. In the saved JSON an optional list of nine whole numbers in the step; missing means *no data*. `null` in its place is damaged; a step without data has no member. The numbers are a JSON array, not text. The format version of recordings rises to 4, versions 1 to 3 stay readable and never have probabilities. The version of ready maps stays 2.
    - A list with another length than nine, or a number outside 0 to 100, is a damaged recording as in spec 0008.
    - The existing limits of the memory for recordings count the larger JSON.
21. **Old recordings** and those of a series without the checkbox show *No data* instead of the probabilities. Everything else in the player works with them.
22. **API.** The steps of a run and of a recording give the nine numbers or `null`. The list of the actors, with side and whether each has a trained model, is there from the first state on, independent of the steps. For a recording it comes from the settings of its series, so it is right also after the model is deleted. The queries for steps work forward and backward for any actor of the episode; `hero` stays valid; an unknown actor or an id of another object is refused (400). Names are fixed in the plan.

### Documents
23. Glossary (*hit into a wall*, *chosen actor*, *move probabilities*; *blocked step* also for enemies), `overview.md` where it names the recording, the limits and the rewards, and the tooltips of all new and changed settings in the way of spec 0021.

## Acceptance criteria
Tests of the training check that the code does what is set, never how well a model learns.

**A**
- AC-1 [test]: Given a rule *3 per 10x10 by side* and stages 10x10, 20x20 and 30x30, when the second gets the number 10 by hand, then the form shows 3, 10, 9. When then the value becomes 4, then 4, 10, 12; when the second map becomes 40x40, then its number is still 10; after the reset it is 16 and follows again.
- AC-2 [test]: Given a typed number equal to the calculated one, typed through the field, when the rule changes, then it stays. Given a typed number in the third stage, when the first is deleted, then it is still in the same row; *Add below* copies it. Given an automatic proposal whose answer is held back, when a number is typed or a setting is changed there and back, and then the answer comes, then the typed number is still there. A proposal by the user removes typed numbers; a failed one changes nothing. With the mark off, the request, the name and the errors do not contain the typed number; with the mark on again it is back.
- AC-3 [test]: Given a training with the typed number 4 in stage 2 and a rule that gives 9, when it is played, then every map of stage 2 is set up with 4 enemies and those of the other stages with the calculated number; the answer of the API has the numbers and which one was typed, also after a restart of Host.
- AC-4 [test]: Typed 0, -1, 51, 1.5 and a number on a stage without enemies are 400 with the path of the field; 1 and 50 are accepted where they fit. A rule that gives 75 for a stage with typed 5 is accepted; without the typed number it is refused.
- AC-5 [test]: On 150x100 with the speeds 3 and 2 and a rule of 5 enemies, 3,000 turns are accepted; with a typed 50 they are refused and 970 are accepted; a stage sent without turns and with a typed 50 gets 970. A rule of 0.5% (75) with a typed 5 is accepted. The limit of 20,000 steps of one actor still holds. A start without stages with fixed 10, distance 9 and 20% blocks has no 10x10 stage with enemies and is accepted; for the size 10x10 it is refused.
- AC-6 [test]: *Start similar* of a training with one typed and one calculated number gives the same two kinds; *Run* from the typed stage is filled with *Fixed number*, from the other one with the rule. The name has the `m` only with a typed number.
- AC-7 [test]: Given a database with trainings of before, when it is migrated, then their stages have no typed number and the same numbers as before, and a request of today without the new field starts the same training.

**B**
- AC-8 [test]: A stage 2x1 without enemies is accepted, and a training on it plays through the real trainer: the first states are 2x1, there is at least one learning, and the model can be used in Run. Refused stages: 1x1, 2x0, 151x1, 2x101; accepted: 2x100, 150x1. Proposals: 9x10 and 10x9 are refused; those for 10x10, 50x10 and 150x100, with and without enemies, are equal to stored ones of before. *Start similar* of a training with only 2x1 keeps its stage.
- AC-9 [test]: The function gives every row of the table in requirement 7, and the UI shows the same numbers as Host.
- AC-10 [test]: For all maps from 2x1 to 12x12, all distances from 1 to 14, block share 0 and every row of hero and exit: the number of cells that the placement code finds, before the number of enemies is taken from them, is never below `cells` and equal to it for at least one pair of rows. This compares the formula with the real code and not with itself. Stored maps of before for some seeds, with blocks and enemies, are still equal.
- AC-11 [test]: Each limit of the table above 0 is accepted and one more is refused, in Run, Start series, a preset and, where its distance is possible, a stage, with the field and the stage; with the limit 0 already 1 is refused, and 0 enemies are accepted. The same with the distance omitted (5). In a training with two stages where only the smaller has too many, the error names the smaller one. The largest value in the error is accepted and 0.01 more is refused. The form follows size, distance and block share.
- AC-12 [test]: In a training a distance equal to the width is refused with the message of requirement 6 and no second error; width - 1 is accepted where the enemies fit, and on 3x1 with distance 2 it is refused for the number. A stage without enemies is accepted with any allowed distance.
- AC-13 [test]: A ready map with more enemies than the formula allows starts. Given a database of before with a preset, a queued series, a queued training and a stopped series that no longer fit, when it is migrated, then all are shown, the queued ones and the resumed one end with valid results, and the training has the count of requirement 9. The original start requests with their keys give 200 and the same id, and no second one starts; the same values with a new key are 400. Saving the preset again is refused.
- AC-14 [test]: Given a crowded setup in which some games have fewer enemies than set, when more than 1,000 games of a stage have ended, then the count is that of exactly the ended games, matched game by game with their first states: also with many at the beginning and none later, with games broken off at the end, with enemies that do not learn, and with a typed number that differs from the rule. With enough room it is 0. After a restart both numbers are those saved last. An old stage shows *—* and not 0.

**C**
- AC-15 [test]: Given a scripted episode of the hero with a known number of steps, 2 hits into a block, 1 over the edge and then the exit, when the price is -0.005, then the rewards of the single decisions are the calculated ones and their sum is step shares + 3 x -0.005 + exit reward. With the price 0 all rewards are equal to those of before this feature, bit by bit.
- AC-16 [test]: For enemies: a block and the edge cost the price; another enemy, the exit, *stay* and the catch do not, also when the other enemy has moved away before the decision is completed. Of two enemies only the one that hits pays, also with several games at once that have the same ids. Different prices for hero and enemies in a joint training reach the right side. One hit at -0.005 by one of two enemies changes the saved average reward of the enemies by -0.0025. The input of the model and the figures of requirement 11 are the same as without the feature.
- AC-17 [test]: A hit in the last step of an episode (turn limit), and a hit after which another actor ends the episode by a catch, are paid exactly once, together with the reward of the end and the bonus of the one that has caught.
- AC-18 [test]: In two halves that meet at the field `reward`. Host, over real gRPC with a scripted trainer: with known hits and moves without a hit on both sides, every received reward, matched by game, actor and number of its decision, is the expected one (calculated by hand, rounded once to the float), and none is missing. Python: given messages with rewards such as -0.0001, -0.005 and -1, the buffer from which the learner learns has for each decision, matched the same way, exactly this float. A test that reads only the settings is not enough.
- AC-19 [test]: 0, -0.0001 and -1 are accepted; 0.1, -1.0001 and -0.00001 are refused; so is the price for a side that does not learn, also 0. In a joint training -0.0001 for the hero and -0.005 for the enemies come back unchanged from the database after a restart, in the answer, on the page and in the request of *Start similar*. The other rewards still refuse 3 decimals. An old training shows 0 for the sides that learned and has no rewards for the others; an old request means 0.
- AC-20 [test]: The highest cost is price x turns x speed of the side, for the stage with the most turns, and follows price, turns, speed and the removal of that stage; for 0 nothing is shown. The examples after half of the episode say that they are without hits.

**D**
- AC-21 [test]: The recorded percents of a step are those of a model with known outputs that differ for all nine actions and from step to step, in the fixed order, for several enemies and for episodes in parallel; the marked action is the one that was made. Live, saved and reloaded values are equal step by step.
- AC-22 [test]: The same seed gives the same episode, step by step, with and without recorded probabilities, for a model of the hero, of the enemies and of both, and it is the stored episode of before this feature. Among its draws is one that would give another action with the rounded percents.
- AC-23 [test]: Rounding: 0.4% is 0 and shown as *<1%*, 0.5% is 1, 100% is 100; nine equal ones are 11 each and are not changed to a sum of 100.
- AC-24 [test]: Journal: given an episode with hero and 3 enemies, when each actor is chosen, then its lines are exactly its steps up to the shown one, in the right order; *All* gives the lines of today; a click on a line jumps to this step. The same with a hero of speed 1 and 11 enemies of speed 10, so that more than 100 steps of others really lie between two of its moves (the test checks the gap), over several pieces; the number of reads and of kept steps stays limited. Actors with ids that are not in a row, and one that never acts, are in the list.
- AC-25 [test]: Panel: at step 0, between two moves of the actor, directly before its move and after its last move it shows the numbers of the first later step of this actor, with the number of the step, or the right text; also after a jump in the large episode of AC-24, with one bounded read. In a running Run where the next move is not played yet it says so, and shows it when it arrives, also when paused. An empty answer that comes only after the end, a stop or a failure of the run was reported does not hide a last move.
- AC-26 [test]: A trained hero with Chaser enemies, and the other way round, over both sources: numbers for the trained side, *no trained model* for the other, from step 0 on. In an old recording the trained side says *No data* and the other still *no trained model*, also after the model is deleted and the recording is opened anew. When the next step has no data but a later one has, it says *No data* for the next one. Refused: an unknown actor and the id of a block.
- AC-33 [test]: Given held back answers, when the actor is changed from A to B to *All*, the shown step goes back or another recording is opened, and then the old answers and errors come, then panel and journal show only what belongs to the present choice.
- AC-27 [test]: A series with the checkbox saves the numbers; one without has the same body as before apart from the version. A resumed series keeps the setting. A series saved from a run has them, equal to those of the run. After the model is deleted the recording still shows them. After the migration an old series with recording has *off*, one without recording still has no recording settings, and a resumed old one has readable recordings of versions 3 and 4.
- AC-28 [test]: Stored files of versions 1, 2 and 3, the last with enemies and diagonal moves, are read as before, and one of them with an added list shows no probabilities. Hand-written files of version 4 are read with, without and with only some of the lists. 8 or 10 numbers, -1, 101, 1.5, `null`, a `null` among the numbers and a text are a damaged recording with its code, when viewed and when a series starts from it. The saved JSON itself, not only what is read back, has an array of nine whole numbers or no member. Ready maps are still written in version 2.
- AC-29 [test]: The rule for 16 MB of waiting recordings (spec 0008) counts the bytes with the probabilities: with a limit between the sizes of the same steps with and without them, the save starts, and new episodes wait during a held back save, only with them.
- AC-30 [one-off]: In the browser: the choice by dropdown, keyboard and click on the map gives the same result; a click on an empty cell and on the cell of a catch; the highlight is right at several steps, on a 150x100 map, and for an enemy outside the vision of the hero; all nine numbers and the mark of a line can really be read, also with long coordinates; in light and dark theme; a new run begins with the hero.
- AC-31 [one-off]: One series of 100 recorded episodes on 50x50 with trained models on both sides and 15 enemies, same seed and threads, with and without the checkbox: the moves are the same, and the number of steps and of lists, the bytes in the database and the peak memory of Host are in the report. No target; it shows whether the default *off* is still right.
- AC-32 [manual]: The user finds the journal of one actor, the panel and the labels of the two kinds of penalty clear.

## Constraints and assumptions
- Trial build: not needed, no change of the architecture.
- Verified in the code on 2026-12-30 (read, not run):
  - `TrainingLimits.MinWidth` and `MinHeight` are 10; `EpisodeLimits` has 2 and 1. `TrainingSettingsValidator` has the rule of the distance; `EnemyRules.CheckNumber` checks only the 50 and, for a training, only the largest stage. With the room this is no longer enough: a small stage can fail where the largest does not.
  - `MapGenerator`: hero in column 0, exit in the last column, both rows random; blocks: (cells - 2) x share / 100, rounded down, and none that closes the last straight way; enemies on reachable free cells at least the distance away; fewer when there are fewer cells.
  - Every episode is checked by `EpisodeSetupValidator.Validate`, also those of a resumed series and of a training; the new check must not go there (requirement 7).
  - `TrainingForm.AreStagesChanged` stops automatic proposals after any change of a row; requirement 1 uses this.
  - `World.CheckEntry` knows wall, enemy and exit apart; `Blocked` joins them.
  - `StepRangeDto` already filters forward and backward, but only for the hero. The recording answers carry no information about the brains.
  - `0.##` in the mapping of Host and in the texts of the UI would cut the price to 2 decimals.
  - The formula discussed first, `((W - d) x H - 1) x (1 - share)`, is too strict: it leaves out cells far above or below the hero. 10x10 with distance 1 has 98 such cells, not 89. The second term corrects it.
  - The formula was compared with a count of the cells on 2026-12-30 by a small script outside the repository: without blocks it is exact for the worst rows of hero and exit on all maps from 2x1 to 12x12 and distances from 1 to 14 (1,848 cases), and the table of requirement 7 is right. With blocks it is the average share, neither a guarantee nor an upper bound of a single map.
  - Rewards are calculated in `TrainingReward` in Host. `Calculate` gets the action and the end but not the result of the step, so the hit has to be passed to it. `CompletedDecision.reward` in `trainer.proto` is one `float`.
  - All rewards have at most 2 decimals, in the validator, the options for the UI and the columns (`numeric(5,2)`). -0.005 is not possible there, so the price needs its own number of decimals and its own column type.
  - `StepResult.Blocked` is also the result of an enemy that walks into another enemy or the exit, so it alone does not say that there was a wall.
  - `TrainedModelDecisionMaker` has the nine probabilities at every decision and drops them. `EpisodeStep` has no place for them. `RecordingFormat` is at version 3 and refuses missing required fields.
  - The journal has only the switch *Only the hero*; `HeroSteps` reads its steps in pieces.
- Assumptions, to be checked in the plan:
  - The trainer and the size of a rollout work with episodes of one or two steps (2x1). AC-8 checks it. If not, the minimum goes back to the user.
  - The real number of enemies of a game is known where a training counts its results.
  - In JSON the nine numbers take about 40 bytes per step. A step takes about 110 today (60 to 70 KB for 600 steps, spec 0008), so a recording grows by about a third to 40%. Calculated, not measured.
- For the user to know: a large price makes the sum of the hits larger than the reward of the exit. The model then mostly learns not to hit, for example by *stay*. This is general knowledge about rewards, not measured here; the worst sum in the form is there for it.

## Open questions
None. The user approved on 2026-12-31 the points marked **(proposed)**, above all:
1. The corrected formula of requirement 7.
2. Typed numbers from 1 to 50, no 0.
3. The price from -1 to 0 with 4 decimals; no price for an enemy that walks into another enemy or the exit.
4. The `m` in the automatic name.
5. The count of games with fewer enemies than set (requirement 9).
