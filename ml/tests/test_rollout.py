"""What the library learns from: prepared messages of Host, the real PPO, and an own calculation of the advantages."""

import copy
import unittest
import warnings

import gymnasium
import numpy as np
import torch
from stable_baselines3 import PPO
from stable_baselines3.common.policies import ActorCriticPolicy
from stable_baselines3.common.vec_env import DummyVecEnv

import trainer_pb2 as pb
from trainer.known_warnings import hide_known_warnings
from trainer.learner import BATCH_SIZE, MAX_INPUT, Learner, set_seed
from trainer.link import MessageError
from trainer.training import run_stage

SIZE = 4
STEP_PENALTY = -0.125
EXIT_REWARD = 0.875


class PreparedHost:
    """Gives the prepared steps one after another and keeps what was sent."""

    def __init__(self, *steps: pb.Step):
        self._steps = iter(steps)
        self.sent: list[pb.TrainerMessage] = []

    def read(self, expected: str) -> pb.Step:
        assert expected == "step", expected
        return next(self._steps)

    def send(self, message: pb.TrainerMessage) -> None:
        self.sent.append(message)


class WatchedLearner(Learner):
    """Keeps what the library got: a copy of the arrays of every learning, and the weights before it."""

    def __init__(self, input_size: int = SIZE):
        super().__init__(input_size)
        self.rollouts: list[dict[str, np.ndarray]] = []
        self.weights_before: list[dict[str, torch.Tensor]] = []
        train = self.model.train

        def watched_train() -> None:
            buffer = self.model.rollout_buffer
            assert buffer.full
            self.rollouts.append({
                name: getattr(buffer, name)[:, 0].copy()
                for name in ("observations", "actions", "rewards", "values", "log_probs", "advantages", "returns")
            })
            self.weights_before.append(copy.deepcopy(self.model.policy.state_dict()))
            train()

        self.model.train = watched_train

    def value_of(self, own_input: list[float], weights: dict[str, torch.Tensor]) -> float:
        with torch.no_grad():
            return float(policy_with(weights, self.input_size).predict_values(torch.tensor([own_input])))


def policy_with(weights: dict[str, torch.Tensor], input_size: int = SIZE) -> ActorCriticPolicy:
    policy = Learner(input_size).model.policy
    policy.load_state_dict(weights)
    return policy


def input_of(number: float, size: int = SIZE) -> list[float]:
    """Every decision of a test has its own number, so it is found again in the buffer."""
    return [number] + [place / 10 for place in range(1, size)]


def decider(game: int, number: float, actor: int = 1, side: int = pb.HERO, size: int = SIZE) -> pb.Decider:
    return pb.Decider(game=game, actor=actor, side=side, input=input_of(number, size))


def completed(game: int, reward: float, ended: bool = False, actor: int = 1) -> pb.Completed:
    return pb.Completed(game=game, actor=actor, reward=reward, ended=ended)


def stage_of(*deciders: pb.Decider, games: int = 2, rollout: int = 1000, last: int = 2) -> pb.StartStage:
    return pb.StartStage(games=games, rollout_decisions=rollout, min_last_decisions=last, deciders=deciders)


def advantages_of(rewards: list[float], values: list[float], later_value: float) -> list[float]:
    """From the definition: the sum of all later errors, each 0.99 x 0.95 less than the one before."""
    following = [*values[1:], later_value]
    errors = [reward + 0.99 * after - value for reward, value, after in zip(rewards, values, following, strict=True)]
    return [sum((0.99 * 0.95) ** (later - first) * errors[later] for later in range(first, len(errors)))
            for first in range(len(errors))]


