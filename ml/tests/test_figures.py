"""Spec 0019, requirement 3: the figures of a learning are sent with the message that reports it."""

import math
import unittest

import numpy as np
import torch

import trainer_pb2 as pb
from trainer.known_warnings import hide_known_warnings
from trainer.learner import Learner, set_seed
from trainer.training import run_stage

SIZES = {pb.HERO: 3, pb.ENEMY: 4}


class WatchedLearner(Learner):
    """Keeps what the library has logged at the end of every learning."""

    def __init__(self, input_size: int):
        super().__init__(input_size)
        self.logged: list[tuple[float, float]] = []
        self.sizes: list[int] = []
        train = self.model.train

        def watched_train() -> None:
            logged = self.model.logger.name_to_value
            assert not logged, "The figures of the learning before are still there."
            self.sizes.append(len(self.model.rollout_buffer.rewards))
            train()
            self.logged.append((float(logged["train/entropy_loss"]), float(logged["train/explained_variance"])))

        self.model.train = watched_train


class Host:
    """One game in which every side has one actor that decides in every message, with rewards by chance."""

    def __init__(self, sides: list[int], steps: int, seed: int = 1):
        self._random = np.random.default_rng(seed)
        self._sides, self._steps_left = sides, steps
        self.sent: list[pb.TrainerMessage] = []

    def deciders(self) -> list[pb.Decider]:
        return [pb.Decider(game=0, actor=side, side=side, input=self._random.random(SIZES[side])) for side in self._sides]

    def read(self, expected: str) -> pb.Step:
        assert expected == "step", expected
        self._steps_left -= 1
        completed = [pb.Completed(game=0, actor=side, reward=self._random.uniform(-1, 1)) for side in self._sides]
        return pb.Step(completed=completed, deciders=self.deciders(), finish_stage=self._steps_left == 0)

    def send(self, message: pb.TrainerMessage) -> None:
        self.sent.append(message)

    def learned(self, side: int) -> dict[int, pb.Learned]:
        """By the number of the message."""
        learnings = [message.actions.learnings or message.stage_models.learnings for message in self.sent]
        return {number: item.learned for number, items in enumerate(learnings)
                for item in items if item.side == side and item.HasField("learned")}


class FiguresTests(unittest.TestCase):
    def setUp(self):
        hide_known_warnings()
        set_seed(4)

    def test_every_message_has_the_figures_of_its_own_learning_and_side(self):
        """328 decisions are two batches, one of 256 and one of 72. The rest of 44 at the end is learned from too."""
        learners = {side: WatchedLearner(size) for side, size in SIZES.items()}
        host = Host(list(SIZES), steps=700)
        run_stage(host, learners, pb.StartStage(games=1, rollout_decisions=328, min_last_decisions=2, deciders=host.deciders()), 1)

        figures = set()
        for side, learner in learners.items():
            learned = host.learned(side)
            self.assertEqual([328, 656, 700], list(learned))
            self.assertEqual([328, 328, 44], [item.decisions for item in learned.values()])
            self.assertEqual([328, 328, 44], learner.sizes)
            for item, (entropy_loss, explained_variance) in zip(learned.values(), learner.logged, strict=True):
                self.assertAlmostEqual(-entropy_loss / math.log(9), item.randomness, places=12)
                self.assertEqual(explained_variance, item.prediction)
                figures |= {item.randomness, item.prediction}
        self.assertEqual(12, len(figures), "No two are equal, so none can stand for another one.")

    def test_figure_that_is_not_finite_is_not_sent_and_none_of_before_takes_its_place(self):
        """The returns are exactly equal only with rewards of 0: the library adds the values to what it has subtracted them from."""
        learner = Learner(1)
        for reward, has_prediction in ((None, True), (0, False)):
            for number in range(8):
                learner.choose({(0, 1): np.float32([number / 8])})
                learner.complete((0, 1), number if reward is None else reward, ended=True)
            figures = learner.learn({})
            self.assertEqual((8, has_prediction), (figures.decisions, figures.prediction is not None))
            self.assertIsNotNone(figures.randomness)

    def test_equal_probabilities_are_a_randomness_of_1(self):
        learner = Learner(1)
        with torch.no_grad():
            learner.model.policy.action_net.weight.zero_()
            learner.model.policy.action_net.bias.zero_()
        for number in range(4):
            learner.choose({(0, 1): np.float32([number / 4])})
            learner.complete((0, 1), number, ended=True)
        self.assertAlmostEqual(1, learner.learn({}).randomness, places=3)

    def test_reading_changes_nothing_in_what_is_learned(self):
        """The other learner does only what learn has done before there were figures."""
        states = []
        for reads in (True, False):
            set_seed(8)
            learner = Learner(3)
            if not reads:
                learner.model.logger.dump = lambda: None
                learner._get_logged = lambda name: None
            inputs = np.random.default_rng(2)
            actions = []
            for _ in range(3):
                for number in range(300):
                    actions += learner.choose({(0, 1): inputs.random(3, dtype=np.float32)}).values()
                    learner.complete((0, 1), float(inputs.uniform(-1, 1)), ended=number % 50 == 49)
                self.assertEqual(reads, learner.learn({}).prediction is not None)
            optimizer = learner.model.policy.optimizer.state_dict()["state"]
            states.append([
                torch.tensor(actions), *learner.model.policy.state_dict().values(),
                *(value for own in optimizer.values() for value in own.values()),
                torch.get_rng_state(), torch.from_numpy(np.random.get_state()[1].astype(np.int64)),
            ])
        self.assertEqual(len(states[0]), len(states[1]))
        for own, other in zip(*states, strict=True):
            self.assertTrue(torch.equal(own, other))


if __name__ == "__main__":
    unittest.main()
