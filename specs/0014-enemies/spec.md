---
id: 0014-enemies       # <feature>: folder name; dependencies live only in specs/queue.md
status: draft          # draft | approved
approved:              # date, set by the architect only after the user's explicit approval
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

   Turns x (speed of the hero + enemies x speed of the enemies) is at most 100,000, the longest episode that exists today; so recordings do not get larger than before.
3. **Placing.** After the blocks, with the same random sequence of the map; without enemies nothing is drawn. So a seed gives the same hero, exit and blocks with any number of enemies, and the first enemies are the same when there are more of them.
   - Candidates are the free cells without the hero and the exit whose distance to the hero, max(|dx|, |dy|), is at least the setting, and from which an enemy can walk to the hero (eight directions, around blocks and the exit). They are taken in the order of their index, shuffled like the cells of the blocks, and the first ones get the enemies.
   - With fewer candidates there are fewer enemies, also none. This is not an error.
   - Ids go on after the last block. The *number* of an enemy (1, 2, 3...) is its place in the order of the ids.
4. **Order.** In every turn the hero makes all its steps, then every enemy all of its own, in the order of the ids. A turn of an actor is as before: up to *speed* steps, a new observation before each, *stay* ends it. The hero stands still while enemies move, and the other way round. The turn limit ends the episode after the last enemy of the last turn.
5. **Moves of an enemy.** Blocks, the edge, the cell of the exit and the cell of another enemy cannot be entered (*blocked*). The cell of the hero can.
6. **Caught.** When the hero and an enemy are in the same cell, whoever entered it, the episode ends at once with the new outcome *caught* (failure). The exit has no enemy in it, so a hero that reaches it always wins.
7. **Counting.** Steps, blocked steps and turns of the result, all figures and the recording filter mean the steps of the hero, so they can be compared with episodes without enemies. The numbers of the steps in a recording, a live run and the player go on over all actors. The shortest path ignores enemies.
8. **Observation.** As in spec 0009, from the actor's own cell and radius. Hero and enemies do not hide anything. A visible hero or enemy has its id. An actor knows of the others only what it sees itself.

### Brains
9. **Session.** The setup of the decision session has id, side (hero or enemy), speed, vision radius, brain and model per actor. The brain of a side can be: hero `Random`, `GoRight`, `TrainedModel`; enemy `Random`, `Chaser`, `TrainedModel`. Another combination is refused (400).
10. **Chaser.** It remembers the cells it has seen like GoRight (spec 0012, requirement 2), but takes unknown cells as free. Closed are remembered blocks, the exit when it was seen, and cells in which it sees another enemy now. The first rule that applies:
    1. It sees the hero: go the shortest way to its cell.
    2. It remembers where it last saw the hero: go the shortest way there. When it stands there, or no way exists, it forgets the place.
    3. Otherwise one of the nine actions with equal probability, drawn like the brain Random.

    Rule 1 without a way also goes on with rule 3. Of several first steps of a shortest way it takes the first of the order in spec 0012, requirement 4. When its move was blocked by the edge or by something that it had not seen, the next observation shows it.
11. **GoRight and enemies.** Without a visible enemy it plays exactly as in spec 0012. A cell in which it sees an enemy is free in its memory, never a block (today it would stay a block until the cell is seen again). While it sees enemies, the *closed zone* is every cell at distance max(|dx|, |dy|) <= 2 of one of them. It is made anew from every observation, so it ends when the enemy is not visible any more. The first rule that applies:
    1. The exit has been seen, and a way through remembered free cells, only the cells of visible enemies closed, has at most as many moves as steps are left in this turn: go to it. No enemy moves before the hero is there.
    2. The hero is outside the closed zone: the rules of spec 0012, with the cells of the zone closed for ways and targets.
    3. The hero is inside the zone, or rule 2 finds neither a way to the exit nor an open cell: *retreat*. Of its own cell and the free remembered neighbours without an enemy take the one whose nearest visible enemy is farthest, counted in moves through remembered free cells (no way: farthest of all). Its own cell wins a tie, then the order of spec 0012, requirement 4. Its own cell means *stay*.

    Accepted: with an enemy in the only passage it can go to and fro until the turn limit; an enemy faster than 2 can reach it.

