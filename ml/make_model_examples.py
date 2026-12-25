"""Writes a model file and 256 examples of inputs with the nine numbers the trainer calculates for them.

The tests of Host compare its own evaluation with them (spec 0013, AC-16). For every radius r two files:
  model-r<r>.onnx   the model, as Host gets it from the trainer
  model-r<r>.json   {"visionRadius", "inputSize", "inputs": 256 lists, "logits": 256 lists of nine numbers}

The image has no folder of the repository, so the output folder is mounted. From the root of the repository:
  docker compose run --rm -v "<absolute path of the output folder>:/out" trainer python make_model_examples.py /out
"""

import argparse
import json
from pathlib import Path

import numpy as np
import torch

from toy_game import ToyGame
from trainer.export import ActionLogits, to_onnx
from trainer.games import HostGames
from trainer.known_warnings import hide_known_warnings
from trainer.learner import Learner

EXAMPLES = 256
SEED = 13


def make_examples(vision_radius: int, folder: Path, rollouts: int = 5) -> None:
    input_size = 5 * (2 * vision_radius + 1) ** 2 + 6
    toy = ToyGame(8, input_size, np.random.default_rng(SEED))
    # The numbers of an untrained model are all almost 0, and no action is clearly the best. So it learns a little.
    learner = Learner(HostGames(toy, 8, 2048, input_size, toy.first_inputs), SEED)
    for _ in range(rollouts):
        learner.play_rollout()
        learner.learn()

    policy = learner.model.policy
    inputs = toy.new_inputs(EXAMPLES)
    with torch.no_grad():
        logits = ActionLogits(policy)(torch.from_numpy(inputs)).numpy()

    folder.joinpath(f"model-r{vision_radius}.onnx").write_bytes(to_onnx(policy))
    examples = {
        "visionRadius": vision_radius,
        "inputSize": input_size,
        # Most numbers are 0 or 1; without ".0" the file is half as large.
        "inputs": [[int(x) if x.is_integer() else x for x in row] for row in inputs.tolist()],
        "logits": logits.tolist(),
    }
    folder.joinpath(f"model-r{vision_radius}.json").write_text(json.dumps(examples, separators=(",", ":")), "utf-8")


def main() -> None:
    parser = argparse.ArgumentParser(description="Writes model files with examples of their inputs and outputs.")
    parser.add_argument("folder", type=Path)
    parser.add_argument("--radius", type=int, nargs="+", default=[5, 3])
    arguments = parser.parse_args()
    hide_known_warnings()
    for vision_radius in arguments.radius:
        make_examples(vision_radius, arguments.folder)
        print(f"model-r{vision_radius}.onnx and model-r{vision_radius}.json written")


if __name__ == "__main__":
    main()
