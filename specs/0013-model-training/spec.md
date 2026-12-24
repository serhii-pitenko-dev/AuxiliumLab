---
id: 0013-model-training    # <feature>: folder name; dependencies live only in specs/queue.md
status: draft          # draft | approved
approved:              # date, set by the architect only after the user's explicit approval
---
# Training of the first model

## Problem
All brains so far are algorithms written by hand. The user wants a model that learns by itself to find the exit, wants to start and follow its training in the UI, and then wants to use the model in live runs and series like any other brain.

## Scope
- In scope:
  - A training: one model learns with PPO, in stages on growing maps, played by our engine.
  - The trainer: a Python program in a container, called by Host through gRPC.
  - What the model gets as input: everything the actor sees and what it has seen before.
  - One queue for series and trainings.
  - Trained models as brains in live runs, series and presets.
  - UI and API: start a training with its settings, follow it, rename and delete it.
- Out of scope (user decisions of 2026-12-24 unless said otherwise):
  - A requirement on how good a model has to be. The user judges it with series.
  - A hint in the reward, for example for moving right.
  - Resuming a training; training a finished model further; several trainings at the same time.
  - The parameters of PPO in the UI; other algorithms and recurrent networks; training on a GPU; watching the episodes of a training; charts (proposed by the architect).
  - Rewards for enemies and other later parameters. They get their rows in the same calculation when they come.

## Requirements

### Training
1. **What a training is.** The model starts with random weights and plays episodes on generated maps. Host plays the games, the model in the trainer chooses every action. The course:
   1. *Play*: a number of games run at the same time. Each step the trainer gets the input of every game and answers with one action for each. The weights do not change. The trainer collects every step: input, action, reward, end of the episode. What it has collected since the last learning is a *rollout*.
   2. *Learn*: when the rollout has its size (requirement 5), the games wait, the trainer changes the weights with it and drops it. Then *play* goes on with the same games.

   When an episode ends, Host starts the next one in its place at once, on a new map.
2. **Settings.** All values are only defaults that the user can change before the start; nothing changes afterwards.

   | Setting | Default | Limits |
   |---|---|---|
   | Largest map (side of a square) | 30 | 10 to 100, in steps of 10 |
   | Block share, % | 20 | as in spec 0004 |
   | Actor speed | 3 | as in spec 0004 |
   | Vision radius | 5 | 1 to 10 |
   | Reward for the exit | 1 | 0.1 to 100, at most 2 decimals |
   | Penalty for a whole episode without the exit | -1 | -100 to 0, at most 2 decimals |
   | Threshold of a stage, % of found exits | 80 | 1 to 100, whole |
   | Seed | a random one | any 64-bit signed integer |
   | Per stage: episodes | 10,000 | 100 to 1,000,000 |
   | Per stage: maximum turns | 20 x side of the map | 1 to 10,000; turns x speed at most 20,000 |

   The radius has no -1 and no 0 here: the input has one size, and it grows with the square of the radius.
3. **Stages.** One stage for every side 10, 20, 30... up to the largest map, in this order, all with one model: the weights go on from stage to stage.
   - A stage ends after the rollout during which its number of episodes is reached, and after the learning from it. So it can have more episodes than its number.
   - *Found exits* of a stage: the share of episodes with *exit reached* among its last 1,000 ones (all of them when it has fewer). The stage has *reached* the threshold when this share is not below it, otherwise it has *not reached* it.
   - A stage that has not reached the threshold does not hold the training up: the next one starts all the same. After **two such stages one after another** the training ends (user decision). A stage that reaches the threshold sets the count back.
4. **Reward.** Calculated by Host, in one place.
   - The step that reaches the exit gets the reward for the exit.
   - Every step gets the penalty, divided by the longest possible episode of its stage (maximum turns x speed), for each step of the turn that it uses up. A move uses one, a *stay* all that are left in the turn.
   - So an episode without the exit always sums up to exactly the penalty of the settings, on every map size and also when the actor only stays. Without the rule for *stay* a model that only stands still would pay a third of it at speed 3, and could learn to do so.
   - A blocked step costs the same as any other. The end by the turn limit is an ordinary end of the episode: nothing is expected after it.

   Example with the defaults, 10x10, 600 steps at most: exit after 15 steps 0.975, after 300 steps 0.5, no exit -1.