### Models
12. **Side of a model.** A model is of the side that it learned for and can be chosen only for this side. Speed, number of enemies and map are free; the radius is that of the model, as in spec 0013, requirement 15.
13. **Input, version 2.** As version 1 (spec 0013, requirement 7), with two more groups of cells after *visited* and before the six other numbers. With radius 5 it has 853 numbers.
    - *Opponent*: for the hero an enemy, for an enemy the hero. *Mate*: for an enemy another enemy; for the hero always 0.
    - The value of a cell is the *freshness* of what was last seen there: 1 - (turns since then) / 10, not below 0; so it is 1 in the turn of the sighting and 0.8 two turns later. Turns are those of the observing actor.
    - For every other actor only the last sighting counts. It is dropped when its cell is visible and the actor is not in it. With several in one cell of the group the greatest value counts.
    - Everything else is the same for both sides: an enemy also sees the exit, and its own speed divides its steps left.
14. **Version 1 stays.** A training without enemies makes a model of version 1, exactly as before. Models of version 1 can still be loaded and play the hero, also with enemies, but do not see them. The lists of models and the page of the training mark them with *does not see enemies*.

### Training
15. **Who learns.** A new setting of a training:

    | Value | Learns | The other side |
    |---|---|---|
    | `Hero` (default) | the hero | plays with a chosen brain or saved model; no enemies are possible too |
    | `Enemies` | the enemies | the same; at least one enemy |
    | `BothInTurns` | one side at a time; the other plays its latest model and does not change | - |
    | `BothAtOnce` | both, in the same games | - |

    - With `BothInTurns` the hero begins. The sides change after a number of rollouts (setting, default 3, 1 to 100). The phases go on over the stages.
    - All enemies share one model. Each has its own memory, and every enemy's decisions are learned from.
    - The brain of a side that does not learn is played by Host, the actions of a learning side and, in a joint training, of both sides come from the trainer.
16. **Settings.** The training also has the five settings of requirement 2 (the radius of learning enemies is 1 to 10). The brain of the enemies is given only when they do not learn, the brain of the hero (default `GoRight`) only when it does not learn. Turns x speed is at most 20,000 for each side that learns.
17. **Reward.** For each learning actor; what happens between two of its decisions belongs to the earlier one. Limits as in spec 0013, requirement 2, the bonus 0 to 100.

    | Event | Hero | Enemy |
    |---|---|---|
    | The hero reaches the exit | +1 | -1 |
    | The hero is caught | -1 | +1 for every enemy, and a bonus of +0.2 for the one in the same cell |
    | Steps of a whole episode, in sum | -1 | -1 |

    - The sum for the steps is spread as in spec 0013, requirement 4, for an enemy over maximum turns x speed of the enemies.
    - Example, 10x10, hero with speed 3 and 200 turns: exit after 15 steps 0.975; caught after 15 steps -1.025; neither -1. Without the -1 for being caught, being caught early would cost less than searching to the end, and the hero would learn to give up.
18. **Rollout.** A training without enemies keeps the rollouts and games of spec 0013. With enemies every stage has 8 games, and a rollout is full with 8,192 decisions of the learning side, those of all enemies together. A decision whose reward is not complete yet goes into the next one.
    - `BothAtOnce`: each side has its own rollout and learns when it is full; all games wait meanwhile.
    - `BothInTurns`: what the side that does not learn has decided is not kept.
19. **Stages.** Maps, seeds of the episodes and the end of a stage as in spec 0013. A stage always plays all its episodes, also when the threshold is reached earlier (user decision).
    - *Success* of a side is the share of its wins in the last 1,000 episodes: exits for the hero, catches for the enemies. The page shows exits, catches and turn limits.
    - *Stage without enemies*: in the mode `Hero` with enemies there is a first stage 10x10 without them, with its own number of episodes (default 3,000) and the threshold 80%; the model still gets the input of version 2. It is optional: a switch in the form, on by default. Reason: a hero that started against the Chaser from nothing learned to run away longer, but not to reach the exit (measured, see below).
    - Default episodes per stage: 10,000 as before, in the mode `Enemies` 30,000, because their episodes are short and give few decisions.
    - Threshold: default 80% without enemies, 30% with them (user decision), for the side that learns. The training ends early after two stages one after another below it, as before.
    - A joint training has no threshold and plays all its stages, because one side wins only at the cost of the other.
    - A joint stage ends with the first learning of any side after its number of episodes; what the other side has collected is dropped.
20. **Result.** A joint training makes two models, one per side, saved together after every stage. The reference to a model stays the id of the training; the side follows from where it is used. *Cancel* deletes both and is refused while one of them is in use.
    - Default names: `PPO hero 30x30 b20 r5 e2 #3`, `PPO enemies ...`, `PPO both ...` (`e2`: two enemies); without enemies as before. The mode, the opponent with the name of its model, and all rewards are saved with the training and shown on its page.
    - A model that plays as the opponent of a `Queued` or `Running` training is in use.
