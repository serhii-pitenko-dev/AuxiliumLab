# ADR 0006: Training and trained models

Status: accepted
Date: 2026-12-24, extended by features 0014 (enemies) and 0019 (charts) on 2026-12-26

## Context
Until now all brains were written by hand. Feature 0013 adds a brain that learns: a model is trained on our engine and then plays in live runs and series. ADR 0002 and 0003 left open how a model is trained and with what, where a trained model is evaluated, how `AiSandBox.Integrations.AI` plugs into Decision, and which protocol an integration uses. Development and use are on one computer with Windows, for one user.

## Decision

### Training: Python in a container
- A model learns with **PPO of Stable-Baselines3** (PyTorch on the CPU). The trainer is a Python program in `ml/`, run as the service `trainer` of `compose.yaml`. Nothing of Python is installed on Windows; all versions are fixed.
- **Host plays the games, the trainer only learns.** Every action comes from the model in the trainer, every step, map and reward from our engine. So the rules of the world exist once, in C#.
- **A model belongs to a side**, the hero or the enemies; all enemies share one. In a training one side learns, or both: in turns, where the other side is fixed meanwhile, or at once. Each learning side has its own network, optimizer and rollout.
- **The trainer collects the decisions itself** and gives the library a full rollout; of the library only the learning (`train`) is used. The actors decide at different times, and an episode can end in the turn of another actor, which the collecting of the library cannot express.
- **The trainer keeps nothing.** Settings, progress and models are in the database of Host. It works on one training at a time and refuses a second one.

### Protocol
- **HTTP with JSON for the UI** and for other clients of the API. **gRPC for a stream of steps with another process**, with the `.proto` file in `contracts/` as the only source for both sides.
- **One bidirectional stream per training, opened by Host.** The trainer needs no address of Host, and each side notices when the other one is gone. The trainer gives a sign of life every 10 seconds, also while it learns; Host gives up after 2 minutes of silence.

- **Figures of a learning go with the next message** of the trainer: the number of decisions and two values that the library logs, the evenness of the choices (*randomness*) and the explained variance (*prediction*). The trainer only reads and scales them; a value that is not finite is left out. Host puts them into the points of the training.

### Trained models: ONNX inside Host
- The trainer sends the models of every finished stage as ONNX files, one per side that learns; two are saved together or not at all. **Host evaluates it in its own process** with ONNX Runtime. Playing needs neither the trainer nor Docker.
- The input of the model (what the actor sees and has seen before) is made by the same code in training and in play. It has a version, which is saved with the model: 1 without enemies, 2 with them. Both are kept side by side: a training without enemies still makes models of version 1, which play against enemies without seeing them.
- The action is drawn from the probabilities of the model with the random sequence of the actor, so an episode with a model can be repeated from its seed on the same computer.

### Where it lives
- **Simulation** owns trainings, stages, the reward, the queue and the saved models (schema `simulation`). Series and trainings wait in **one queue**, and one of them runs at a time. The order of the queue is kept in one transaction, and a schema belongs to one context.
- **Decision** owns the memory and the input of the model and the drawing of the action. Its brain for a trained model is one of its own `IDecisionMaker`s.
- **`AiSandBox.Integrations.AI`** has the gRPC client and ONNX Runtime; no other project knows them. It implements `ITrainer` of `Simulation/Contracts` and `IModelEvaluatorFactory` of `Decision/Contracts`; Host connects them. It may therefore reference the `Contracts/` of both contexts (changes ADR 0002). Simulation never references Decision.

### States and errors
- A training is `Queued`, `Running`, `Completed` or `Failed` and is **never resumed**: one that is still `Running` when the worker starts, or when a lost database is back, becomes `Failed` with *interrupted*. It never holds the queue after its end. The user cancels it in any state, which deletes it with its models, unless a series or training that has not ended or a preset uses one of them.
- **The text of an error of the trainer is saved with the training**, at most the last 4,000 characters. This is an exception to the rule of ADR 0003 that errors are only in the log: the log of the container is gone with the container, and the user needs the text to understand what happened. It cannot grow without limit (one text per training, deleted with it), and the trainer knows no password and no connection string. It is shown only on the page of the training, as plain text.

## Rejected alternatives
- **Evaluating the model in the trainer or another model service:** every decision in a series would be a message to another process (about 1 ms through Docker Desktop, against 50 to 90 microseconds in Host, measured for spec 0013), and playing would need Docker.
- **The environment rewritten in Python:** faster messages, but two versions of the rules that can differ.
- **The trainer calls Host:** it would need the address of Host from inside the container, and Host a second door next to its API.
- **HTTP for the steps:** one request per step, and no stream whose end tells each side that the other one is gone.
- **Training in .NET:** we would have to write and check PPO ourselves; Stable-Baselines3 has it ready and documented.
- **A bounded context of its own for trainings:** the one queue would be spread over two schemas.
- **Resuming a training:** the state of the learning would have to be saved too. A training takes minutes, so it is started again.

## Consequences
- One message there and back for each round of decisions makes the exchange, not the engine, the limit of the speed of a training.
- The output of Host grows by about 300 MB of ONNX Runtime files for all platforms. The image of the trainer has 1.7 GB.
- Whoever changes the input of the model makes a new version of it. Older models can be played only while the code for their version is kept.
- After a change in `ml/` or `contracts/` the image has to be built by hand: `docker compose build trainer`. `docker compose up` does not notice the change.
