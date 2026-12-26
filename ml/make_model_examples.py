"""Writes a model file and 256 examples of inputs with the nine numbers the trainer calculates for them.

The tests of Host compare its own evaluation with them (spec 0013, AC-16). For every radius r two files, with version 1 of the
input; with version 2 the names begin with model-v2:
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

import trainer_pb2 as pb
from toy_game import ToyGame
from trainer.export import ActionLogits
from trainer.known_warnings import hide_known_warnings
from trainer.learner import Learner, set_seed
from trainer.training import run_stage

EXAMPLES = 256
SEED = 13

# How many numbers the input has for every cell, by its version (specs 0013 and 0014).
NUMBERS_PER_CELL = {1: 5, 2: 7}


def make_examples(vision_radius: int, folder: Path, rollouts: int = 5, input_version: int = 1) -> str:
    """Returns the name of the files without their extension."""
    input_size = NUMBERS_PER_CELL[input_version] * (2 * vision_radius + 1) ** 2 + 6
    toy = ToyGame(8, input_size, np.random.default_rng(SEED))
    set_seed(SEED)
    learner = Learner(input_size)
    # The numbers of an untrained model are all almost 0, and no action is clearly the best. So it learns a little.
    run_stage(toy, {pb.HERO: learner}, toy.start_stage(2048, rollouts), number=1)
    model, = toy.last_sent.stage_models.models

    inputs = toy.new_inputs(EXAMPLES)
    with torch.no_grad():
        logits = ActionLogits(learner.model.policy)(torch.from_numpy(inputs)).numpy()

    name = f"model-r{vision_radius}" if input_version == 1 else f"model-v{input_version}-r{vision_radius}"
    folder.joinpath(f"{name}.onnx").write_bytes(model.onnx)
    examples = {
        "visionRadius": vision_radius,
        "inputSize": input_size,
        # Most numbers are 0 or 1; without ".0" the file is half as large.
        "inputs": [[int(x) if x.is_integer() else x for x in row] for row in inputs.tolist()],
        "logits": logits.tolist(),
    }
    folder.joinpath(f"{name}.json").write_text(json.dumps(examples, separators=(",", ":")), "utf-8")
    return name


def main() -> None:
    parser = argparse.ArgumentParser(description="Writes model files with examples of their inputs and outputs.")
    parser.add_argument("folder", type=Path)
    parser.add_argument("--radius", type=int, nargs="+", default=[5, 3])
    parser.add_argument("--input-version", type=int, choices=sorted(NUMBERS_PER_CELL), default=1)
    arguments = parser.parse_args()
    hide_known_warnings()
    for vision_radius in arguments.radius:
        name = make_examples(vision_radius, arguments.folder, input_version=arguments.input_version)
        print(f"{name}.onnx and {name}.json written")


if __name__ == "__main__":
    main()
