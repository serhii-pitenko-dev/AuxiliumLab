"""Spec 0019, AC-3, AC-4 and AC-7: what a message says of a learning, against what the library itself hands to its logger, against
the rollout calculated here, and against the learning of before there were figures."""

import math
import unittest

import numpy as np
import torch
from stable_baselines3.common.logger import Logger

import trainer_pb2 as pb
from trainer.known_warnings import hide_known_warnings
from trainer.learner import Figures, Learner, set_seed
from trainer.rollout import to_buffer
from trainer.training import Phases, run_stage

SIZES = {pb.HERO: 3, pb.ENEMY: 4}
ENTROPY, VARIANCE = "train/entropy_loss", "train/explained_variance"


class Spy(Logger):
    """Keeps every value at the moment in which the library records it."""

    def __init__(self):
        super().__init__(None, [])
        self.recorded: list[tuple[str, float]] = []

    def record(self, key, value, exclude=None) -> None:
        if key in (ENTROPY, VARIANCE):
            self.recorded.append((key, float(value)))
        super().record(key, value, exclude)


class Watched(Learner):
    def __init__(self, input_size: int):
        super().__init__(input_size)
        self.spy = Spy()
        self.model.set_logger(self.spy)
        # Of every learning: how many decisions, and the explained variance from the values and returns.
        self.rollouts: list[tuple[int, float]] = []
        train = self.model.train

        def watched_train() -> None:
            buffer = self.model.rollout_buffer
            values, returns = buffer.values.flatten().astype(np.float64), buffer.returns.flatten().astype(np.float64)
            spread = np.var(returns)
            self.rollouts.append((len(returns), 1 - np.var(returns - values) / spread if spread else math.nan))
            train()

        self.model.train = watched_train


class LearnerOfBefore(Learner):
    """learn as it was before feature 0019, word by word. It says nothing of the figures."""

    def learn(self, next_inputs):
        later_values = {
            actor: decision.value for actor, decision in self._pending.items() if decision is not None
        } | self._estimate(next_inputs)
        self._model.rollout_buffer = to_buffer(self._model, self._completed, later_values)
        self._completed = {}
        self.completed_count = 0
        self._model.train()
        # Its memory is needed for the next decisions.
        self._model.rollout_buffer = None
        self.learnings += 1
        return Figures(1, None, None)


class Host:
    """One game with one actor of each side, which all decide in every message. Every input is another one."""

    def __init__(self, steps: int, reward=lambda random: random.uniform(-1, 1), ends: int = 50, seed: int = 1):
        self._random = np.random.default_rng(seed)
        self._reward, self._ends = reward, ends
        self._steps, self._number = steps, 0
        self.sent: list[pb.TrainerMessage] = []
        self.on_sent = lambda: None

    def deciders(self) -> list[pb.Decider]:
        return [pb.Decider(game=0, actor=side, side=side, input=self._random.random(size)) for side, size in SIZES.items()]

    def read(self, expected: str) -> pb.Step:
        self._number += 1
        ended = self._number % self._ends == 0
        completed = [pb.Completed(game=0, actor=side, reward=self._reward(self._random), ended=ended) for side in SIZES]
        return pb.Step(completed=completed, deciders=self.deciders(), finish_stage=self._number == self._steps)

    def send(self, message: pb.TrainerMessage) -> None:
        self.sent.append(message)
        self.on_sent()

    def stage(self, rollout: int, last: int) -> pb.StartStage:
        return pb.StartStage(games=1, rollout_decisions=rollout, min_last_decisions=last, deciders=self.deciders())

    def learned(self) -> list[tuple[int, int, pb.Learned]]:
        """The number of the message, the side and the figures. Checks that they are there exactly when the count rises by 1."""
        found, counts = [], dict.fromkeys(SIZES, 0)
        for number, message in enumerate(self.sent):
            items = message.actions.learnings if message.HasField("actions") else message.stage_models.learnings
            assert [item.side for item in items] == list(SIZES), items
            for item in items:
                assert item.count - counts[item.side] == int(item.HasField("learned")), (number, item)
                counts[item.side] = item.count
                if item.HasField("learned"):
                    found.append((number, item.side, item.learned))
        return found


