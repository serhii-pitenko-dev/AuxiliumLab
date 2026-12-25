---
id: 0014-enemies       # <feature>: folder name; dependencies live only in specs/queue.md
status: approved          # draft | approved
approved: 2026-12-25   # date, set by the architect only after the user's explicit approval
---
# Enemies: rules, brains and training of both sides

## Problem
The hero is alone on the map, and both GoRight and the trained model win 1,000 of 1,000 episodes on every tried size, so the brains can no longer be told apart by their wins. The user wants enemies that catch the hero, with their own characteristics and brains, wants to train the hero and the enemies, one side or both together, and wants to see how they behave.

## Scope
- In scope:
  - Enemies on the map: placing, order of moves, being caught, vision.
  - Brains of enemies: Random, Chaser, a trained model. GoRight goes around enemies.
  - Training with enemies: the hero learns, the enemies learn, both learn in turns, both learn at the same time.
  - Enemies in live runs, series, presets, recordings, ready maps, statistics and the UI.
- Out of scope:
  - Health, damage, abilities, stamina (their own spec); exchange of information between enemies.
  - Groups of enemies with different settings. The engine is ready for them (requirement 1), the settings are not.
  - Choosing several opponents for one training; training a finished model further; a hero brain that plans around enemies.
  - Larger maps and other stages (wishes W-6 and W-10 of spec 0010).

## Requirements

### World and rules
1. **Actors.** The *hero* is the actor that looks for the exit (kind `actor`, as before); an *enemy* is the new kind `enemy`, transparent like the hero. Every actor has its own speed, vision radius and brain in the engine, so that groups of enemies need no change of the rules later. The settings have one block for all enemies.
2. **Settings.** New, for live runs, series and presets. Without enemies everything plays exactly as before: the same maps, steps and results for the same seeds.

   | Setting | Default | Limits |
   |---|---|---|
   | Number of enemies (map) | 0 | 0 to 50 |
   | Smallest distance to the hero at the start (map) | 5 | 1 to 100 |
   | Speed of the enemies | 2 | 1 to 10 |
   | Vision radius of the enemies | 5 | -1 to 100, as for the hero |
   | Brain of the enemies | `Chaser` | `Random`, `Chaser`, `TrainedModel` with its `modelId` |

   Turns x (speed of the hero + enemies x speed of the enemies) is at most 100,000, the longest episode that exists today, so an episode does not get more steps than before. It counts the set number of enemies, not the placed one; on a ready map those of the map. It also holds for every stage of a training.

   With 0 enemies their other settings have no effect: they are accepted within their limits and saved as the defaults.
3. **Placing.** After the blocks, with the same random sequence of the map; without enemies nothing is drawn. So a seed gives the same hero, exit and blocks with any number of enemies, and the first enemies are the same when there are more of them.
   - Candidates are the free cells without the hero and the exit whose distance to the hero, max(|dx|, |dy|), is at least the setting, and from which an enemy can walk to the hero (eight directions, around blocks and the exit). They are taken in the order of their index, shuffled like the cells of the blocks, and the first ones get the enemies.
   - With fewer candidates there are fewer enemies, also none. This is not an error.
   - Ids go on after the last block. The *number* of an enemy (1, 2, 3...) is its place in the order of the ids.