class RolloutTests(unittest.TestCase):
    def setUp(self):
        hide_known_warnings()
        set_seed(1)
        self.learner = WatchedLearner()

    def play(self, stage: pb.StartStage, *steps: pb.Step) -> PreparedHost:
        host = PreparedHost(*steps)
        run_stage(host, {pb.HERO: self.learner}, stage, 1)
        return host

    def assert_part(self, rollout: dict, places: slice, numbers: list, rewards: list, later_value: float) -> None:
        """One uninterrupted part of an episode in the buffer."""
        np.testing.assert_array_equal(np.float32([input_of(number) for number in numbers]), rollout["observations"][places])
        np.testing.assert_array_equal(np.float32(rewards), rollout["rewards"][places])
        values = rollout["values"][places].tolist()
        expected = advantages_of(rewards, values, later_value)
        np.testing.assert_allclose(rollout["advantages"][places], expected, rtol=1e-4, atol=1e-6)
        np.testing.assert_allclose(rollout["returns"][places], np.add(expected, values), rtol=1e-4, atol=1e-6)

    def test_nothing_is_expected_after_an_end_and_the_next_input_after_a_cut(self):
        """Game 0 reaches the exit with its second step, game 1 its turn limit with its third."""
        self.play(
            stage_of(decider(0, 0.01), decider(1, 0.11), rollout=8, last=8),
            pb.Step(completed=[completed(0, STEP_PENALTY), completed(1, STEP_PENALTY)],
                    deciders=[decider(0, 0.02), decider(1, 0.12)]),
            pb.Step(completed=[completed(0, EXIT_REWARD, ended=True), completed(1, STEP_PENALTY)],
                    deciders=[decider(0, 0.03), decider(1, 0.13)]),
            pb.Step(completed=[completed(0, STEP_PENALTY), completed(1, STEP_PENALTY, ended=True)],
                    deciders=[decider(0, 0.04), decider(1, 0.14)]),
            pb.Step(completed=[completed(0, STEP_PENALTY), completed(1, STEP_PENALTY)],
                    deciders=[decider(0, 0.05), decider(1, 0.15)], finish_stage=True),
        )
        rollout, = self.learner.rollouts
        weights, = self.learner.weights_before
        self.assertEqual((8, SIZE), rollout["observations"].shape)
        self.assert_part(rollout, slice(0, 2), [0.01, 0.02], [STEP_PENALTY, EXIT_REWARD], 0)
        self.assert_part(
            rollout, slice(2, 4), [0.03, 0.04], [STEP_PENALTY] * 2, self.learner.value_of(input_of(0.05), weights))
        self.assert_part(rollout, slice(4, 7), [0.11, 0.12, 0.13], [STEP_PENALTY] * 3, 0)
        self.assert_part(rollout, slice(7, 8), [0.14], [STEP_PENALTY], self.learner.value_of(input_of(0.15), weights))
        # What the learning aims at in the last step of an episode is its reward alone.
        self.assertAlmostEqual(EXIT_REWARD, float(rollout["returns"][1]), places=5)

    def test_pending_decision_goes_over_the_cut_with_its_old_value(self):
        """The actor of game 0 waits while that of game 1 fills the rollout."""
        steps = [pb.Step(completed=[completed(0, 0.5), completed(1, 0.25)], deciders=[decider(0, 0.02), decider(1, 0.12)])]
        steps += [pb.Step(completed=[completed(1, 0.25)], deciders=[decider(1, 0.12 + number / 100)]) for number in (1, 2)]
        steps += [
            pb.Step(completed=[completed(0, 0.75, ended=True)], deciders=[decider(0, 0.03)]),
            pb.Step(completed=[completed(0, -1, ended=True), completed(1, 1, ended=True)], finish_stage=True),
        ]
        self.play(stage_of(decider(0, 0.01), decider(1, 0.11), rollout=4), *steps)

        first, second = self.learner.rollouts
        before, after = self.learner.weights_before
        old_value = self.learner.value_of(input_of(0.02), before)
        self.assert_part(first, slice(0, 1), [0.01], [0.5], old_value)
        self.assert_part(
            first, slice(1, 4), [0.11, 0.12, 0.13], [0.25] * 3, self.learner.value_of(input_of(0.14), before))
        # The first learning changed the weights, but not what the pending decision has kept.
        self.assertNotAlmostEqual(old_value, self.learner.value_of(input_of(0.02), after), places=5)
        self.assertAlmostEqual(old_value, float(second["values"][0]), places=5)
        self.assert_part(second, slice(0, 1), [0.02], [0.75], 0)
        # Chosen after the learning, with the new weights.
        self.assertAlmostEqual(self.learner.value_of(input_of(0.14), after), float(second["values"][2]), places=5)
        self.assert_part(second, slice(1, 2), [0.03], [-1], 0)
        self.assert_part(second, slice(2, 3), [0.14], [1], 0)

    def test_one_message_with_decisions_of_several_actors_goes_above_the_size(self):
        """Three actors of one game take turns; its end completes the decisions of all of them. All of them are learned from."""
        host = self.play(
            stage_of(decider(0, 0.01, actor=7), games=1, rollout=3),
            pb.Step(completed=[completed(0, 0.1, actor=7)], deciders=[decider(0, 0.02, actor=7)]),
            pb.Step(deciders=[decider(0, 0.03, actor=8)]),
            pb.Step(deciders=[decider(0, 0.04, actor=9)]),
            pb.Step(completed=[completed(0, 1.2, True, 9), completed(0, 1, True, 7), completed(0, 1.1, True, 8)],
                    deciders=[decider(0, 0.05, actor=7)]),
            pb.Step(completed=[completed(0, 0, actor=7)], deciders=[decider(0, 0.06, actor=7)], finish_stage=True),
        )
        rollout, = self.learner.rollouts
        self.assertEqual(4, len(rollout["rewards"]))
        self.assert_part(rollout, slice(0, 2), [0.01, 0.02], [0.1, 1], 0)
        self.assert_part(rollout, slice(2, 3), [0.03], [1.1], 0)
        self.assert_part(rollout, slice(3, 4), [0.04], [1.2], 0)
        self.assertEqual([0, 0, 0, 0, 1], [message.actions.learnings[0].count for message in host.sent[:-1]])
        self.assertEqual([1], [item.count for item in host.sent[-1].stage_models.learnings])

    def test_actions_and_probabilities_are_those_that_were_sent(self):
        host = self.play(
            stage_of(*[decider(game, game / 100) for game in range(50)], games=50),
            pb.Step(completed=[completed(game, 0, ended=True) for game in range(50)], finish_stage=True),
        )
        rollout, = self.learner.rollouts
        sent = list(host.sent[0].actions.actions)
        self.assertEqual([int(action) + 1 for action in rollout["actions"][:, 0]], sent)
        self.assertTrue(set(sent) <= set(range(1, 10)))
        self.assertGreater(len(set(sent)), 4)
        policy = policy_with(self.learner.weights_before[0])
        with torch.no_grad():
            _, expected, _ = policy.evaluate_actions(
                torch.from_numpy(rollout["observations"]), torch.from_numpy(rollout["actions"][:, 0]))
        np.testing.assert_allclose(expected.numpy(), rollout["log_probs"], rtol=1e-5)

    def test_message_without_deciders_has_an_empty_answer(self):
        host = self.play(
            stage_of(),
            pb.Step(),
            pb.Step(deciders=[decider(1, 0.01)]),
            pb.Step(completed=[completed(1, 1, ended=True)]),
            pb.Step(finish_stage=True),
        )
        self.assertEqual([0, 0, 1, 0], [len(message.actions.actions) for message in host.sent[:-1]])
        self.assertEqual("stage_models", host.sent[-1].WhichOneof("message"))
        # One decision is too few, and a model comes also from a side that has never learned.
        self.assertEqual([], self.learner.rollouts)
        model, = host.sent[-1].stage_models.models
        self.assertEqual(pb.HERO, model.side)
        self.assertGreater(len(model.onnx), 0)

    def test_end_of_a_stage_learns_only_from_enough_decisions(self):
        for count, learnings in ((255, 0), (256, 1), (257, 1)):
            with self.subTest(count):
                self.learner = WatchedLearner()
                weights = copy.deepcopy(self.learner.model.policy.state_dict())
                numbers = [number / 1000 for number in range(1, count + 1)]
                ask = pb.Step(completed=[completed(0, 0)], deciders=[decider(0, 0)])
                steps = [copy.deepcopy(ask) for _ in range(count)]
                for step, number in zip(steps, numbers[1:]):
                    step.deciders[0].input[0] = number
                steps[-1].finish_stage = True
                self.play(stage_of(decider(0, numbers[0]), rollout=8192, last=256), *steps)

                self.assertEqual([count] * learnings, [len(rollout["rewards"]) for rollout in self.learner.rollouts])
                is_same = all(torch.equal(weights[name], now) for name, now in self.learner.model.policy.state_dict().items())
                self.assertEqual(learnings == 0, is_same)

                # What was left is not in the next stage, neither completed nor pending.
                self.play(
                    stage_of(decider(0, 0.7)),
                    pb.Step(completed=[completed(0, 0, ended=True)], deciders=[decider(0, 0.8)]),
                    pb.Step(completed=[completed(0, 0, ended=True)], finish_stage=True),
                )
                np.testing.assert_array_equal(np.float32([0.7, 0.8]), self.learner.rollouts[-1]["observations"][:, 0])

    def test_two_sides_learn_each_from_its_own_decisions(self):
        """With unequal inputs. Actor 1 is the hero, actor 5 the enemy."""
        enemy = WatchedLearner(6)
        host = PreparedHost(
            pb.Step(deciders=[decider(0, 0.02, actor=5, side=pb.ENEMY, size=6)]),
            pb.Step(completed=[completed(0, -1, True), completed(0, 1.2, True, 5)],
                    deciders=[decider(0, 0.03), decider(1, 0.04, actor=5, side=pb.ENEMY, size=6)]),
            pb.Step(completed=[completed(0, 0.5, True), completed(1, 0.25, actor=5)],
                    deciders=[decider(1, 0.05, actor=5, side=pb.ENEMY, size=6)], finish_stage=True),
        )
        run_stage(host, {pb.HERO: self.learner, pb.ENEMY: enemy}, stage_of(decider(0, 0.01)), 1)

        np.testing.assert_array_equal(np.float32([-1, 0.5]), self.learner.rollouts[0]["rewards"])
        np.testing.assert_array_equal(np.float32([1.2, 0.25]), enemy.rollouts[0]["rewards"])
        np.testing.assert_array_equal(np.float32([input_of(0.02, 6), input_of(0.04, 6)]), enemy.rollouts[0]["observations"])
        self.assertEqual([pb.HERO, pb.ENEMY], [model.side for model in host.sent[-1].stage_models.models])

    def test_every_reward_is_in_the_buffer_as_it_was_sent(self):
        """Spec 0023, AC-18: a hit into a wall can cost less than the share of a step. Each decision has a number and a reward of
        its own, in two games whose actors have the same ids. The buffer has exactly the 32-bit number of the message."""
        enemy = WatchedLearner(6)
        sides = {1: pb.HERO, 5: pb.ENEMY, 6: pb.ENEMY}
        prices = [-0.0001, -0.005, -1, 0]
        open_decisions: dict[tuple[int, int], float] = {}
        expected: dict[int, dict[np.float32, np.float32]] = {pb.HERO: {}, pb.ENEMY: {}}
        made = 0

        def decide(game: int, actor: int) -> pb.Decider:
            nonlocal made
            made += 1
            open_decisions[game, actor] = made / 100
            return decider(game, made / 100, actor, sides[actor], SIZE if sides[actor] == pb.HERO else 6)

        def complete(game: int, actor: int, end: float | None = None) -> pb.Completed:
            number = open_decisions.pop((game, actor))
            count = round(number * 100)
            reward = -0.75 / 60 * (count % 3) + prices[count % 4] + (end or 0)
            expected[sides[actor]][np.float32(number)] = np.float32(reward)
            return completed(game, reward, end is not None, actor)

        stage = stage_of(decide(0, 1), decide(1, 1))
        steps = []
        for actor in [5, 6, 1] * 8:
            ends = [complete(game, actor) for game in range(2) if (game, actor) in open_decisions]
            steps.append(pb.Step(completed=ends, deciders=[decide(game, actor) for game in range(2)]))
        steps.append(pb.Step(
            completed=[complete(game, actor, end=1.5) for game, actor in list(open_decisions)], finish_stage=True))
        # Over the wire, as from Host.
        host = PreparedHost(*[pb.Step.FromString(step.SerializeToString()) for step in steps])
        run_stage(host, {pb.HERO: self.learner, pb.ENEMY: enemy}, stage, 1)

        for side, learner in ((pb.HERO, self.learner), (pb.ENEMY, enemy)):
            rollout, = learner.rollouts
            self.assertEqual(np.float32, rollout["rewards"].dtype)
            actual = dict(zip(rollout["observations"][:, 0].tolist(), rollout["rewards"].tolist(), strict=True))
            self.assertEqual({float(number): float(reward) for number, reward in expected[side].items()}, actual)
        self.assertEqual(made, len(expected[pb.HERO]) + len(expected[pb.ENEMY]))

    def test_width_of_a_map_above_100_reaches_the_library_unchanged(self):
        """Spec 0015, AC-13: maps with the widths 101 and 150, as the first and a later input and at a cut."""
        self.assertEqual(1.5, MAX_INPUT)
        for width in (1.01, 1.5):
            with self.subTest(width=width):
                self.learner = WatchedLearner()
                space = self.learner.model.observation_space
                self.assertTrue(space.contains(np.float32(input_of(width))))
                self.assertFalse(space.contains(np.float32(input_of(1.51))))
                self.play(
                    stage_of(decider(0, width), rollout=2),
                    pb.Step(completed=[completed(0, 0)], deciders=[decider(0, width)]),
                    pb.Step(completed=[completed(0, 0)], deciders=[decider(0, width)], finish_stage=True),
                )
                rollout, = self.learner.rollouts
                later_value = self.learner.value_of(input_of(width), self.learner.weights_before[0])
                self.assert_part(rollout, slice(0, 2), [width, width], [0, 0], later_value)


