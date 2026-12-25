"""AC-28: one model goes through stages with other numbers of games and other sizes of the rollout."""

import copy
import json
import math
import tempfile
import unittest
from pathlib import Path

import numpy as np
import onnx
import torch
from onnx.reference import ReferenceEvaluator

from make_model_examples import make_examples
from toy_game import ToyGame
from trainer.export import ActionLogits, to_onnx
from trainer.games import HostGames
from trainer.known_warnings import hide_known_warnings
from trainer.learner import BATCH_SIZE, Learner

INPUT_SIZE = 5 * 7 * 7 + 6
# Games and steps per game, with fewer games and again with more of them (spec 0015). The last batches have 256, 144, 88, 1, 44,
# 88 and 256 steps.
STAGES = ((8, 64), (4, 100), (3, 200), (1, 257), (1, 300), (3, 200), (8, 64))


def numbers_of(learner: Learner, inputs: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    """All numbers of the model: the nine of the actions and the expected reward to come."""
    policy = learner.model.policy
    with torch.no_grad():
        tensor = torch.from_numpy(inputs)
        return ActionLogits(policy)(tensor).numpy(), policy.predict_values(tensor).numpy()


def optimizer_steps(state: dict) -> set[int]:
    return {int(entry["step"]) for entry in state["state"].values()}


class StagesTests(unittest.TestCase):
    def setUp(self):
        hide_known_warnings()

    def test_weights_and_optimizer_go_on_from_stage_to_stage(self):
        random = np.random.default_rng(7)
        inputs = ToyGame(1, INPUT_SIZE, random).new_inputs(256)
        nothing = ToyGame(1, INPUT_SIZE, random)
        learner = Learner(HostGames(nothing, 1, 2, INPUT_SIZE, nothing.first_inputs), seed=-5)
        updates = 0

        for games, steps in STAGES:
            with self.subTest(games=games, steps=steps):
                numbers_before = numbers_of(learner, inputs)
                optimizer_before = copy.deepcopy(learner.model.policy.optimizer.state_dict())

                toy = ToyGame(games, INPUT_SIZE, random)
                learner.start_stage(HostGames(toy, games, steps, INPUT_SIZE, toy.first_inputs))

                for before, after in zip(numbers_before, numbers_of(learner, inputs), strict=True):
                    np.testing.assert_array_equal(before, after)
                self.assert_same_optimizer(optimizer_before, learner.model.policy.optimizer.state_dict())
                self.assertEqual((steps, games), learner.model.rollout_buffer.rewards.shape)

                for rollout in range(1, 3):
                    learner.play_rollout()
                    self.assertEqual(rollout * steps, toy.steps)
                    learner.learn()
                    # One step of the optimizer for each batch, counted through all stages.
                    updates += math.ceil(games * steps / BATCH_SIZE) * learner.model.n_epochs
                    self.assertEqual({updates}, optimizer_steps(learner.model.policy.optimizer.state_dict()))

                learned = numbers_of(learner, inputs)
                for before, after in zip(numbers_before, learned, strict=True):
                    self.assertTrue(np.isfinite(after).all())
                    self.assertFalse(np.array_equal(before, after))

    def assert_same_optimizer(self, expected: dict, actual: dict):
        self.assertEqual(expected["param_groups"], actual["param_groups"])
        self.assertEqual(expected["state"].keys(), actual["state"].keys())
        for parameter, entry in expected["state"].items():
            for name, value in entry.items():
                self.assertTrue(torch.equal(value, actual["state"][parameter][name]), f"{parameter} {name}")

    def test_learning_parameters_are_those_of_the_library_with_batches_of_256(self):
        toy = ToyGame(1, INPUT_SIZE, np.random.default_rng(1))
        parameters = Learner(HostGames(toy, 1, 2, INPUT_SIZE, toy.first_inputs), seed=1).learning_parameters()
        self.assertEqual(
            {
                "algorithm": "PPO", "policy": "ActorCriticPolicy", "net_arch": "{'pi': [64, 64], 'vf': [64, 64]}",
                "activation_fn": "Tanh", "optimizer": "Adam", "learning_rate": "0.0003", "batch_size": "256",
                "n_epochs": "10", "gamma": "0.99", "gae_lambda": "0.95", "clip_range": "0.2", "clip_range_vf": "None",
                "normalize_advantage": "True", "ent_coef": "0.0", "vf_coef": "0.5", "max_grad_norm": "0.5",
                "target_kl": "None",
            },
            parameters,
        )


class ModelFileTests(unittest.TestCase):
    def test_model_file_gives_the_numbers_of_the_model_for_any_batch(self):
        toy = ToyGame(2, INPUT_SIZE, np.random.default_rng(3))
        learner = Learner(HostGames(toy, 2, 128, INPUT_SIZE, toy.first_inputs), seed=3)
        learner.play_rollout()
        learner.learn()

        model = onnx.load_from_string(to_onnx(learner.model.policy))
        onnx.checker.check_model(model)
        self.assertEqual((["input"], ["logits"]), ([i.name for i in model.graph.input], [o.name for o in model.graph.output]))
        evaluator = ReferenceEvaluator(model)
        for count in (1, 3, 256):
            inputs = toy.new_inputs(count)
            logits, = evaluator.run(None, {"input": inputs})
            self.assertEqual((count, 9), logits.shape)
            np.testing.assert_allclose(numbers_of(learner, inputs)[0], logits, atol=1e-5)

    def test_model_file_gives_the_numbers_of_the_model_for_maps_wider_than_100(self):
        """Spec 0015, AC-13. The third of the last six numbers is the width."""
        toy = ToyGame(2, INPUT_SIZE, np.random.default_rng(3))
        learner = Learner(HostGames(toy, 2, 128, INPUT_SIZE, toy.first_inputs), seed=3)
        learner.play_rollout()
        learner.learn()
        evaluator = ReferenceEvaluator(onnx.load_from_string(to_onnx(learner.model.policy)))
        narrow = toy.new_inputs(64)
        narrow[:, -4] = 1
        numbers = [evaluator.run(None, {"input": narrow})[0]]
        for width in (1.01, 1.5):
            inputs = narrow.copy()
            inputs[:, -4] = width
            logits, = evaluator.run(None, {"input": inputs})
            np.testing.assert_allclose(numbers_of(learner, inputs)[0], logits, atol=1e-5)
            # Not cut to 1 on the way.
            self.assertFalse(np.allclose(numbers[-1], logits, atol=1e-6))
            numbers.append(logits)

    def test_script_writes_a_model_with_examples(self):
        hide_known_warnings()
        with tempfile.TemporaryDirectory() as folder:
            make_examples(3, Path(folder), rollouts=1)
            model = onnx.load(Path(folder, "model-r3.onnx"))
            examples = json.loads(Path(folder, "model-r3.json").read_text("utf-8"))
        inputs = np.array(examples["inputs"], dtype=np.float32)
        self.assertEqual((256, 251), inputs.shape)
        self.assertEqual((3, 251), (examples["visionRadius"], examples["inputSize"]))
        logits, = ReferenceEvaluator(model).run(None, {"input": inputs})
        np.testing.assert_allclose(np.array(examples["logits"]), logits, atol=1e-5)