4. **Order.** In every turn the hero makes all its steps, then every enemy all of its own, in the order of the ids. A turn of an actor is as before: up to *speed* steps, a new observation before each, *stay* ends it. The hero stands still while enemies move, and the other way round. The turn limit ends the episode after the last enemy of the last turn.
5. **Moves of an enemy.** Blocks, the edge, the cell of the exit and the cell of another enemy cannot be entered (*blocked*). The cell of the hero can. Who may enter which cell is a rule of the two actors and the cell, no longer only the flag *passable*; the flag of an enemy in an observation is *not passable*, like that of the hero, and brains decide by the kind.
6. **Caught.** When the hero and an enemy are in the same cell, whoever entered it, the episode ends at once with the new outcome *caught* (failure). The last step is a normal move, after which both are in this cell. The result has the id of the enemy that caught, also when the hero walked into it. The exit has no enemy in it, so a hero that reaches it always wins.
7. **Counting.** Steps, blocked steps and turns of the result, all figures and the recording filter mean the steps of the hero, so they can be compared with episodes without enemies. The numbers of the steps in a recording, a live run and the player go on over all actors; their last number, *all steps*, is a value of its own in the result, and paging, jumps and the end of the player use it. For results of before it equals the steps. The shortest path ignores enemies.
8. **Observation.** As in spec 0009, from the actor's own cell and radius. Hero and enemies do not hide anything. A visible hero or enemy has its id. An actor knows of the others only what it sees itself. An observation keeps the positions of the moment in which it was made, also when it is read for the first time after others have moved.

### Brains
9. **Session.** The setup of the decision session has id, side (hero or enemy), speed, vision radius, brain and model per actor. The brain of a side can be: hero `Random`, `GoRight`, `TrainedModel`; enemy `Random`, `Chaser`, `TrainedModel`. Another combination is refused (400).
10. **Chaser.** It remembers the cells it has seen like GoRight (spec 0012, requirement 2), but takes unknown cells as free. Closed are remembered blocks, the exit when it was seen, and cells in which it sees another enemy now. The first rule that applies:
    1. It sees the hero: go the shortest way to its cell.
    2. It remembers where it last saw the hero: go the shortest way there. When it stands there, or no way exists, it forgets the place.
    3. Otherwise one of the nine actions with equal probability, drawn like the brain Random.

    Rule 1 without a way also goes on with rule 3. Of several first steps of a shortest way it takes the first of the order in spec 0012, requirement 4. A cell in which its move was blocked without anything visible there (small radius) is closed for the rest of its turn only, because it can be another enemy. Only rule 3 uses a random number. It can choose the exit or a wall: then the step is blocked.
11. **GoRight and enemies.** Without a visible enemy it plays exactly as in spec 0012. A cell in which it sees an enemy is free in its memory, never a block (today it would stay a block until the cell is seen again). While it sees enemies, the *closed zone* is every cell at distance max(|dx|, |dy|) <= 2 of one of them. It is made anew from every observation, so it ends when the enemy is not visible any more. The first rule that applies:
    1. The exit has been seen, and a way through remembered free cells, only the cells of visible enemies closed, has at most as many moves as steps are left in this turn: go to it. No enemy moves before the hero is there.
    2. The hero is outside the closed zone: the rules of spec 0012, with the cells of the zone closed for ways and targets. It does not try an unknown cell in the zone, and an open cell needs an unknown neighbour outside the zone. A target that is not open in this sense is given up.
    3. The hero is inside the zone, or rule 2 finds neither a way to the exit nor an open cell: *retreat*. Of its own cell and the free remembered neighbours without an enemy take the one whose nearest visible enemy is farthest, counted in moves through remembered free cells (no way: farthest of all). Its own cell wins a tie, then the order of spec 0012, requirement 4. Its own cell means *stay*. The target and the side of spec 0012 are kept during a retreat and checked again by rule 2.

    Accepted: with an enemy in the only passage it can go to and fro until the turn limit; an enemy faster than 2 can reach it.