class PlannedGame(gymnasium.Env):
    """The same game for the library and for the messages: the inputs are fixed, the reward follows from the action."""

    observation_space = gymnasium.spaces.Box(0, MAX_INPUT, (SIZE,), np.float32)
    action_space = gymnasium.spaces.Discrete(9)

    def __init__(self, number: int):
        self._random = np.random.default_rng(number)

    def reset(self, *, seed=None, options=None):
        return self._random.random(SIZE, dtype=np.float32), {}

    def step(self, action):
        ended = self._random.random() < 0.1
        return self._random.random(SIZE, dtype=np.float32), float(action) / 8 - 0.5, ended, False, {}


class SameAsTheLibraryTests(unittest.TestCase):
    """One actor in every game that acts in every step, as the hero without enemies: then collect_rollouts of the library can
    do the same. Weights that are equal bit by bit mean the same decisions, advantages and batches."""

    def setUp(self):
        hide_known_warnings()

    def test_learning_is_that_of_collect_rollouts(self):
        for games, steps in ((8, 64), (3, 90), (1, 300)):
            with self.subTest(games=games, steps=steps):
                set_seed(5)
                with warnings.catch_warnings():
                    # The last batch of a rollout can be smaller than the others (spec 0013, requirement 5).
                    warnings.filterwarnings("ignore", message="You have specified a mini-batch size of")
                    expected = PPO("MlpPolicy", self._vectorized(games), n_steps=steps, batch_size=BATCH_SIZE, device="cpu")
                _, callback = expected._setup_learn(total_timesteps=2**62)
                for _ in range(3):
                    expected.collect_rollouts(expected.env, callback, expected.rollout_buffer, n_rollout_steps=steps)
                    expected.train()

                set_seed(5)
                learner = Learner(SIZE)
                host = _PlannedHost(games, last_step=3 * steps)
                run_stage(host, {pb.HERO: learner}, host.start_stage(games * steps), 1)

                self.assertEqual(3, learner.learnings)
                self.assert_same(expected.policy.state_dict(), learner.model.policy.state_dict())
                for own, other in zip(expected.policy.optimizer.state_dict()["state"].values(),
                                      learner.model.policy.optimizer.state_dict()["state"].values(), strict=True):
                    self.assert_same(own, other)

    @staticmethod
    def _vectorized(games: int):
        return DummyVecEnv([lambda number=number: PlannedGame(number) for number in range(games)])

    def assert_same(self, expected: dict, actual: dict) -> None:
        self.assertEqual(expected.keys(), actual.keys())
        for name, value in expected.items():
            self.assertTrue(torch.equal(value, actual[name]), name)