21. **Trainer.** The contract is changed so that Host asks for the actions of the actors that decide now, each with its side and place (game, actor), and gives for each the reward since its last decision and whether its episode has ended. Host and the trainer are updated together; there is no compatibility with the old contract. The learning parameters are those of spec 0013 for both sides, each with its own weights and optimizer.

### Data, API, UI
22. **Data.** One migration. Existing series, presets, trainings and models get 0 enemies, the side hero and the mode `Hero`; nothing else of them changes. The format of recordings and ready maps gets version 2 with the kind `enemy`; version 1 is still read. A ready map has 0 to 50 enemies, none in the cell of the hero or the exit. With a ready map the number of enemies and the distance are not given (400), as width and height today; speed, radius and brain apply.
23. **API.** The settings of requirements 2, 15, 16 and 17 in the existing requests and answers, in a part `enemies`; `GET /api/options` with their limits, defaults and the brains of each side; `GET /api/models` with the side and whether the model sees enemies. A step has the id of its actor, as today. Map and steps of the player also have the cells that at least one enemy sees.
24. **Statistics.** *Caught* is a reason of a loss of its own; the success rate is calculated as before. *Same conditions*: the settings of the enemies are part of the conditions, and the series may differ in the brain of one side only, not of both. The recording filter gets the outcome *caught*.
25. **Map.** An enemy is a red actor with its number. Both areas of vision are always drawn (user decision): the light red one of all enemies together, over it the light blue one of the hero, so that the colours mix where they overlap. A hero in a red cell is seen by at least one enemy. A switch for each, both on at first; a side that sees the whole map has no tint. The areas are those after the shown step.
26. **Player.** The journal has the steps of all actors, those of an enemy with its number, and a filter *Only the hero*. The end says *caught by enemy 2*. A step forward or back is one step of one actor.
27. **Forms.** Run, Start series and New training have a block *Enemies*: the number, and only when it is not 0 the other fields. New training has *Who learns*, the fields that belong to it, and the rewards of the sides that learn.
28. **Logging and docs.** The messages of an episode name the enemies' settings and the acting actor. Glossary: hero, enemy, side, Chaser, caught, closed zone, freshness, joint training, phase. `overview.md`, ADR 0006 (two learners, the new contract), the rules of `.claude/rules/` that change.

### Order of the work
29. The plan has these parts in this order, each complete with its tests and usable in the UI, so that work that has to stop leaves something to test (user wish): (a) rules, Random, Chaser, GoRight, live runs, series, statistics; (b) training of one side; (c) `BothInTurns`; (d) `BothAtOnce`.

## Acceptance criteria
"Scripted": a decision service of the test that plays given actions per actor. The scripted trainer is that of spec 0013.