### Models
12. **Side of a model.** A model is of the side that it learned for and can be chosen only for this side. Speed, number of enemies and map are free; the radius is that of the model, as in spec 0013, requirement 15.
13. **Input, version 2.** As version 1 (spec 0013, requirement 7), with two more groups of cells after *visited* and before the six other numbers. With radius 5 it has 853 numbers.
    - *Opponent*: for the hero an enemy, for an enemy the hero. *Mate*: for an enemy another enemy; for the hero always 0.
    - The value of a cell is the *freshness* of what was last seen there: 1 - (turns since then) / 10, not below 0; so it is 1 in the turn of the sighting and 0.8 two turns later. Turns are those of the observing actor.
    - For every other actor only the last sighting counts. It is dropped when its cell is visible and the actor is not in it. With several in one cell of the group the greatest value counts.
    - As in spec 0015, requirement 3, width and height are divided by 100 and can be above 1.
    - Everything else is the same for both sides: an enemy also sees the exit, and its own speed divides its steps left.
14. **Version 1 stays.** A training without enemies makes a model of version 1, exactly as before. Models of version 1 can still be loaded and play the hero, also with enemies, but do not see them. The lists of models and the page of the training mark them with *does not see enemies*.

### Training
15. **Who learns.** A new setting of a training:

    | Value | Learns | The other side |
    |---|---|---|
    | `Hero` (default) | the hero | plays with a chosen brain or saved model; no enemies are possible too |
    | `Enemies` | the enemies | the same |
    | `BothInTurns` | one side at a time; the other plays its latest model and does not change | - |
    | `BothAtOnce` | both, in the same games | - |

    - The last three need at least one enemy.
    - With `BothInTurns` the hero begins, against enemies with random weights. The sides change after a number of learnings (setting, default 3, 1 to 100). The phases go on over the stages.
    - All enemies share one model. Each has its own memory, and every enemy's decisions are learned from.
    - The brain of a side that does not learn is played by Host; in a joint training the actions of both sides come from the trainer, always drawn from the probabilities.
16. **Settings.** A training also has the settings of requirement 2. A value that has no meaning in the chosen mode is refused (400).

    | Setting | Side learns | Side does not learn |
    |---|---|---|
    | Brain, model | not given | hero: default `GoRight`; enemies: default `Chaser` |
    | Vision radius | 1 to 10 | -1 to 100, or that of its model |
    | Turns x speed of a stage | at most 20,000 | only the sum of requirement 2 |
    | Rewards of requirement 17 | as there | not given |

    The smallest distance must be smaller than the width of every stage with enemies (400): the hero starts on one side and only the other side is surely that far. On purpose also on high, narrow maps.
17. **Reward.** For each learning actor; what happens between two of its decisions belongs to the earlier one. Each number is a setting of its own with at most 2 decimals: a win 0.1 to 100, a loss and the steps -100 to 0, the bonus 0 to 100.

    | Event | Hero | Enemy |
    |---|---|---|
    | The hero reaches the exit | +1 | -1 |
    | The hero is caught | -1 | +1 for every enemy, and a bonus of +0.2 for the one in the same cell |
    | Steps of a whole episode, in sum | -1 | -1 |

    - The sum for the steps is spread as in spec 0013, requirement 4, for an enemy over maximum turns x speed of the enemies.
    - Example, 10x10, hero with speed 3 and 200 turns: exit after 15 steps 0.975; caught after 15 steps -1.025; neither -1. Without the -1 for being caught, being caught early would cost less than searching to the end, and the hero would learn to give up.
18. **Rollout.** A training without enemies keeps the rollouts and games of spec 0013. A training with enemies has 8 games in all its stages, and a side learns when it has at least 8,192 completed decisions, those of all enemies together.
    - A decision is *completed* when its actor decides again or its episode ends; its reward is everything in between. Until then it is *pending*.
    - The trainer first takes in a whole message of Host, then checks. A side that has enough learns from all its completed decisions, also from those above 8,192, before the next actions are chosen. When both sides have enough, both learn, the hero first; neither uses data of the other.
    - Every decision keeps the probability and the value of the weights that made it. A pending one goes into the next rollout with them.
    - Advantages are calculated per actor and game. After the end of an episode nothing is expected; at the cut of a rollout the value of the pending decision of this actor stands for the rest.
    - `BothInTurns`: only the decisions of the side that learns are kept. When the sides change, pending ones of the old side are dropped.