5. **Size of a rollout and number of games.** Host calculates both for every stage before it starts, and the UI shows them:
   - steps per game = 3 x the longest possible episode, but at least 2,048. So a rollout always has at least two whole episodes of every game;
   - number of games = 16,384 / steps per game, rounded down, at least 1 and at most 8.

   | Side, with the defaults | Longest episode | Steps per game | Games |
   |---|---|---|---|
   | 10 | 600 | 2,048 | 8 |
   | 20 | 1,200 | 3,600 | 4 |
   | 30 | 1,800 | 5,400 | 3 |
   | 50 | 3,000 | 9,000 | 1 |
   | 100 | 6,000 | 18,000 | 1 |
6. **Maps.** The episodes of a training are numbered from 1 through all its stages, in the order in which they start; games that end in the same step get theirs in the order of the games. The seed of episode *n* is derived as in spec 0007, requirement 2, from *training seed* XOR `0x547261696E696E67`. So a series with the same seed does not play the maps the model has learned on. The same seed gives the same maps; that two trainings with it give the same model is not promised.
7. **Input of the model.** The same code of Host makes it in training and in play (user decision). It uses only the observation, the memory and the settings of the actor, never the map.
   - *Window*: the square of (2 x radius + 1)² cells with the actor in its centre, so every visible cell is in it. With radius 5 it is 11x11 on every map.
   - *Memory* (user decision): Host remembers for every actor and episode the cells it has seen, as the GoRight brain does (spec 0012, requirement 2). A cell of the window that is not visible now but was seen before has what was seen, and is marked as not visible now.
   - Per cell five numbers, each 0 or 1: *blocked* (a block, or outside the grid), *exit*, *known* (visible now or seen before; also outside the grid), *visible now* (also outside the grid), *visited* (the actor has been in this cell in this episode). A cell that was never seen has five zeros.
   - Besides the window: the position as X / width and Y / height, width / 100, height / 100, the steps left in the turn / speed, and 1 when the previous step was blocked, otherwise 0.
8. **Model.** A network with two hidden layers of 64, the standard one of the library for PPO. It gives one number for each of the nine actions, from which their probabilities follow. The learning parameters are those of the library, except 256 steps per batch instead of 64; they are saved with the training together with the versions of the libraries.

### Queue, states and errors
9. **States.**

   | State | Meaning |
   |---|---|
   | `Queued` | waits for its turn |
   | `Running` | plays and learns |
   | `Completed` | all stages are done, or it ended by the rule of the two stages; then with the reason *threshold not reached* |
   | `Failed` | ended by an error |

10. **One queue** (user decision). Series and trainings wait in the same queue in the order in which they were started, and one of them runs at a time. All rules of the queue of spec 0007 stay; an `Interrupted` series also holds back the trainings behind it. A live run does not use the queue and runs next to a training. A training never holds the queue after its end.
    - *Stop all* stops the series as before and leaves trainings alone, because a training can only be cancelled. Its dialog says so.
11. **Cancel** (user decision). In every state it deletes the training with all its data and its model, in one transaction; a running one is ended first. It cannot be undone, so the UI asks before. There is no *Stop*.
    - It is refused (409), and names them, while a series that is not `Completed` or `Failed`, or a preset, uses the model. A live run that is playing with the model plays on.
    - Ended series that were played with the model stay, with their figures and recordings; they show the last name of the model with *(deleted)*.
12. **Errors** (user decision: everything stays, together with the error). When something fails, the training becomes `Failed` and the queue goes on. It keeps its settings, the results of its stages, the model of the last finished stage, and the error: code, time, stage, number of the episodes played, TraceId, and for an error in the trainer its text, at most 4,000 characters of its end.
    - This text is an exception to the rule that texts of exceptions are only in the log (ADR 0003). The trainer has no passwords and no connection string.

    | Error | When |
    |---|---|
    | Trainer not available | it cannot be reached when the training starts to run |
    | Trainer failed | it reports an error; the connection breaks; no message from it for 5 minutes |
    | Interrupted | the training is still `Running` in the database when the worker starts, or when a lost database is back |
    | Engine failed | an exception in Host while playing or saving |

    - A shutdown of Host ends a running training; it is *interrupted* after the next start. It is never run again by itself.
    - When Host ends a training or goes down, the trainer stops working on it and is ready for the next one, without a restart of the container.
