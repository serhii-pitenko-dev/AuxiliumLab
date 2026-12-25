"""AC-27: what the library makes of the messages of Host. Two games of prepared messages, played by the real PPO."""

import unittest

import numpy as np
import torch

import trainer_pb2 as pb
from trainer.games import MAX_INPUT, HostGames
from trainer.known_warnings import hide_known_warnings
from trainer.learner import Learner
from trainer.link import MessageError

INPUT_SIZE = 4
STEPS = 6
STEP_PENALTY = -0.125
EXIT_REWARD = 0.875
LAST_INPUT_OF_EXIT = [0.91] * INPUT_SIZE
LAST_INPUT_OF_TURN_LIMIT = [0.92] * INPUT_SIZE


class PreparedHost:
    """Gives the prepared steps one after another and keeps what was sent."""

    def __init__(self, steps: list[pb.Step]):
        self._steps = iter(steps)
        self.sent: list[pb.TrainerMessage] = []

    def read(self, expected: str) -> pb.Step:
        assert expected == "step", expected
        return next(self._steps)

    def send(self, message: pb.TrainerMessage) -> None:
        self.sent.append(message)


def input_of(step: int, game: int) -> list[float]:
    return [step / 100 + game / 10 + place / 1000 for place in range(INPUT_SIZE)]


def ordinary_step(number: int) -> pb.Step:
    return pb.Step(
        inputs=input_of(number, 0) + input_of(number, 1),
        rewards=[STEP_PENALTY, STEP_PENALTY],
        ended=[False, False],
    )


def prepared_steps(count: int) -> list[pb.Step]:
    """Game 0 reaches the exit with step 3, game 1 comes to its turn limit with step 5."""
    steps = [ordinary_step(number) for number in range(1, count + 1)]
    steps[2].rewards[0] = EXIT_REWARD
    steps[2].ended[0] = True
    steps[2].last_inputs.extend(LAST_INPUT_OF_EXIT)
    steps[4].ended[1] = True
    steps[4].last_inputs.extend(LAST_INPUT_OF_TURN_LIMIT)
    return steps


def games_of(host: PreparedHost) -> HostGames:
    return HostGames(host, 2, STEPS, INPUT_SIZE, input_of(0, 0) + input_of(0, 1))