- AC-1 [test]: Given 0 enemies, when the stored reference episodes of specs 0011 and 0012 and the maps of the seeds 1 to 1,000 are made, then they are unchanged. Given the same seeds with 1, 3 and 50 enemies, then hero, exit and blocks are the same, and the first enemies are the same in all three.
- AC-2 [test]: Given maps from 2x1 to 100x100, block shares 0, 20 and 50 and the distances 1, 5 and 100, then every enemy is in a cell of its own that keeps the distance and, by an independent search, has a way to the hero that does not use the exit. There are fewer enemies than set only when there is no candidate left.
- AC-3 [test]: Given each new setting just outside its limits, a brain of the wrong side, a sum of steps of 100,001, or a ready map together with a number of enemies, then the answer is 400 with the field and nothing is started. Each limit value is accepted.
- AC-4 [test]: Given a hero with speed 3, two enemies with speed 2 and scripted actions with a *stay* of each, then the actors act in the order hero, enemy 1, enemy 2 in every turn, each with its own steps left and previous result; the turn limit ends the episode after enemy 2.
- AC-5 [test]: Given scripted actions, when an enemy moves into a block, the edge, the exit or another enemy, then the step is *blocked*. When an enemy enters the cell of the hero, or the hero that of an enemy, also in the middle of a turn, then the episode ends with *caught* and nobody acts after it. When the hero enters the exit next to an enemy, it has won.
- AC-6 [test]: Given an episode with enemies, then steps, blocked steps and turns of the result are those of the hero, the numbers of all steps are 1, 2, 3..., and the initial state plus the changes gives the state after every step.
- AC-7 [test]: Given the cases of `specs/0009-actor-vision/vision-cases.md` with an enemy as the target and as the one that looks, then the visible cells are those of the pictures. Two enemies that do not see each other get observations without the other, also when both see the hero.
- AC-8 [test]: Given hand-written maps, then the Chaser takes the calculated steps: to a visible hero around a block; to the last seen cell after the hero has gone behind a block, and further when it is visible from there; random after an empty last cell; around another enemy; never through the exit. Given no hero in sight, then its actions are the random numbers of its own sequence.
- AC-9 [test]: Given the 26 cases of spec 0012, then GoRight plays them unchanged. Given hand-written maps with an enemy, then it takes the calculated steps: around the zone when there is another way; back when there is none; past an enemy to an exit that it reaches in this turn; not when one step is missing. An enemy that has left its sight closes nothing.
- AC-10 [test]: Given the same setup and seed with each pair of brains, when it runs twice, also in parallel, then the steps are equal. Two enemies with one brain have their own memories.
- AC-11 [test]: Given hand-written observations, then the input of version 2 has exactly the expected numbers for the hero and for an enemy: an opponent visible, hidden for 2, 9, 10 and 11 turns, seen again elsewhere, its last cell seen empty; two mates; the first five groups equal version 1. The version 1 of the stored examples is unchanged. The input in training and in play is the same.
- AC-12 [test]: Given a stored model of version 1, then it plays the hero with and without enemies and is marked. A hero model for enemies, an enemy model for the hero, and another radius are 400.
- AC-13 [test]: Given scripted episodes, then the sums of the rewards are those of requirement 17: exit after 15 steps 0.975 for the hero and -1 minus its steps for each enemy; caught after 15 steps -1.025 for the hero, +1 and +1.2 minus their steps for two enemies, the bonus for the one that caught, also when the hero walked into it; the turn limit -1 for both sides. A reward that comes in the turn of another actor belongs to the last decision of its owner.
- AC-14 [test]: Given the scripted trainer and each mode, then only the actors of the sides that learn, or of both in a joint training, are asked from it, the others are played by Host; every reward and end is at the right place; episodes of several games end at different steps.
- AC-15 [test, trainer]: Given the real image and prepared messages, when a side learns, then the advantages and returns of its decisions are those calculated by hand per actor over the borders of rollouts and episodes. With `BothInTurns` and 2 rollouts per phase the weights of the side that waits are unchanged, bit by bit, and the sides change after 2 rollouts, also over a stage. With `BothAtOnce` both change, each only with its own decisions. Both models go on over the stages.
- AC-16 [test]: Given stages with a success just below, on and above 30%, then marks and early end follow it, for the hero by exits and for the enemies by catches. A stage that has reached it at half of its episodes plays all of them. A joint training plays all stages.
- AC-26 [test]: Given the mode `Hero` with enemies, then the first stage has none, the next ones have them, the input has version 2 in all; with the switch off, without enemies and in the other modes this stage does not exist.
- AC-17 [test]: Given a joint training, when a stage ends, then both models are saved together or none; both can be chosen, each for its side, and `Cancel` is refused with the names while a series, a preset or a waiting training uses one of them.
- AC-18 [test]: Given a series with enemies, then its figures count *caught*, a recording and a ready map from one of its steps have the enemies, and the recording filter finds *caught*. A version 1 recording and ready map are read as before. *Same conditions* is true when only the brain of the hero or only that of the enemies differs, false when both or another setting of the enemies differ.
- AC-19 [test]: Given a database of the version before with series, presets, recordings and trained models, when it is migrated, then all of it is unchanged and has 0 enemies; a stopped series runs on.
- AC-20 [test]: Given the map (bUnit), then the red cells are exactly the union of what the enemies see, the blue ones those of the hero, also after a step back and a jump; the switches take away only their own area. The journal shows and filters the steps, and the end names the enemy.
- AC-21 [test]: Given the forms (bUnit), then the fields of requirement 27 appear and are sent as chosen; an opponent list has only models of its side.
- AC-22 [one-off]: Given the default settings with 1 and 3 enemies, then the report has the share of exits, catches and turn limits of 10,000 episodes for GoRight and Random against Random and Chaser enemies. There is no limit.
- AC-23 [one-off]: Given the real trainer on 10x10 with one enemy, when each of the four modes has run, then every model can be chosen, and the report has, for information, the time and the results of a series of 1,000 episodes of each hero model against the Chaser and of each enemy model against GoRight. There is no limit (as in spec 0013).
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
  - F1: the engine can be driven from outside for several games when the actor that decides changes from step to step, without a second episode loop.

## Open questions
- None.