13. **Progress.** Saved after every rollout and at the end of a stage, together with the model of a finished stage: per stage its state (*waiting*, *running*, *reached*, *not reached*), episodes, found exits, average steps of the won episodes among the last 1,000, running time.

### Trained models as brains
14. **Name** (user decision). Host makes it from the main features: `PPO 30x30 b20 r5 #3` (algorithm, largest map, block share, radius, id of the training). The form shows it without the number; the user can type another one there and change it at any time later. 1 to 50 characters without spaces at its ends, unique among the trainings, ignoring case.
15. **Choice.** A model can be chosen as the brain wherever a brain is chosen: live run, series, presets. It is offered when its training is `Completed`, or `Failed` with at least one finished stage; then it is marked.
    - Its vision radius is the one it was trained with. The forms fill it in and lock the field; a request without a radius gets it, one with another radius is 400. All other settings are free, also maps larger than in the training.
    - A series keeps which model it used, by id, so a new name is shown everywhere. *Same conditions* ignores the model like every brain.
    - A model that cannot be loaded when a series starts makes the series `Failed` with its own reason code.
16. **Playing.** Host runs the model itself through ONNX; the trainer is not needed and can be off.
    - The action is drawn from the probabilities of the model with the actor's own random sequence (spec 0004, requirement 12). So the same setup, seed and model give the same episode on the same computer. A model that always takes the most probable action walks in circles for ever in some places (measured, see below).
    - Episodes in parallel share the loaded model, but neither memory nor random numbers.

### Trainer
17. **Container.** A service `trainer` in `compose.yaml`, built from `ml/`, with fixed versions of everything in it. Its port is open only to this computer. It keeps nothing: settings, progress and models are in the database.
    - Host opens the connection, and everything about a training goes through this one: settings of a stage, inputs, rewards and ends of episodes to the trainer; actions, the model of a finished stage and errors back. So the trainer needs no address of Host, and each side notices when the other one is gone.
    - One training at a time; a second one is refused by the trainer.
    - `docker compose up -d --wait` also starts it and waits until it is ready. Series, live runs and trained models work without it.

### UI and API
18. **Menu.** A drop-down **Training** between Series and Statistics: *New training*, *Trainings*.
19. **New training.** The form with the settings of requirement 2 and the name.
    - Under *Largest map* the stages appear as a table: map, episodes, maximum turns (both can be changed), and as calculated values the longest episode in steps, the penalty per step, the number of games.
    - The reward has its own block with both values, plus and minus, and what an exit after half of the longest episode gives.
    - When the trainer cannot be reached, the page says so with the command that starts it, and *Start* is refused (503).
20. **Trainings.** The trainings in pages, newest first: name, state, current stage, found exits, created, running time. Clicking one opens its page, polled like Executions:
    - all settings; the stages as in the agreed picture, each with map, bar with episodes, found exits and state, so that it is obvious which map the model is learning on; a stage below the threshold is marked;
    - of a `Failed` one the error of requirement 12, of one that ended early the reason;
    - *Rename*, *Cancel*, and *Run* and *Start series*, which open these forms with the model chosen.