19. **Stages.** Sizes, episodes and turns of the stages are those of spec 0015, maps and seeds of the episodes as in spec 0013. A stage always plays all its episodes, also when the threshold is reached earlier (user decision).
    - *Success* of a side is the share of its wins in the last 1,000 episodes: exits for the hero, catches for the enemies. The page shows exits, catches and turn limits. Episodes in which no enemy found a place or came to act count like all others.
    - *End*, with enemies: with the message in which the number of episodes is reached; all episodes that end in it count, in the order of the games. Every side that learns now then learns once more from its completed decisions, if there are at least 256; fewer are dropped. So every stage ends, however few decisions there are.
    - *With enemies* is a mark of every stage of a training with enemies. In the mode `Hero` the proposal begins with a stage 10x10 without enemies with 3,000 episodes; the user can remove it (optional, user decision). It is one of the at most 10, and nothing is ever added to a list that the user gives. Only this mode can have stages without enemies, at any place, but at least one has them (400). The input has version 2 in all stages. Reason: a hero that started against the Chaser from nothing learned to run away longer, but not to reach the exit (measured, see below).
    - The proposal of spec 0015, requirement 6, also gets who learns, the number, speed and smallest distance of the enemies. It gives the first stage and the marks, leaves out stages that are too narrow for the distance (the map itself too narrow: 400), and lowers the turns so that every sum of steps keeps its limit (150x100, 50 enemies, speeds 3 and 2: 970). A start without a list uses the same. With 0 enemies everything is as in spec 0015, with version 1 of the input.
    - Default episodes of the other stages: 10,000 as before, in the mode `Enemies` 30,000, because their episodes are short and give few decisions.
    - Threshold for the side that learns: default 80% without enemies, 30% with them (user decision). The training ends early after two stages one after another below it, as before. A stage without enemies in a training with them is marked by 80%, but for the early end it is as if it were not there: it neither counts nor sets the count back.
    - A joint training has no threshold and plays all its stages, because one side wins only at the cost of the other. Its stages end as *finished*, not as *reached* or *not reached*.
20. **Result.** A joint training makes two models, one per side, checked and saved together with the result of the stage, or none of them. When one is missing or cannot be read, the training fails and keeps the pair of the stage before.
    - A model is named by the id of the training and the side, everywhere: choice, loading, checks of use. The API gives the id; the side follows from the field. When it can be chosen follows spec 0013, requirement 15.
    - The page shows for each side how often it has learned. A side that has never learned has no model to choose.
    - *Cancel* deletes both models and is refused while one of them is in use, also as the opponent in a `Queued` or `Running` training, whose name is in the answer. As in spec 0013, requirement 11, of a cancel and a start that uses the model at the same time exactly one succeeds. Ended trainings keep the last name of their opponent with *(deleted)*.
    - Default names: `PPO hero 30x30 b20 r5 e2 #3`, `PPO enemies ...`, `PPO both ...` (`e2`: two enemies); without enemies as before. The mode, the opponent with the name of its model, and all rewards are saved with the training and shown on its page.
21. **Trainer.** The contract is changed. A message of Host has two lists: first the decisions that are completed, each with game, actor, reward and whether the episode has ended, then the actors that decide now, with game, actor, side and input. So an actor whose turn it is not gets its last reward too, before its game begins anew.
    - An actor that has not decided in an episode has nothing to complete; the outcome still counts for the success of its side.
    - Each side has its own size of the input, weights and optimizer; the learning parameters are those of spec 0013. A model that is sent has its side.
    - A missing, second or unknown action, or a completed decision that was never asked for, ends the training with *trainer failed*.
    - Host and the trainer are updated together; there is no compatibility with the old contract.

