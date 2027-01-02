# Glossary

Living document. Use these terms in specs, plans, code and reviews. When a spec introduces a new term, the Architect adds it here in the same change.

| Term | Meaning | Not to be confused with |
|---|---|---|
| Grid object | Anything placed on the grid: block, exit, actor. Has an id, a position and the characteristics of its kind. | |
| Block | A grid object that is neither transparent nor passable. | |
| Exit | The grid object that the actor has to reach; entering its cell ends the episode with success. | |
| Transparent | Characteristic of a grid object: it can be seen through. | Passable |
| Passable | Characteristic of a grid object: another object can enter its cell. | Transparent |
| Coordinates | Zero-based cell position. X grows from left to right, Y from bottom to top; (0, 0) is the bottom left cell. The same everywhere; only the code that draws the grid flips Y. | Screen coordinates (Y grows down) |
| State | The grid size and all grid objects at one moment. No counters, seed, speed or brain. | The state of a series |
| Actor | A body in the world (hero, enemy). Only executes actions; does not decide. | "Agent" is not used for in-world entities. |
| Hero | The actor that looks for the exit. Without enemies it is the only actor. | Enemy |
| Enemy | An actor that catches the hero by being in the same cell. | |
| Side | Hero or enemies. A brain and a trained model belong to one side. | |
| Caught | The end of an episode in which the hero and an enemy are in the same cell: a loss. | |
| DecisionMaker ("brain") | Chooses the next action for an actor: Random, GoRight (goes right, around blocks, to the exit when it has seen it), A*, Scripted, a trained model. | "Policy" is not used for this in .NET code. |
| Observation | What an actor knows before a step: its position, the steps left, its previous result, the grid size and the visible cells; input to a DecisionMaker. | |
| Setting of the enemies | A way and a value, from which the number of enemies on a map is calculated (`EnemyAmount`), rounded to the nearest whole number and at least 1 when the value is above 0. *Fixed number*: the value, on every map. *% of cells*: this percent of all cells. *Per 10x10, by area*: the value for every 100 cells, the same numbers as *% of cells*. *Per 10x10, by side*: the value on 10x10; twice the width and height gives twice as many. | The number of enemies of a stage, which can be typed |
| Typed number of enemies | The number that the user has given one stage of a training, 1 to 50. It counts instead of the calculated one and stays when the setting of the enemies or the size changes. | Setting of the enemies, from which the number of every other stage follows |
| Room for the enemies | The most enemies that can be asked for on a generated map: calculated from its size, the smallest distance to the hero and the block share, and never more than 50. New work with more is refused. No promise: the blocks of a single map can leave less room, and then it gets fewer enemies; a training counts such games (*fewer enemies*). | The number of enemies |
| Vision radius | How far an actor sees, in cells; a setting of the episode. -1: the whole map, also behind blocks; 0: only its own cell. | |
| Ability | Something that an actor can use or not at every step, when it is switched on for its side: running, shouting. | Characteristic: a value that always applies, such as speed, vision or stamina |
| Running | Ability: a move that uses one half-step instead of two, so an actor makes up to twice as many steps in the rest of its turn. Costs stamina. | Speed |
| Half-step | The unit in which a turn is counted: a turn has 2 x speed of them. | Step |
| Stamina, stock | What running, and a shout with a price, use up. Comes back in turns without running. An actor has a stock only when something can use it. | |
| Exhausted | An actor that begins its turn with a stock of 0. It stands for the whole turn; its one *automatic* step has no decision. | *Stay*, which a brain chooses |
| Shout | Ability of an enemy: every other actor within its radius, which blocks make smaller, hears from which of the eight directions it comes. | |
| Vision angle | How wide an actor sees around the direction of its last move: 90, 180 or 360 degrees. | Vision radius |
| Decision, applied step | What the brain chose, and what happened. They differ when a choice was not possible. | |
| Visible cell | A cell that an actor sees: within its vision radius and not hidden behind an object that is not transparent. | Explored cell |
| Explored cell | A cell that the hero has seen in the episode up to the shown step. Only for the viewer. | Visible cell; the memory of a brain |
| Freshness | How long ago an actor was last seen in a cell, as a number for a model: 1 now, 0 after 10 turns. | |
| Chaser | The simple brain of an enemy: goes to the hero, or to where it saw the hero last, otherwise at random. | |
| Closed zone | For GoRight: the cells within 2 of a visible enemy, which it avoids. | |
| Open cell | For the GoRight brain: a free cell that it remembers and can reach, with at least one unknown neighbour. The brain goes to the rightmost one until it has seen the exit. | Visible cell |
| Action | What an actor does at a step: one of eight moves (up, down, left, right and the four diagonals up-left, up-right, down-left, down-right) or stay; output of a DecisionMaker. In code `ActorAction`, because `System.Action` is imported everywhere. | |
| Episode | One run of the world from start to an end condition. | |
| Series | N episodes run with the same settings, for statistics; each episode has its own seed, and its own generated map unless the series has a ready map. Waits in a queue, one runs at a time. After a restart it is `Interrupted` until the user resumes it; then only the unfinished episodes are run. | Training |
| Series states | `Queued`, `Running`, `Stopped` (by the user), `Interrupted` (Host or the database went down), `Completed`, `Failed` (because of errors). | State (of the world) |
| Stop, stop all | The user stops one series, or the running, interrupted and all queued ones; saved results are kept, and a stopped series can be resumed. Of a live run (*Stop simulation*): Host ends the episode, and its steps stay in memory to be watched. Of an experiment: deletes its variants that wait or run and keeps those that have ended. | Cancel |
| Resume | The user puts a stopped or interrupted series back into the queue; only episodes without a saved result are run. | |
| Cancel | The user deletes a series with all its results and recordings from the database, in any state. Of a live run: Host ends it, if it still plays, and forgets it; a series saved from it stays. Of a training: deletes it with all its data and its models. Of an experiment (*Delete experiment*): the same for all its trainings. | Stop |
| Series seed | The value from which, with the episode number, the seed of every episode of a series is derived. | Seed (of an episode) |
| Episode number | The position of an episode in its series, from 1. | |
| Failed episode | An episode ended by an exception; it has no result. | A lost episode (turn limit reached or caught), which is a valid result |
| Shortest path | The smallest number of steps from the actor to the exit on the initial map of an episode; turns do not matter. | The best result of a series |
| Figures | What Statistics calculates from the saved results of a series: success rate, losses by reason, steps, turns, share of blocked steps, how often the hero walked into an enemy, how often enemies were in each other's way, path compared with the shortest. | Progress of a series |
| Blocked step | A step of an actor into a block or over the edge: it stays in its cell and the episode goes on. As a figure only of the hero: its blocked steps / all its steps. | A step of the hero into an enemy: a move, which ends the episode. The result *blocked* of a step, which an enemy also gets when another enemy or the exit stops it |
| Hit into a wall | A blocked step, as what a side that learns pays for: each hit has the same price, which belongs to the reward of the decision that made it. Walls are the blocks and the edge, whether the actor could see them or not. | The penalty for the steps, which is for all steps of the longest episode together; a step of an enemy into another enemy or the exit, which costs nothing extra |
| Walked into an enemy | The hero entered the cell of an enemy that was in its view before this step. As a figure: such episodes / all caught ones. | Caught in another way: by a step of an enemy, or by an enemy that the hero did not see |
| In each other's way | A step of an enemy that another enemy blocked. As a figure: such steps / all steps of the enemies. | A step of an enemy into a block, over the edge or into the exit, which is not counted |
| Same conditions | Series that differ at most in the brains of one side: equal episode settings (also the vision radius and those of the enemies), number of episodes and maps, and either all brains of the hero or all brains of the enemies are the same. A model is a part of its brain. | |
| Recording | The initial state and all steps of one episode, saved to be viewed step by step without a brain. With the move probabilities when the series was set to record them. | The result of an episode, which is always saved |
| Recording filter | The conditions, given at the start of a series, under which its episodes are recorded. | |
| Ready map | A state given at the start of a series, from a step of a recording or as JSON; all its episodes start from it. | A generated map |
| Live run | One episode that Host plays in its memory while the user watches it in the UI. Not a series: no queue, nothing in the database unless it is saved; at most one at a time. | Series of one episode; recording |
| Preset | A named set of episode settings of a generated map, stored in the database, that fills a form. | The limits and defaults of the settings, which are in code |
| Journal | The list of the steps of an episode in words, next to the map in the UI: those of the chosen actor or of all. | The log of Host |
| Chosen actor | The actor that the user has chosen in the player, in the list or by a click on the map; the hero at first. It is marked on the map, the journal has only its steps, and a panel shows the move probabilities of its next step. With *All* no actor is chosen. | The actor whose step is shown |
| Move probabilities | How likely each of the nine actions was for a trained model at one step, in whole percents, each rounded for itself, so their sum can differ from 100. The action was drawn from the exact numbers. A live run always has them, a recording when it was set; other brains have none. | Randomness, one number for a whole learning |
| Executions | The page of the UI with all series, their states and commands. It shows either the *series runs* or the *live runs* (series made by saving a live run). | |
| Training | A model, or one of each side, learns by playing episodes, in stages. Waits in the same queue as the series. `Queued`, `Running`, `Completed`, `Failed`; never resumed: an interrupted one becomes `Failed`. The user can only cancel it. | Series |
| Stage | A row in the list of a training: one map size from 2x1 to 150x100, with its own number of episodes and turn limit, and perhaps a typed number of enemies. Sizes can repeat. The model goes on from stage to stage. | |
| Largest stage | The stage with the most cells, the first of several; it gives a training or an experiment its default name. | The last stage |
| Joint training | A training in which the hero and the enemies both learn, in turns or at once; it makes two models. | |
| Experiment | 2 to 10 trainings, started together under one name, that differ only in the settings chosen to vary. Each is an ordinary training; they are compared in one table. It is deleted with its last training. | Series; *same conditions* |
| Variant | One training of an experiment, with its number from 1 and its own values of the settings that vary. The number stays when the training is renamed or another variant is deleted. | Stage |
| Phase | In a joint training in turns: the time in which one side learns and the other only plays. | Stage |
| Rollout | The decisions of one side that the trainer has collected since its last learning. The model learns from it once, then it is dropped. | Journal; recording |
| Point | What has happened in a training since the point before: ended episodes by outcome, rewards, figures of the algorithm. Made after a learning and at the end of a stage, at most about 100 per stage; the charts are drawn from them. | A step; a rollout |
| Randomness | How evenly a model that learns chooses among the nine actions: 100% all equally likely, 0% always one certain action. From the entropy of the policy. | The random number generator of the episodes |
| Prediction | How much of the variance of the rewards to come a model that learns explains with its own estimate: 100% all, 0% nothing, below 0 worse than nothing. | Success |
| Found exits, catches | The share of episodes that reached the exit, or in which the hero was caught, among the last 1,000 ended ones of a stage. When one side learns, its share is the success of the stage: it has *reached* the threshold when the share is not below it. | Success rate (of all episodes of a series) |
| Trained model | The result of a training, saved in the database under a name; a brain that can be chosen for live runs, series and presets. Host runs it itself, without the trainer. | Trainer |
| Trainer | The Python program in a container in which a model learns. Host plays the games and calls it. | Trained model |
| EpisodeSetup | Parameters of an episode, including which brain each actor uses and the seed. Decision gets only the seed and for every actor its id, side, speed, vision radius, brain and loaded model, if there is one (in code `DecisionSetup`), never the map. | |
| Seed | The value that initializes the episode RNG; with it an episode can be replayed. | |
| Step | One tick: observations -> decisions -> actions applied to the world. An actor moves at most one cell in a step. | Turn |
| Turn | Up to *speed* steps of an actor; *stay* ends it early. The length of an episode is limited in turns. | Step |
| Command | An application use case that changes state: handler -> aggregate -> save. Returns nothing or the id it created (ADR 0004). | An actor's Action; an event |
| Query | An application use case that only reads: handler -> read port -> DTO, never through the domain (ADR 0004). | |
| Read port | The interface a query reads through; declared in the query's folder in `Application/`, implemented in `Infrastructure/` with `AsNoTracking` projections or views. | Aggregate repository |
| Bounded context | A backend module with its own model and onion (Simulation, Decision, Statistics). | |