class _PlannedHost:
    def __init__(self, games: int, last_step: int):
        self._games = [PlannedGame(number) for number in range(games)]
        self._inputs = [game.reset()[0] for game in self._games]
        self._steps_left = last_step
        self._actions: list[int] = []

    def start_stage(self, size: int) -> pb.StartStage:
        return pb.StartStage(
            games=len(self._games), rollout_decisions=size, min_last_decisions=size, deciders=self._deciders())

    def send(self, message: pb.TrainerMessage) -> None:
        self._actions = list(message.actions.actions)

    def read(self, expected: str) -> pb.Step:
        self._steps_left -= 1
        ends = []
        for number, game in enumerate(self._games):
            self._inputs[number], reward, ended, _, _ = game.step(self._actions[number] - 1)
            if ended:
                self._inputs[number], _ = game.reset()
            ends.append(completed(number, reward, ended))
        return pb.Step(completed=ends, deciders=self._deciders(), finish_stage=self._steps_left == 0)

    def _deciders(self) -> list[pb.Decider]:
        return [pb.Decider(game=number, actor=1, side=pb.HERO, input=own.tolist()) for number, own in enumerate(self._inputs)]


class WrongMessagesTests(unittest.TestCase):
    def setUp(self):
        hide_known_warnings()

    def assert_refused(self, text: str, stage: pb.StartStage, *steps: pb.Step) -> None:
        with self.subTest(text), self.assertRaisesRegex(MessageError, text):
            run_stage(PreparedHost(*steps), {pb.HERO: Learner(SIZE)}, stage, 1)

    def test_wrong_stages_and_deciders_are_named(self):
        self.assert_refused("start_stage has 0 games", stage_of(games=0))
        for rollout, last in ((1, 1), (8, 1), (8, 9), (8, 0)):
            self.assert_refused(f"has {rollout} rollout_decisions and {last} min_last", stage_of(rollout=rollout, last=last))
        self.assert_refused("start_stage.deciders has actor 1 of game 2, but the stage has 2 games", stage_of(decider(2, 0)))
        self.assert_refused("start_stage.deciders has actor 1 of game -1", stage_of(decider(-1, 0)))
        self.assert_refused("actor 1 of game 0 of the side ENEMY, which does not learn", stage_of(decider(0, 0, side=pb.ENEMY)))
        self.assert_refused("of the side 7, which does not learn", stage_of(decider(0, 0, side=7)))
        self.assert_refused("start_stage.deciders has actor 1 of game 0 twice", stage_of(decider(0, 0), decider(0, 0)))
        self.assert_refused("input of 3 numbers for actor 1 of game 1, expected are 4", stage_of(decider(1, 0, size=3)))
        self.assert_refused("step.deciders has an input of 5 numbers", stage_of(), pb.Step(deciders=[decider(1, 0, size=5)]))

    def test_every_decision_is_completed_exactly_once(self):
        first = stage_of(decider(0, 0))
        self.assert_refused(
            "step.completed has actor 1 of game 1, which has no pending decision", first, pb.Step(completed=[completed(1, 0)]))
        self.assert_refused(
            "step.completed has actor 2 of game 0, which has no", first, pb.Step(completed=[completed(0, 0, actor=2)]))
        self.assert_refused(
            "actor 1 of game 0, which has no", first, pb.Step(completed=[completed(0, 0, ended=True), completed(0, 0, ended=True)]))
        self.assert_refused(
            "actor 1 of game 0, whose last decision is not completed", first, pb.Step(deciders=[decider(0, 0)]))
        self.assert_refused(
            "actor 1 of game 0 without the end of its episode, but it is not in step.deciders",
            first, pb.Step(completed=[completed(0, 0)]))
        self.assert_refused(
            "ends the episode of game 0 without the pending decision of actor 1 of game 0", first,
            pb.Step(deciders=[decider(0, 0, actor=2)]), pb.Step(completed=[completed(0, 0, True, 2)]))