class LearnedTests(unittest.TestCase):
    def setUp(self):
        hide_known_warnings()
        set_seed(4)

    def test_sides_in_turns_and_at_once_have_the_figures_of_their_own_learnings(self):
        """328 decisions are batches of 256 and 72. In turns a side starts with nothing, so every learning has 328 again."""
        hero, enemy = SIZES
        for per_phase, expected in (
            (None, [(328, hero), (328, enemy), (656, hero), (656, enemy), (756, hero), (756, enemy)]),
            (1, [(328, hero), (656, enemy), (756, hero)]),
            (2, [(328, hero), (656, hero), (756, enemy)]),
        ):
            with self.subTest(per_phase=per_phase):
                learners = {side: Watched(size) for side, size in SIZES.items()}
                host = Host(steps=756)
                phases = Phases(learners, per_phase) if per_phase else None
                run_stage(host, learners, host.stage(rollout=328, last=2), 1, phases)

                found = host.learned()
                self.assertEqual(expected, [(number, side) for number, side, _ in found])
                values = set()
                for side, learner in learners.items():
                    own = [figures for _, other, figures in found if other == side]
                    entropies = [value for name, value in learner.spy.recorded if name == ENTROPY]
                    variances = [value for name, value in learner.spy.recorded if name == VARIANCE]
                    self.assertEqual(len(own), len(learner.rollouts))
                    for figures, entropy, variance, (size, own_variance) in zip(
                            own, entropies, variances, learner.rollouts, strict=True):
                        self.assertEqual(size, figures.decisions)
                        self.assertAlmostEqual(-entropy / 2.1972245773362196, figures.randomness, places=12)
                        self.assertEqual(variance, figures.prediction)
                        self.assertAlmostEqual(own_variance, figures.prediction, places=4)
                        values |= {figures.randomness, figures.prediction}
                self.assertEqual(2 * len(found), len(values), "No two are equal, so none can stand for another one.")
                self.assertEqual([328] * (len(found) - (1 if per_phase else 2)) + [100] * (1 if per_phase else 2),
                                 [figures.decisions for _, _, figures in found])

    def test_equal_logits_and_equal_returns(self):
        """The first learning has only rewards of 0, the second one has others and gets a prediction of its own."""
        learners = {side: Watched(size) for side, size in SIZES.items()}
        for learner in learners.values():
            with torch.no_grad():
                learner.model.policy.action_net.weight.zero_()
                learner.model.policy.action_net.bias.zero_()
        calls = iter(range(10_000))
        # Every episode has one decision, so its return is its reward.
        host = Host(steps=656, reward=lambda random: 0 if next(calls) < 2 * 328 else random.uniform(-1, 1), ends=1)
        run_stage(host, learners, host.stage(rollout=328, last=2), 1)

        found = host.learned()
        self.assertEqual([328, 328, 656, 656], [number for number, _, _ in found])
        for number, _, figures in found:
            self.assertEqual(number == 656, figures.HasField("prediction"))
            self.assertTrue(figures.HasField("randomness"))
        for _, _, figures in found[:2]:
            self.assertAlmostEqual(1, figures.randomness, delta=0.001)

    def test_reading_the_figures_changes_no_action_no_weight_and_no_optimizer(self):
        """Three learnings of each side, compared at every message. On one thread, as AC-7 says."""
        threads = torch.get_num_threads()
        torch.set_num_threads(1)
        self.addCleanup(torch.set_num_threads, threads)
        for per_phase in (None, 1):
            with self.subTest(per_phase=per_phase):
                courses = [self.play(learner, per_phase) for learner in (Learner, LearnerOfBefore)]
                self.assertEqual(len(courses[0]), len(courses[1]))
                for number, (own, other) in enumerate(zip(*courses, strict=True)):
                    self.assertEqual(own.keys(), other.keys())
                    for name, value in own.items():
                        self.assertTrue(np.array_equal(value, other[name]), f"Message {number}, {name}")

    def play(self, create, per_phase: int | None) -> list[dict[str, np.ndarray]]:
        """The state after every message."""
        set_seed(8)
        learners = {side: create(size) for side, size in SIZES.items()}
        steps = 3 * 328 * (2 if per_phase else 1)
        host = Host(steps)
        states: list[dict[str, np.ndarray]] = []

        def keep() -> None:
            counts = tuple(learner.learnings for learner in learners.values())
            state = {"actions": np.array(host.sent[-1].actions.actions), "counts": np.array(counts)}
            # Between the learnings nothing but the random numbers changes.
            if not states or not np.array_equal(states[-1]["counts"], state["counts"]):
                state["random numbers"] = torch.get_rng_state().numpy().copy()
                state["random numbers of numpy"] = np.random.get_state()[1].copy()
                for side, learner in learners.items():
                    policy = learner.model.policy
                    state |= {f"{side} {name}": value.numpy().copy() for name, value in policy.state_dict().items()}
                    for number, own in policy.optimizer.state_dict()["state"].items():
                        state |= {f"{side} optimizer {number} {name}": value.numpy().copy() for name, value in own.items()}
            states.append(state)

        host.on_sent = keep
        run_stage(host, learners, host.stage(rollout=328, last=2), 1, Phases(learners, per_phase) if per_phase else None)
        self.assertEqual({3}, {learner.learnings for learner in learners.values()})
        # Each learning has changed the weights, so the comparison says something.
        changed = [state["1 action_net.weight"] for state in states if "1 action_net.weight" in state]
        self.assertGreaterEqual(len({value.tobytes() for value in changed}), 4)
        return states


if __name__ == "__main__":
    unittest.main()