### Data, API, UI
22. **Data.** Existing series, presets, trainings and models get 0 enemies, the side hero and the mode `Hero`; nothing else of them changes.
    - Recordings get version **3** and ready maps version **2**, both with the kind `enemy` (recordings have version 2 since spec 0011). All earlier versions are still read, saved bodies are not changed, and `enemy` in an earlier version is unreadable.
    - A ready map has 0 to 50 enemies, each in a cell of its own without block, hero and exit. An enemy does not close the way from the hero to the exit for the check of the map, and it may be without a way to the hero.
    - A step after which the hero is caught can be watched, but not be the start of a series (400), like one on the exit.
    - With a ready map the number of enemies and the distance are not given (400), as width and height today; speed, radius and brain apply.
23. **API.** The settings of requirements 2, 15, 16 and 17 in the existing requests and answers, in a part `enemies`; `GET /api/options` with their limits, defaults and the brains of each side; `GET /api/models` with the side and whether the model sees enemies. A step has the id of its actor, as today. Map and steps of the player also have the cells that at least one enemy sees, whether an enemy sees the whole map, and whether the hero is seen. As in spec 0009 they are calculated only for the steps that are asked for. The steps can be asked for with the hero as the only actor; they keep their numbers. The explored cells of spec 0010 are those of the hero only; a step of an enemy adds none (an empty list) and takes none away.
24. **Statistics.** *Caught* is a reason of a loss of its own; the success rate is calculated as before. The recording filter gets the outcome *caught*; with a condition on the path it is an error, like the turn limit.
    - *Same conditions* over all compared series together: everything except the brains is equal, also the settings of the enemies, and either all have the same brain of the hero or all have the same brain of the enemies. A model is part of the brain. The order of the series does not matter.
25. **Map.** An enemy is a red actor with its number. Both areas of vision are always drawn (user decision): the light red one of all enemies together, over it the light blue one of the hero, so that the colours mix where they overlap. A hero in a red cell is seen by at least one enemy. A switch for each, both on at first; an area without a limit (radius -1) has no tint, one that covers the map only by its size has. The areas are those after the shown step. The grey of explored cells (spec 0010) is under both areas. Next to the map stands *Seen by an enemy: yes / no*, also without a tint.
26. **Player.** The journal has the steps of all actors, those of an enemy with its number, and a filter *Only the hero*. The end says *caught by enemy 2*. A step forward or back is one step of one actor. The trail is that of the actor of the shown step in its turn, never a line between two actors.
27. **Forms.** Run, Start series and New training have the number of enemies, and only when it is not 0 a line *Enemies* with the other fields, compact as in spec 0010. With 0 enemies the pages keep the layout of spec 0010: two lines, four rows. With a ready map the number is shown but cannot be changed, and the distance is not there; a change back to a generated map brings the fields back. New training has *Who learns*, the fields that belong to it, and the rewards of the sides that learn. The remark of spec 0010 about the last rollout is there only without enemies, because the end of a stage is another one with them.
28. **Logging and docs.** The messages of an episode name the enemies' settings and the acting actor. Glossary: hero, enemy, side, Chaser, caught, closed zone, freshness, joint training, phase. `overview.md`, ADR 0006 (two learners, the new contract), the rules of `.claude/rules/` that change.

### Order of the work
29. The plan has these parts in this order, each complete with its tests and usable in the UI, so that work that has to stop leaves something to test (user wish): (a) rules, Random, Chaser, GoRight, live runs, series, statistics; (b) training of one side; (c) `BothInTurns`; (d) `BothAtOnce`. Each part has the migration that it needs, and offers and accepts only the modes that exist.

## Acceptance criteria
"Scripted": a decision service of the test that plays given actions per actor. The scripted trainer is that of spec 0013.

