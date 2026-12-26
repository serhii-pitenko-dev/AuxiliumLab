---
paths:
  - "ml/**"
---
# ML

- "Policy" is not a project term: in .NET code the decision maker is `DecisionMaker` (see glossary); on the ML side say "trained model".
- The trainer: PPO of Stable-Baselines3 on PyTorch for the CPU, in Python, only in its container (ADR 0006). Nothing of Python is installed on Windows.
- Host plays the games and makes inputs and rewards; the trainer only chooses actions and learns. No rule of the world, no map and no reward here.
- The trainer keeps nothing: no volume, no file. Host saves settings, seed, learning parameters, versions, progress and models in the database.
- The trainer collects the decisions itself (`training.py`, `learner.py`, `rollout.py`) and calls only `train` of the library, with a `RolloutBuffer` that has exactly the completed decisions of one side. Neither `learn` nor `collect_rollouts`. The figures of a learning are read from the logger of the model right after `train`; reading them changes nothing in what is learned (spec 0019). The library is fixed to one version; check these calls when it changes.
- Each learning side has its own network, optimizer and rollout. A side that waits for its turn stays unchanged bit by bit, and its decisions are never learned from (spec 0014, requirement 18).
- One training at a time. The work has its own thread; the call sends a sign of life every 10 seconds, also while the trainer learns. The trainer is busy until that thread has ended.
- Actions are 1 to 9 in every message (`ActorAction`) and 0 to 8 in the model; only the trainer and `TrainedModelDecisionMaker` convert.
- All versions are fixed in `requirements.txt` and `requirements-build.txt`; a new package only when the plan names it.
- `docker compose up` does not rebuild an existing image: after a change here or in `contracts/` run `docker compose build trainer`, then `docker compose up -d --wait`.
- Tests in `ml/tests` with the `unittest` of Python, in the image: `docker compose run --rm trainer python -m unittest discover -s tests`. Not part of `dotnet test`.
- What is checked of a training, with every model and algorithm (user decision, 2026-12-26): that the program does exactly what the settings say (inputs, rewards, stages, what is learned from, what is saved), plus one small control task with a known answer that shows that learning works at all. How well, or under which conditions, a model learns is explored by the user: a bad result is no defect and holds no feature up. No long trainings for the sake of their result, in tests, in one-off checks or in acceptance criteria.