21. **Queue in the UI.** A `Queued` series or training shows what runs now (*Waiting for training PPO 30x30 b20 r5 #3*) and how many are before it.
22. **API.** Errors, paging, request key and numbers as in specs 0005 and 0007.

    | Request | Success |
    |---|---|
    | `POST /api/trainings`, optional `Idempotency-Key` | 201, id, name and seed; 400; 409 name taken; 503 trainer or database not available |
    | `GET /api/trainings?skip=&take=` | 200, paged list |
    | `GET /api/trainings/{id}` | 200, everything of requirement 20 |
    | `PUT /api/trainings/{id}/name` | 204; 400; 404; 409 name taken |
    | `DELETE /api/trainings/{id}` (cancel) | 204; 404; 409 model in use |
    | `GET /api/models` | 200, all models that can be chosen: id, name, radius, whether the training failed |
    | `GET /api/health/trainer` | 200, whether it can be reached |

    `GET /api/options` also has the defaults, limits and rules of requirement 2. Where a brain is given or answered there is also `modelId`, only with the brain `TrainedModel`; answers have the name too.

### Structure
23. **Boundaries** (ADR 0006, new).
    - Simulation: trainings, stages, reward, the queue, the saved models (schema `simulation`, one migration). Reason: the order of the queue and "one runs at a time" are kept in one transaction, and a schema belongs to one context.
    - Decision: memory and input of the model, the drawing of the action.
    - `AiSandBox.Integrations.AI` (new project): the gRPC client of the trainer and the ONNX runtime. It implements interfaces that Simulation and Decision define in their `Contracts/`; Host connects them. No other project knows gRPC or ONNX.
    - `contracts/`: the `.proto` file, the only source for both sides. `ml/`: the trainer.
24. **Logging.** Every line written inside a training has its id. `Information`: training accepted, started, stage ended (with its result), ended, cancelled, renamed. `Error`: failed, with the exception or the text of the trainer. The trainer writes its own log to the output of the container.
25. **Docs.** ADR 0006 *Training and trained models*: PPO of Stable-Baselines3 in a container, gRPC with one stream opened by Host, ONNX in Host, where trainings and models live, the text of an error. It closes four rows of "Still open" in ADR 0003 (ML inference, training stack, `Integrations.AI`, protocol: HTTP for the UI, gRPC for a stream of steps with another process). `overview.md` with the flow of a training and the ADR index, `glossary.md` (training, stage, rollout, trained model, trainer; *training run* becomes *training*), `CLAUDE.md`, the rules `ml.md`, `integrations.md`, `decision.md`, `simulation.md`, `host-api.md`, and `engineering/check-references.ps1`.

## Acceptance criteria
"Scripted trainer": a gRPC server inside the tests that speaks the contract of `contracts/`, answers with given actions and returns a small prepared model. Tests with it need neither Python nor the container. No test waits with a fixed delay.

- AC-1 [test]: Given each setting of requirement 2 just outside its limits, a largest map of 35, stages that do not fit to the largest map, or turns x speed above 20,000, when a training is started, then the answer is 400 with the name of the field and nothing is saved. Each limit value is accepted, and omitted settings get the defaults, with the stages 10, 20 and 30.
- AC-2 [test]: Given the settings of requirement 5, when the values of a stage are calculated, then they are those of its table; also for turns x speed of 100, 682, 683, 2,730, 2,731 and 20,000: 2,048, 2,048, 2,049, 8,190, 8,193 and 60,000 steps per game and 8, 8, 7, 2, 1 and 1 games.
- AC-3 [test]: Given the rewards 1 and -1, speed 3 and 200 turns, when an episode reaches the exit after 15 and after 300 moves, then its rewards sum up to 0.975 and 0.5. Given episodes without the exit in which the actor always stays, always is blocked, always moves, or does one move and then stays in every turn, then the sum is -1 for each, on every map size of the stages, within 0.0001. The same with 5 and -2 and with a penalty of 0.
- AC-4 [test]: Given hand-written maps with radius 1, 2 and 5, when the input is made, then it has exactly the expected numbers: an actor in the middle and in a corner, a visible block and exit, a cell hidden behind a block, a cell that was seen and is hidden now, one that was never seen. Given two worlds that differ only in cells that were never visible, then the inputs are equal. The input of a step is the same in a training and in a live run with the same actions.
- AC-5 [test]: Given two episodes in parallel, and one after another in the same game, then nothing of the memory of one is in the input of the other.
- AC-6 [test]: Given the scripted trainer and 3 games, when they play, then every message has the input, the reward and the end of each game in the same order; an ended game goes on with the first input of a new episode in the same message, and the last input of the ended one is there too.
- AC-7 [test]: Given two trainings with one seed and the same actions, then their maps are equal in the same order; they are not those of a series with this seed. Episode 1 of the training seeds 0 and 1234567 has the seeds `9181361307840665691` and `8572103757768646025`.
- AC-8 [test]: Given stages of 100 episodes and scripted results, when both first stages are below the threshold, then the training ends after the second as `Completed` with *threshold not reached*, and the third is *waiting*. Given below, reached, below, then all three are played. Given only the last one below, then it is `Completed` without this reason and the stage is marked. A share of exactly 80% has reached a threshold of 80.
- AC-9 [test]: Given series A, training B and series C started in this order, when A is held back, then B and C are `Queued`; then B runs alone, then C. Given A is `Interrupted`, then B waits until A is stopped, cancelled or has ended. A live run starts and ends while B runs. Given *Stop all* while B runs and C waits, then C is `Stopped` and B runs on.
- AC-10 [test]: Given a training in each of the four states, when it is cancelled, then the answer is 204, nothing of it is in the database, `GET` gives 404, the scripted trainer has seen the end of the connection, and the queue goes on. Given a cancel while a stage is being saved, then nothing is saved afterwards.
- AC-11 [test]: Given a model used by a `Queued`, a `Stopped` series or a preset, when its training is cancelled, then the answer is 409 with their ids and names and nothing changes. Given only `Completed` series with it, then it is deleted, and the series, their figures and recordings are read as before with *(deleted)* at the name.
- AC-12 [test]: Given the scripted trainer reports an error with a long text in stage 2, breaks the connection, sends nothing for 5 minutes (controlled clock), or is not there when the training starts to run, and given the engine throws, then the training is `Failed` with the code of the table, stage, episodes and TraceId, with the end of the text only in the first case; the model and the figures of stage 1 are there and the model can be chosen; the next one in the queue runs.
- AC-13 [test]: Given a training that is `Running` in the database when Host starts, then it is `Failed` with *interrupted* and the next one in the queue runs. The same after the database was lost and is back.
- AC-14 [test]: Given a running training, when a rollout ends, then the API shows the episodes, found exits and average steps of the stage, calculated by hand from the scripted episodes, also with more than 1,000 episodes. After a restart of Host they are those that were saved last.
- AC-15 [test]: Given no name, then it is `PPO 30x30 b20 r5 #<id>`. Given a name that exists in another case, then 409, at the start and at a change. A new name is shown in the training, in the list of models and in the series that used the model.
- AC-16 [test]: Given a prepared model file with 256 inputs and the numbers that the trainer calculated for them (stored in the tests, made by the real trainer), when Host evaluates them, then every number differs by less than 0.0001 and the best action is the same for all.
- AC-17 [test]: Given this model, when the same live run and the same series with 1 and 8 threads run twice, then their steps and results are equal. The figures, a recording and *same conditions* with a Random series work as for other brains. A preset keeps the model. The trainer is off during all this.
- AC-18 [test]: Given a model of radius 5, then a live run, a series and a preset without a radius have 5, and with 7 they are 400. An unknown model, one of a training without a finished stage, `modelId` with another brain and `TrainedModel` without `modelId` are 400. A model that is damaged in the database makes its series `Failed` with its own code, and the queue goes on.
- AC-19 [test]: Given a repeated start with one request key, also at the same time, then there is one training. Given the trainer is off, then a start is 503 and nothing is saved.
- AC-20 [test]: Given the form (bUnit), when the largest map is changed to 50 and back to 20, then the table has five and two stages; the calculated values follow every change of turns, speed and rewards; numbers the user has typed for a stage stay. With the trainer off the command to start it is shown.
- AC-21 [test]: Given the page of a training (bUnit) in each state, then stages, marks, error text, reason and buttons are those of requirement 20. The forms of Run and Start series offer the models, lock the radius and send `modelId`. A waiting series shows the training that runs, and the other way round.
- AC-22 [one-off]: Given the real container on the development computer, when a training with all defaults runs from the UI, then it ends as `Completed`, or ends early by the rule of the two stages, and the model can be chosen in a live run and a series. The report has the time of every stage and, for information only, the found exits of a series of 1,000 episodes per map size with the model, with Random and with GoRight. During the training a live run is played. There is no limit (user decision).
- AC-23 [one-off]: Given a running training, when the container is stopped, when Host is killed, and when the training is cancelled, then the states are those of requirements 11 and 12, and the next training runs without a manual restart of the trainer.
- AC-24 [one-off]: Given a computer without the image, when `docker compose up -d --wait` runs, then the trainer is built and ready; its port cannot be reached from another address than 127.0.0.1. The image has the versions of the repository.
- AC-25 [one-off]: Given the solution, when it is built and `engineering/check-references.ps1` runs, then there are 0 warnings, 0 errors, no violations and no pending model changes; the migration applies to an empty database and to one of the version before, whose series and presets are unchanged.
- AC-26 [manual]: Given a running training, when the user looks at its page, then it is obvious which map the model is learning on, how far it is and how well it does.

## Constraints and assumptions
- Constraints: the boundaries of ADR 0002; gRPC and ONNX only in `Integrations.AI`; Python only in the container, nothing of it is installed on Windows.
- New packages: Google.Protobuf 3.37.1, Grpc.Net.Client 2.85.0, Grpc.Tools 2.86.0, Microsoft.ML.OnnxRuntime 1.32.0 (adds about 300 MB of files for all platforms to the output of Host). Trainer: Python 3.13, torch 2.16.0 (CPU), stable-baselines3 2.9.2, gymnasium 1.4.0, numpy 2.5.5, onnx 1.24.0, onnxscript 0.7.2, grpcio 1.86.1, protobuf 7.37.1; the image has 1.7 GB.
- Trial build: passed 2026-12-24 on a copy of the repository, SDK 11.0.101: the new project with the four packages and a generated client, referenced by Host. 0 warnings, 0 errors. The trainer image was built and started, Docker 29.2.1.
- Verified 2026-12-24 with a throwaway trainer in that image and a throwaway host in C# with the rules of specs 0009 and 0011 and requirements 3 to 8; one seed per variant, 3,000 episodes per stage, three trainings at the same time on the development computer:
  - the exchange of requirement 17 works, and a model goes on from stage to stage with another number of games;
  - Host and Python give the same numbers for a model: for 256 inputs per stage the difference was at most 0.000002, the best action always the same;
  - the model learns. Found exits and average steps of the won episodes on 600 new maps per size (50x50: 150; it was never trained there):

    | Map | Random | The model, action drawn | The model, always the best action |
    |---|---|---|---|
    | 10x10 | 63.7%, 248 | 100%, 12 | 87.5%, 10 |
    | 20x20 | 28.7%, 575 | 99.8%, 32 | 73.8%, 23 |
    | 30x30 | 19.3%, 971 | 99.8%, 60 | 63.0%, 37 |
    | 50x50 | 8.7%, 2,010 | 99.3%, 125 | 50.0%, 59 |

    So the action is drawn (requirement 16): a model that always takes the best one walks in circles for ever in some places;
  - the memory matters, above all *visited*. Found exits and average steps, here of all episodes, in episodes 2,001 to 3,000 of every stage:

    | Input | 10x10 | 20x20 | 30x30 | Time of the three stages |
    |---|---|---|---|---|
    | only what is visible now | 98.4%, 38 | 94.9%, 118 | 94.9%, 168 | 10.6 min |
    | and what was seen before | 98.4%, 36 | 96.4%, 97 | 94.8%, 177 | 10.0 min |
    | and where the actor has been (*visited*, chosen) | 99.8%, 28 | 100%, 44 | 99.8%, 65 | 5.2 min |
  - time: the three stages of the chosen input took 72, 88 and 150 seconds. One message there and back takes about 1 ms through Docker Desktop, much more than the step in .NET, so the number of games decides the speed. With the default 10,000 episodes per stage 10 to 20 minutes are expected (calculated, not measured);
  - a decision of the model takes 50 to 90 microseconds per thread, Random about 2. So a series with a model is much slower than one with Random, but still has thousands of episodes per minute.
- Not verified, to be checked in the plan stage (a failed check is a blocker):
  - F1: a cancel and a lost connection end the learning in the trainer within seconds, also in the middle of *learn*, and it takes the next training without a restart.
  - F2: the engine can be driven by actions from outside for several games in step, through its contracts and without a second episode loop.

## Open questions
- None.