- AC-1 [test]: Given 0 enemies, when the stored reference episodes of specs 0011 and 0012 and the maps of the seeds 1 to 1,000 are made, then they are unchanged. Given the same seeds with 1, 3 and 50 enemies, then hero, exit and blocks are the same, and the first enemies are the same in all three.
- AC-2 [test]: Given maps from 2x1 to 150x100, block shares 0, 20 and 50 and the distances 1, 5 and 100, then every enemy is in a cell of its own that keeps the distance and, by an independent search, has a way to the hero that does not use the exit. There are fewer enemies than set only when there is no candidate left.
- AC-3 [test]: Given each new setting just outside its limits, a brain or model of the wrong side, a setting that has no meaning in the mode, a distance not smaller than the width of a stage, or a ready map together with a number of enemies, also 0, then the answer is 400 with the field and nothing is started. Each limit value is accepted. 1,000 turns with the speeds 3 and 2 and 50 enemies (103,000 steps) are refused, with 48 (99,000) accepted, also in a training.
- AC-4 [test]: Given a hero with speed 3, two enemies with speed 2 and scripted actions with a *stay* of each, then the actors act in the order hero, enemy 1, enemy 2 in every turn, each with its own steps left and previous result; the turn limit ends the episode after enemy 2.
- AC-5 [test]: Given scripted actions, when an enemy moves into a block, the edge, the exit or another enemy, then the step is *blocked*. When an enemy enters the cell of the hero, or the hero that of an enemy, also in the middle of a turn, then the episode ends with *caught* and the right enemy, both are in the cell, and nobody acts after it. When the hero enters the exit next to an enemy, it has won.
- AC-6 [test]: Given a hero that stays, enemy 1 that stays and enemy 2 that catches, then the result has 1 step and 3 steps of all; list, paging, jump and the end of the player use 3. For every episode with enemies the numbers are 1, 2, 3..., and the initial state plus the changes gives the state after every step.
- AC-7 [test]: Given the cases of `specs/0009-actor-vision/vision-cases.md` with an enemy as the target and as the one that looks, then the visible cells are those of the pictures. Two enemies that do not see each other get observations without the other, also when both see the hero. An observation that is read for the first time after several actors have moved is equal to one that was read at once.
- AC-8 [test]: Given hand-written maps, then the Chaser takes the calculated steps: to a visible hero around a block; to the last seen cell after the hero has gone behind a block, and further when it is visible from there; around another enemy; never on purpose into the exit; with radius 0 and 1 also after a block by an enemy that it does not see and that then leaves. Without a hero in sight and without a remembered place its actions are the random numbers of its own sequence, and only these steps use one.
- AC-9 [test]: Given the 26 cases of spec 0012, then GoRight plays them unchanged. Given hand-written maps with an enemy, then it takes the calculated steps: around the zone when there is another way; back when there is none, with a tie; past an enemy to an exit that it reaches in this turn; not when one step is missing; no try of an unknown cell in the zone; its old target again after the retreat. An enemy that has left its sight closes nothing.
- AC-10 [test]: Given the same setup and seed with each pair of brains, when it runs twice, also in parallel, then the steps are equal. Two enemies with one brain have their own memories.
- AC-11 [test]: Given hand-written observations, then the input of version 2 has exactly the expected numbers for the hero and for an enemy: an opponent visible, hidden for 2, 9, 10 and 11 turns, seen again elsewhere, its last cell seen empty; two mates; the first five groups equal version 1. The version 1 of the stored examples is unchanged. The input in training and in play is the same.
- AC-12 [test]: Given a stored model of version 1, then it plays the hero with and without enemies and is marked. A hero model for enemies, an enemy model for the hero, and another radius are 400.
- AC-13 [test]: Given scripted episodes, then the sums of the rewards are those of requirement 17: exit after 15 steps 0.975 for the hero and -1 minus its steps for each enemy; caught after 15 steps -1.025 for the hero, +1 and +1.2 minus their steps for two enemies, the bonus for the one that caught, also when the hero walked into it; the turn limit -1 for both sides, also with *stay*. The same with other, unequal numbers. A reward that comes in the turn of another actor belongs to the last decision of its owner. When the hero wins or is caught before an enemy has decided, this enemy has no decision, and the outcome counts.
- AC-14 [test]: Given the scripted trainer and each mode, then only the actors of the sides that learn, or of both in a joint training, are asked from it, the others are played by Host; every completed decision is reported exactly once and before the next episode of its game; episodes of several games end at different steps. A missing, second or unknown action ends the training as *trainer failed* and nothing of this message is played.
- AC-15 [test, trainer]: Given the real image and prepared messages, when a side learns, then the advantages and returns of its decisions are those calculated by hand per actor, over the cut of a rollout and the end of an episode. Cases: one message that completes several enemies' decisions and passes 8,192; both sides with enough in one message; the end of a stage with 256 and with 255 decisions. With `BothInTurns` and 2 learnings per phase the weights of the side that waits are unchanged, bit by bit, the sides change after 2 learnings, also over a stage, and pending decisions of the old side are dropped. With `BothAtOnce` both change, each only with its own decisions. Both models go on over the stages, also with unequal sizes of the input.
- AC-16 [test]: Given stages with a success just below, on and above 30%, then marks and early end follow it, for the hero by exits and for the enemies by catches. A stage that has reached it at half of its episodes plays all of them. A missed stage without enemies and one missed stage with them do not end the training, two missed ones with them do. A joint training plays all stages and marks them *finished*, also after a restart of Host. Below, a reached or missed stage without enemies, below: it ends. A training of three stages of enemies whose hero always wins before they act plays two whole stages, ends, has no model to choose, and the next one in the queue runs.
- AC-26 [test]: Given the mode `Hero` with enemies, then the form proposes the first stage without them, it can be removed, and the input has version 2 in all stages. Two stages of 10x10 one after another, without and with enemies, are accepted; a stage without enemies in another mode and a list without any stage with them are refused. For every mode the proposal, a start without a list and the untouched form give the same stages; with distance 50 on 150x100 there is no stage narrower than 51 with enemies.
- AC-17 [test]: Given a joint training, when a stage ends, then both models are saved together; given one is missing, sent twice or damaged, then the training is `Failed` with the pair of the stage before, and the queue goes on. After the end both can be chosen, each for its side, also both in one game with the same id: each side plays its own. `Cancel` is refused with the names while a series, a preset, or a waiting or running training uses one of them; a cancel and a start at the same time give one success. A side that has never learned cannot be chosen.
- AC-18 [test]: Given a series with enemies, then its figures count exits, *caught* and turn limits, the filter finds *caught*, and a recording and a ready map from one of its steps have the enemies; the caught step is refused as a start, the last one of a turn limit is accepted. Given stored recordings of version 1 and 2 and ready maps of version 1, then they are read as before, and with an `enemy` in them unreadable. Ready maps with an enemy in the only corridor and with one that is walled in are accepted; with 51 enemies, or two in one cell, refused. *Same conditions*, in every order: (Random, Random), (GoRight, Random) true; these and (Random, Chaser) false; two models of one side true, of both sides false; another setting of the enemies false.
- AC-19 [test]: Given a database of the version before with series, presets, recordings and trained models, when it is migrated, then all of it is unchanged and has 0 enemies; a stopped series runs on.
- AC-20 [test]: Given the map (bUnit), then the red cells are exactly the union of what the enemies see, the blue ones those of the hero, also after a step back and a jump into the middle of a turn; without enemies there are no red ones; radius -1 has no tint, a small map that is seen completely has. *Seen by an enemy* is right in all these cases. The switches take away only their own area. The trail has only steps of one actor. The journal shows and filters the steps with their numbers, also on a page without a step of the hero, and the end names the enemy.
- AC-21 [test]: Given the forms (bUnit), then the fields of requirement 27 appear and are sent as chosen; an opponent list has only models of its side; with a map from JSON and from a recording the number is shown and not sent, and a model locks its radius; a preset and a saved live run keep both sides.
- AC-22 [one-off]: Given a recorded episode with 50 enemies on 150x100, when 100 steps from its end are asked for, then the answer takes less than 1 second.
- AC-23 [one-off]: Given the real trainer on 10x10 with one enemy, when each of the four modes has run, then each side that should learn has learned at least twice, with `BothInTurns` over a change of the sides, and every model can be chosen and plays. How well it plays is not judged: the user compares modes and rewards in the product (user decision).
- AC-24 [one-off]: Given the solution, when it is built and `engineering/check-references.ps1` runs, then there are 0 warnings, 0 errors, no violations and no pending model changes.
- AC-25 [manual]: Given a live run with 3 enemies, when the user watches it, then the two areas, their overlap and the actors can be told apart, and it is clear whether the hero is seen.