class EndsOfEpisodesTests(unittest.TestCase):
    def setUp(self):
        hide_known_warnings()
        self.host = PreparedHost(prepared_steps(2 * STEPS))
        self.learner = Learner(games_of(self.host), seed=1)
        self.learner.play_rollout()
        self.buffer = self.learner.model.rollout_buffer

    def test_both_ends_are_reported_as_real_with_their_own_last_input(self):
        games = games_of(PreparedHost(prepared_steps(STEPS)))
        results = [games.step(np.zeros(2, dtype=np.int64)) for _ in range(STEPS)]

        for number, game, last_input in ((3, 0, LAST_INPUT_OF_EXIT), (5, 1, LAST_INPUT_OF_TURN_LIMIT)):
            inputs, _, ended, infos = results[number - 1]
            self.assertEqual([place == game for place in range(2)], ended.tolist())
            self.assertIs(infos[game]["TimeLimit.truncated"], False)
            np.testing.assert_array_equal(np.float32(last_input), infos[game]["terminal_observation"])
            np.testing.assert_array_equal(np.float32(input_of(number, game)), inputs[game])
            self.assertEqual({}, infos[1 - game])
        for number in (1, 2, 4, 6):
            _, _, ended, infos = results[number - 1]
            self.assertFalse(ended.any())
            self.assertEqual([{}, {}], infos)

    def test_two_games_that_end_in_one_step_get_their_last_inputs_in_order(self):
        step = ordinary_step(1)
        step.ended[:] = [True, True]
        step.last_inputs.extend(LAST_INPUT_OF_EXIT + LAST_INPUT_OF_TURN_LIMIT)
        _, _, _, infos = games_of(PreparedHost([step])).step(np.zeros(2, dtype=np.int64))
        np.testing.assert_array_equal(np.float32(LAST_INPUT_OF_EXIT), infos[0]["terminal_observation"])
        np.testing.assert_array_equal(np.float32(LAST_INPUT_OF_TURN_LIMIT), infos[1]["terminal_observation"])

    def test_nothing_is_added_for_the_time_after_an_end(self):
        expected = np.full((STEPS, 2), STEP_PENALTY, dtype=np.float32)
        expected[2, 0] = EXIT_REWARD
        np.testing.assert_array_equal(expected, self.buffer.rewards)
        # What the learning aims at in the last step of an episode is its reward alone.
        self.assertAlmostEqual(EXIT_REWARD, float(self.buffer.returns[2, 0]), places=5)
        self.assertAlmostEqual(STEP_PENALTY, float(self.buffer.returns[4, 1]), places=5)

    def test_the_next_episode_starts_with_its_first_input(self):
        starts = np.zeros((STEPS, 2))
        starts[0] = 1
        starts[3, 0] = 1
        starts[5, 1] = 1
        np.testing.assert_array_equal(starts, self.buffer.episode_starts)
        np.testing.assert_array_equal(np.float32(input_of(3, 0)), self.buffer.observations[3, 0])
        np.testing.assert_array_equal(np.float32(input_of(5, 1)), self.buffer.observations[5, 1])
        for last_input in (LAST_INPUT_OF_EXIT, LAST_INPUT_OF_TURN_LIMIT):
            self.assertFalse((self.buffer.observations == np.float32(last_input)).all(axis=2).any())

    def test_an_episode_cut_by_the_end_of_a_rollout_goes_on(self):
        model = self.learner.model
        with torch.no_grad():
            expected_later = model.policy.predict_values(
                torch.tensor([input_of(STEPS, 0), input_of(STEPS, 1)])).flatten().numpy()
        # The last step of the rollout counts what is expected after it, so the episodes have not ended.
        np.testing.assert_allclose(STEP_PENALTY + model.gamma * expected_later, self.buffer.returns[-1], rtol=1e-4)

        self.learner.learn()
        self.learner.play_rollout()
        self.assertEqual([0, 0], self.buffer.episode_starts[0].tolist())
        np.testing.assert_array_equal(np.float32(input_of(STEPS, 0)), self.buffer.observations[0, 0])

    def test_the_width_of_a_map_above_100_reaches_the_library_unchanged(self):
        first = [1.01, 1.5, 0, 1] * 2
        steps = prepared_steps(STEPS)
        steps[1].inputs[:] = [1.5, 1.01, 0, 1] * 2
        steps[2].last_inputs[:] = [1.5] * INPUT_SIZE
        games = HostGames(PreparedHost(steps), 2, STEPS, INPUT_SIZE, first)
        self.assertEqual(1.5, MAX_INPUT)
        for number in (1.01, 1.5):
            self.assertTrue(games.observation_space.contains(np.full(INPUT_SIZE, number, dtype=np.float32)))

        learner = Learner(games, seed=1)
        learner.play_rollout()
        observations = learner.model.rollout_buffer.observations
        np.testing.assert_array_equal(np.float32(first[:INPUT_SIZE]), observations[0, 0])
        np.testing.assert_array_equal(np.float32([1.5, 1.01, 0, 1]), observations[2, 1])

    def test_a_width_above_1_is_the_same_number_for_the_model_in_every_place_of_an_episode(self):
        """Spec 0015, AC-13: maps with the widths 101 and 150, as the first, a middle and the last input."""
        for width in (1.01, 1.5):
            with self.subTest(width=width):
                wide = [0.5, 0.25, width, 1]
                steps = prepared_steps(STEPS)
                steps[1].inputs[:INPUT_SIZE] = wide
                steps[2].last_inputs[:] = wide
                # Game 1 is still in its first episode here, and game 0 starts its second one with it.
                steps[2].inputs[:] = wide * 2
                games = HostGames(PreparedHost(steps), 2, STEPS, INPUT_SIZE, wide * 2)
                self.assertTrue(games.observation_space.contains(np.float32(wide)))
                self.assertFalse(games.observation_space.contains(np.float32([0.5, 0.25, 1.51, 1])))
                infos = []
                step_wait = games.step_wait

                def keep_infos():
                    result = step_wait()
                    infos.append(result[3])
                    return result

                games.step_wait = keep_infos
                learner = Learner(games, seed=1)
                seen = []
                learner.model.policy.register_forward_pre_hook(lambda _, given: seen.append(given[0].numpy().copy()))

                learner.play_rollout()

                expected = np.float32(wide)
                for step, game in ((0, 0), (0, 1), (2, 0), (3, 0), (3, 1)):
                    np.testing.assert_array_equal(expected, seen[step][game])
                    np.testing.assert_array_equal(expected, learner.model.rollout_buffer.observations[step, game])
                np.testing.assert_array_equal(expected, infos[2][0]["terminal_observation"])
                learner.learn()

    def test_actions_have_the_numbers_of_actor_action(self):
        games = games_of(self.host)
        self.host.sent.clear()
        games.step_async(np.array([0, 8]))
        self.assertEqual([1, 9], list(self.host.sent[0].actions.actions))


class WrongMessagesTests(unittest.TestCase):
    def assert_refused(self, text: str, change):
        step = ordinary_step(1)
        change(step)
        with self.assertRaisesRegex(MessageError, text):
            games_of(PreparedHost([step])).step(np.zeros(2, dtype=np.int64))

    def test_wrong_sizes_and_a_wrong_end_of_a_stage_are_named(self):
        self.assert_refused(r"step\.inputs has 7 values, expected are 8 \(2 games x 4\)", lambda step: step.inputs.pop())
        self.assert_refused(r"step\.rewards has 3 values, expected are 2", lambda step: step.rewards.append(0))
        self.assert_refused(r"step\.ended has 1 values, expected are 2", lambda step: step.ended.pop())
        self.assert_refused(r"step\.last_inputs has 4 values, expected are 0", lambda step: step.last_inputs.extend([0] * 4))
        self.assert_refused(r"finish_stage is set in step 1 of a rollout of 6", lambda step: setattr(step, "finish_stage", True))

        def end_without_last_input(step):
            step.ended[1] = True
        self.assert_refused(r"step\.last_inputs has 0 values, expected are 4", end_without_last_input)

    def test_first_inputs_of_a_stage_are_checked(self):
        with self.assertRaisesRegex(MessageError, r"start_stage\.inputs has 5 values, expected are 8"):
            HostGames(PreparedHost([]), 2, STEPS, INPUT_SIZE, [0] * 5)