## Constraints and assumptions
- Constraints: the boundaries of ADR 0002 and 0006. No new packages. An observation does not copy the grid.
- Trial build (only for architecture changes, see `stages/spec.md`): not needed, no new project, package or service.
- Found in the code: `World` and `Episode` know one actor; `DecisionSetup` has one radius, speed and model for all; `VisibleObject` has no id; `TrainedModelLoader` accepts one version of the input; the trainer collects with `collect_rollouts` of the library, which needs one action per game and step, so with enemies the rollout is filled by our own code.
- Verified 2026-12-25 with a throwaway program in the image of the trainer: PPO of the library, a small game in Python with these rules, 10x10, 20% blocks, vision without hiding, speeds 3 and 2, 200 turns, 8 games, 8,192 decisions per rollout; one seed unless said otherwise, the results are of 1,000 new episodes. The numbers show what works, not what the product will reach.
  - All four modes run with two PPO models of the library in one process, each filled by our own code with the decisions of its side. 6,000 episodes took 1 to 3 minutes for both sides, without the messages to Host.

    | Training | Result |
    |---|---|
    | for comparison: a hero that walks the shortest way and ignores enemies, against the Chaser | 50% exits |
    | hero against Random, 6,000 episodes | 95% exits |
    | hero against the Chaser from nothing, 15,000 episodes | 0% exits, not better with time; it survived about four times longer (from about 16 to 72 decisions per episode) |
    | hero, 3,000 episodes without enemies, then 6,000 against the Chaser, two seeds | 38% and 41% exits, still rising |
    | enemy against the shortest-way hero, 6,000 / 20,000 / 40,000 episodes | 11% / 31% / 55% catches |
    | both in turns, 6,000 episodes | 59% exits against each other; hero against the Chaser 17% |
    | both at once, 6,000 episodes | 66% exits against each other; hero against the Chaser 29% |
    | both at once, 2 enemies, 6,000 episodes | 34% exits against each other; enemies against the shortest-way hero 54% catches |
  - A greater reward for the exit does not help a hero that has learned without enemies first (3,000 and 6,000 episodes, seeds 1 and 2): 38% and 41% exits with the reward 1, 36% and 43% with 3, 27% and 28% with 10. From nothing, 6,000 episodes, one seed: 0% with 1, 5% with 3, 9% with 10. So the default stays 1.
  - A rollout of 2,048 instead of 8,192 decisions gave the enemy almost the same result after 40,000 episodes (57%).
- Assumptions, not measured: the defaults speed 2 and distance 5 of the enemies, 10 turns of freshness, 3 rollouts per phase, the threshold 30%. All but the freshness are settings.
- Feasibility checks for the plan stage (a failed check is a blocker: the spec goes back to the user):
  - F2: a short exchange between Host and the trainer with both sides, unequal sizes of the input, an actor that gets its last reward out of turn, and one learning per side. Before part (b).
  - F1: the engine can be driven from outside for several games when the actor that decides changes from step to step, without a second episode loop.

## Open questions
- None.
