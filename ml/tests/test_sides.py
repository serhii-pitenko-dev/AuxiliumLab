"""Spec 0014, AC-15: both sides and several enemies in long exchanges. Everything that the library learns from is calculated here
a second time, from the messages and the weights alone."""

import math
import random
import unittest
from collections import deque
from dataclasses import dataclass

import numpy as np
import onnx
import torch
from onnx.reference import ReferenceEvaluator

import trainer_pb2 as pb
from trainer.known_warnings import hide_known_warnings
from trainer.learner import Learner, set_seed
from trainer.training import Phases, run_stage

GAMMA = 0.99
LAMBDA = 0.95

# Unequal, so that no side can get what belongs to the other.
SIZES = {pb.HERO: 5, pb.ENEMY: 7}
HERO = 1


def weights_of(learner: Learner) -> dict[str, np.ndarray]:
    return {name: value.numpy().copy() for name, value in learner.model.policy.state_dict().items()}


def state_of(learner: Learner) -> dict[str, np.ndarray]:
    """Weights and optimizer."""
    optimizer = learner.model.policy.optimizer.state_dict()["state"]
    return weights_of(learner) | {
        f"optimizer {number} {name}": value.numpy().copy() for number, own in optimizer.items() for name, value in own.items()}


def is_same(first: dict[str, np.ndarray], second: dict[str, np.ndarray]) -> bool:
    return first.keys() == second.keys() and all(np.array_equal(first[name], second[name]) for name in first)


def outputs(weights: dict[str, np.ndarray], own_input: list[float]) -> tuple[np.ndarray, float]:
    """The network of spec 0013 by hand: two layers of 64 with tanh for the actions, two others for the value."""
    def run(net: str, last: str) -> np.ndarray:
        numbers = np.array(own_input, dtype=np.float32)
        for layer in (0, 2):
            numbers = np.tanh(weights[f"mlp_extractor.{net}.{layer}.weight"] @ numbers + weights[f"mlp_extractor.{net}.{layer}.bias"])
        return weights[f"{last}.weight"] @ numbers + weights[f"{last}.bias"]

    logits = run("policy_net", "action_net").astype(np.float64)
    return logits - math.log(np.exp(logits).sum()), float(run("value_net", "value_net")[0])


@dataclass
class Made:
    """One decision as the test knows it."""

    side: int
    actor: tuple[int, int]
    input: list[float]
    weights: dict[str, np.ndarray]
    action: int = 0
    reward: float = 0.0
    ended: bool = False

    # When the sides take turns: the phase in which it was made. None: its side was waiting then.
    phase: int | None = None


@dataclass
class Learning:
    side: int
    rollout: dict[str, np.ndarray]
    before: dict[str, np.ndarray]


class Watched(Learner):
    """Writes every learning into a list that both sides share, so it has their order too."""

    def __init__(self, side: int, learnings: list[Learning], input_size: int | None = None):
        super().__init__(input_size or SIZES[side])
        train = self.model.train

        def watched_train() -> None:
            buffer = self.model.rollout_buffer
            learnings.append(Learning(side, {
                name: getattr(buffer, name)[:, 0].copy()
                for name in ("observations", "actions", "rewards", "values", "log_probs", "advantages", "returns")
            }, weights_of(self)))
            train()

        self.model.train = watched_train


class Turns:
    """Requirements 15 and 18: whose turn it is follows from the number of all learnings of the training."""

    def __init__(self, learnings_per_phase: int):
        self._learnings_per_phase = learnings_per_phase
        self.learnings = 0
        # Decisions that a message has completed and nobody may learn from, by the reason.
        self.dropped = {"made while waiting": 0, "pending at a change": 0}

    @property
    def phase(self) -> int:
        return self.learnings // self._learnings_per_phase

    @property
    def side(self) -> int:
        return (pb.HERO, pb.ENEMY)[self.phase % 2]


class Games:
    """Plays Host: in every game the hero acts twice, then each of the enemies once. Rewards and ends come by chance. It keeps
    every decision and calculates at every message which side has to learn from which decisions."""

    def __init__(self, learners: dict[int, Learner], watched: list[Learning], games: int, enemies: int, rollout: int, steps: int,
                 last: int = 256, seed: int = 3, turns: Turns | None = None):
        self._learners = learners
        self._sides_in_turns = turns
        self._states = {side: state_of(learner) for side, learner in learners.items()}
        self._watched = watched
        self._random = random.Random(seed)
        self._order = [HERO, HERO] + [HERO + 1 + number for number in range(enemies)]
        self._turns = {game: deque(self._order) for game in range(games)}
        self._rollout, self._last, self._steps_left = rollout, last, steps
        self._number = 0
        self._deciders: list[Made] = []
        self._pending: dict[tuple[int, int], Made] = {}
        self._completed: dict[int, list[Made]] = {side: [] for side in learners}
        # Both go on over the stages.
        self._checked = len(watched)
        self.counts = {side: learner.learnings for side, learner in learners.items()}
        self.sizes: list[tuple[int, int]] = []
        self.models: pb.StageModels | None = None
        self.largest_message = 0
        self.stage = pb.StartStage(
            games=games, rollout_decisions=rollout, min_last_decisions=last, deciders=self._choose_deciders(range(games)))

    def _choose_deciders(self, games) -> list[pb.Decider]:
        self._deciders = []
        for game in games:
            actor = self._turns[game][0]
            self._turns[game].rotate(-1)
            side = pb.HERO if actor == HERO else pb.ENEMY
            if side not in self._learners:
                continue
            self._number += 1
            # The first two numbers name the decision.
            own_input = [self._number % 1000 / 1000, self._number // 1000 / 1000]
            own_input += [self._random.random() for _ in range(SIZES[side] - 2)]
            own_input = [float(np.float32(number)) for number in own_input]
            self._deciders.append(Made(side, (game, actor), own_input, {}))
        return [pb.Decider(game=made.actor[0], actor=made.actor[1], side=made.side, input=made.input) for made in self._deciders]

    def read(self, expected: str) -> pb.Step:
        assert expected == "step", expected
        self._steps_left -= 1
        completed = []
        for game, turns in self._turns.items():
            ends = self._random.random() < 0.05
            if ends:
                turns.clear()
                turns.extend(self._order)
            # The actor that is next, or all of the game, in any order.
            actors = [actor for (other, actor) in self._pending if other == game and (ends or actor == turns[0])]
            self._random.shuffle(actors)
            for actor in actors:
                made = self._pending.pop((game, actor))
                made.reward, made.ended = round(self._random.uniform(-2, 2), 3), ends
                if self._is_kept(made):
                    self._completed[made.side].append(made)
                completed.append(pb.Completed(game=game, actor=actor, reward=made.reward, ended=ends))
        self.largest_message = max(self.largest_message, len(completed))
        return pb.Step(completed=completed, deciders=self._choose_deciders(self._turns), finish_stage=self._steps_left == 0)

    def _is_kept(self, made: Made) -> bool:
        if self._sides_in_turns is None:
            return True
        if made.phase is None:
            self._sides_in_turns.dropped["made while waiting"] += 1
        elif made.phase != self._sides_in_turns.phase:
            self._sides_in_turns.dropped["pending at a change"] += 1
        else:
            return True
        return False

    def send(self, message: pb.TrainerMessage) -> None:
        self._check_learnings(self._last if self._steps_left == 0 else self._rollout)
        if self._steps_left == 0:
            self.models = message.stage_models
            sent = self.models.learnings
        else:
            sent = message.actions.learnings
            assert len(message.actions.actions) == len(self._deciders)
            for made, action in zip(self._deciders, message.actions.actions, strict=True):
                assert 1 <= action <= 9
                made.action, made.weights = action, weights_of(self._learners[made.side])
                if (turns := self._sides_in_turns) and turns.side == made.side:
                    made.phase = turns.phase
                self._pending[made.actor] = made
        assert {item.side: item.count for item in sent} == self.counts, sent

    def _check_learnings(self, enough: int) -> None:
        due = [side for side in (pb.HERO, pb.ENEMY) if side in self._learners and len(self._completed[side]) >= enough]
        learned = self._watched[self._checked:]
        self._check_states({learning.side for learning in learned})
        if self._sides_in_turns is not None:
            self._sides_in_turns.learnings += len(due)
        assert [learning.side for learning in learned] == due, (due, [learning.side for learning in learned])
        self._checked = len(self._watched)
        for learning in learned:
            self._check(learning)
            self.sizes.append((learning.side, len(self._completed[learning.side])))
            self._completed[learning.side] = []
            self.counts[learning.side] += 1

    def _check_states(self, learned: set[int]) -> None:
        """Weights and optimizer of a side change exactly when it has learned with this message."""
        for side, learner in self._learners.items():
            now = state_of(learner)
            assert is_same(self._states[side], now) == (side not in learned), (side, learned)
            self._states[side] = now

    def _check(self, learning: Learning) -> None:
        """Every completed decision is there once, with its own numbers and the advantage of its actor alone."""
        rollout, completed = learning.rollout, self._completed[learning.side]
        place_of = {tuple(own_input[:2].tolist()): place for place, own_input in enumerate(rollout["observations"])}
        assert len(place_of) == len(rollout["rewards"]) == len(completed)
        now = {made.actor: made for made in self._deciders}
        by_actor: dict[tuple[int, int], list[Made]] = {}
        for made in completed:
            by_actor.setdefault(made.actor, []).append(made)
        for actor, own in by_actor.items():
            # What comes after the cut: the value that a pending decision was made with, or that of the input of this message.
            if own[-1].ended:
                later = 0.0
            elif actor in self._pending:
                later = outputs(self._pending[actor].weights, self._pending[actor].input)[1]
            else:
                later = outputs(learning.before, now[actor].input)[1]
            advantage = 0.0
            for made in reversed(own):
                log_probabilities, value = outputs(made.weights, made.input)
                if made.ended:
                    later = advantage = 0.0
                advantage = made.reward + GAMMA * later - value + GAMMA * LAMBDA * advantage
                later = value
                place = place_of[tuple(made.input[:2])]
                np.testing.assert_array_equal(np.float32(made.input), rollout["observations"][place])
                assert int(rollout["actions"][place, 0]) + 1 == made.action
                np.testing.assert_allclose(
                    [rollout[name][place] for name in ("rewards", "values", "log_probs", "advantages", "returns")],
                    [made.reward, value, log_probabilities[made.action - 1], advantage, advantage + value], atol=2e-4)


class SidesTests(unittest.TestCase):
    def setUp(self):
        hide_known_warnings()
        set_seed(11)
        self.watched: list[Learning] = []

    def create(self, *sides: int) -> dict[int, Learner]:
        return {side: Watched(side, self.watched) for side in sides}

    def test_several_enemies_pass_8192_and_all_their_decisions_are_learned_from(self):
        learners = self.create(pb.ENEMY)
        # The hero is played by Host: three of five turns are for the trainer.
        games = Games(learners, self.watched, games=8, enemies=3, rollout=8192, steps=3700)
        run_stage(games, learners, games.stage, 1)

        self.assertGreaterEqual(games.largest_message, 5)
        sizes = [size for _, size in games.sizes]
        self.assertEqual(3, len(sizes))
        self.assertTrue(all(8192 <= size < 8192 + 24 for size in sizes[:-1]), sizes)
        self.assertTrue(any(size > 8192 for size in sizes[:-1]), sizes)
        self.assertTrue(256 <= sizes[-1] < 8192, sizes)

    def test_both_sides_at_once_learn_only_from_their_own_decisions(self):
        """Two of five turns are of the hero, so the sides learn at different times, with 300 decisions at least."""
        learners = self.create(pb.HERO, pb.ENEMY)
        for stage in range(3):
            with self.subTest(stage=stage):
                before = {side: weights_of(learner) for side, learner in learners.items()}
                games = Games(learners, self.watched, games=4 + stage, enemies=3, rollout=300, steps=500, last=2, seed=stage)
                run_stage(games, learners, games.stage, stage + 1)

                self.assertGreater(len({size for _, size in games.sizes}), 1)
                self.assertGreaterEqual(min(games.counts.values()), 2 * (stage + 1))
                for side, learner in learners.items():
                    self.assertFalse(is_same(before[side], weights_of(learner)))
                self.assert_models(learners, games.models)

    def test_side_that_does_not_learn_keeps_its_weights_bit_by_bit(self):
        """Actor 1 learns after every second message, the enemy has no decision for it."""
        learners = self.create(pb.HERO, pb.ENEMY)
        before = weights_of(learners[pb.ENEMY])
        host = Prepared(
            [[(pb.HERO, 0, 1)], [(pb.HERO, 0, 1)], [(pb.HERO, 0, 1), (pb.ENEMY, 1, 5)], [(pb.HERO, 0, 1)], [(pb.HERO, 0, 1)]])
        run_stage(host, learners, host.stage(rollout=2, last=2), 1)

        self.assertEqual([pb.HERO, pb.HERO], [learning.side for learning in self.watched])
        self.assertTrue(is_same(before, weights_of(learners[pb.ENEMY])))
        self.assertEqual((2, 0), (learners[pb.HERO].learnings, learners[pb.ENEMY].learnings))

    def test_both_sides_have_enough_in_one_message(self):
        learners = self.create(pb.HERO, pb.ENEMY)
        games = Games(learners, self.watched, games=1, enemies=1, rollout=2, steps=2000, last=2)
        weights: list[dict[int, dict]] = []
        send = games.send

        def watched_send(message: pb.TrainerMessage) -> None:
            weights.append({side: weights_of(learner) for side, learner in learners.items()})
            before = len(games.sizes)
            send(message)
            learned = games.sizes[before:]
            if len(learned) == 2:
                both.append(learned)
                for side in learners:
                    self.assertFalse(is_same(weights[-2][side], weights[-1][side]))

        both: list = []
        games.send = watched_send
        run_stage(games, learners, games.stage, 1)
        # The order of the two is checked at every message. It needs an end with decisions of both.
        self.assertGreater(len(both), 5)

    def test_sides_at_once_learn_each_in_its_own_rhythm_and_keep_what_is_pending(self):
        """Hero 1 decides in every message, enemy 5 in every second one, and two decisions are enough. Hero 2 has a pending decision
        over two learnings of its side and one of the other: it is learned from when it is completed."""
        learners = self.create(pb.HERO, pb.ENEMY)
        messages = [[(pb.HERO, 0, 1)] + ([(pb.ENEMY, 0, 5)] if number % 2 == 0 else []) for number in range(12)]
        messages[3] += [(pb.HERO, 1, 2)]
        messages[8] += [(pb.HERO, 1, 2)]
        messages[11] += [(pb.ENEMY, 0, 5)]
        host = Prepared(messages)
        run_stage(host, learners, host.stage(rollout=2, last=2), 1)

        self.assertEqual([
            (pb.HERO, [0, 1]),
            # From here on every line is one message. With enough of both the hero is first.
            (pb.HERO, [2, 3]), (pb.ENEMY, [0, 2]),
            (pb.HERO, [4, 5]),
            (pb.HERO, [3, 6, 7]), (pb.ENEMY, [4, 6]),
            (pb.HERO, [8, 9]),
            # The end of the stage. The hero has one decision left, which is dropped.
            (pb.ENEMY, [8, 10]),
        ], [(learning.side, self.messages_of(learning)) for learning in self.watched])

    def test_both_sides_learn_from_their_rest_at_the_end_of_a_stage(self):
        """With 256 decisions each. Without turns no side has to wait for the next stage."""
        learners = self.create(pb.HERO, pb.ENEMY)
        for number in (1, 2):
            host = Prepared([[(pb.ENEMY, 0, 5), (pb.HERO, 0, 1)]] * 257)
            run_stage(host, learners, host.stage(rollout=8192, last=256), number)
            self.assertEqual([pb.HERO, pb.ENEMY] * number, [learning.side for learning in self.watched])
            self.assertEqual([256] * 2 * number, [len(learning.rollout["rewards"]) for learning in self.watched])
            self.assertEqual({pb.HERO: number, pb.ENEMY: number},
                             {item.side: item.count for item in host.sent[-1].stage_models.learnings})
            self.assert_models(learners, host.sent[-1].stage_models)

    def test_end_of_a_stage_with_256_of_one_side_and_255_of_the_other(self):
        for enough, other in ((pb.ENEMY, pb.HERO), (pb.HERO, pb.ENEMY)):
            with self.subTest(enough=enough):
                self.watched.clear()
                learners = self.create(pb.HERO, pb.ENEMY)
                before = {side: weights_of(learner) for side, learner in learners.items()}
                actors = {pb.HERO: (0, 1), pb.ENEMY: (1, 5)}
                messages = [[(side, *actor) for side, actor in actors.items()] for _ in range(256)]
                # The first message of the other side has nobody, so it completes one less.
                messages[0] = [(enough, *actors[enough])]
                messages.append([(side, *actor) for side, actor in actors.items()])
                host = Prepared(messages)
                run_stage(host, learners, host.stage(rollout=8192, last=256), 1)

                learning, = self.watched
                self.assertEqual((enough, 256), (learning.side, len(learning.rollout["rewards"])))
                self.assertFalse(is_same(before[enough], weights_of(learners[enough])))
                self.assertTrue(is_same(before[other], weights_of(learners[other])))
                self.assertEqual({enough: 1, other: 0}, {item.side: item.count for item in host.sent[-1].stage_models.learnings})
                self.assert_models(learners, host.sent[-1].stage_models)

                # The rest of 255 is dropped: the next stage begins with nothing.
                host = Prepared([[(other, *actors[other])]] * 256)
                run_stage(host, learners, host.stage(rollout=8192, last=256), 2)
                self.assertEqual(1, len(self.watched))
                host = Prepared([[(other, *actors[other])]] * 257)
                run_stage(host, learners, host.stage(rollout=8192, last=256), 3)
                self.assertEqual([enough, other], [learning.side for learning in self.watched])
                self.assertEqual(256, len(self.watched[-1].rollout["rewards"]))

    def test_sides_in_turns_learn_only_from_what_they_decide_in_their_own_phase(self):
        """Hero 1 and enemy 5 decide in every message, and two decisions are enough. Beside them there are pending decisions over
        a change of the sides: of hero 2 made in the phase of the hero, of enemy 6 made while the enemies waited."""
        learners = self.create(pb.HERO, pb.ENEMY)
        messages = [[(pb.HERO, 0, 1), (pb.ENEMY, 0, 5)] for _ in range(13)]
        messages[3] += [(pb.HERO, 1, 2), (pb.ENEMY, 1, 6)]
        messages[5] += [(pb.ENEMY, 1, 6)]
        messages[9] += [(pb.HERO, 1, 2)]
        host = Prepared(messages)
        run_stage(host, learners, host.stage(rollout=2, last=2), 1, Phases(learners, 2))

        self.assertEqual([
            (pb.HERO, [0, 1]), (pb.HERO, [2, 3]),
            # The enemies begin with what they decide after the last learning of the hero, in the same message.
            (pb.ENEMY, [4, 5]), (pb.ENEMY, [6, 7]),
            (pb.HERO, [8, 9]), (pb.HERO, [10, 11]),
        ], [(learning.side, self.messages_of(learning)) for learning in self.watched])
        # All were asked all the time.
        self.assertEqual([len(deciders) for deciders in messages[:-1]], [len(sent.actions.actions) for sent in host.sent[:-1]])

    def test_sides_in_turns_over_three_stages_learn_only_from_what_the_spec_keeps(self):
        """Every advantage, value and probability is calculated again, and weights and optimizers are compared at every message.
        The hero makes two of five decisions, so its phases are longer."""
        for per_phase, last in ((1, 2), (2, 2), (3, 256)):
            with self.subTest(per_phase=per_phase, last=last):
                self.watched.clear()
                learners = self.create(pb.HERO, pb.ENEMY)
                phases, turns = Phases(learners, per_phase), Turns(per_phase)
                order = []
                starts = []
                for stage in range(3):
                    starts.append((turns.phase, turns.learnings % per_phase))
                    games = Games(learners, self.watched, games=4 + stage, enemies=3, rollout=300, steps=500, last=last, seed=stage,
                                  turns=turns)
                    run_stage(games, learners, games.stage, stage + 1, phases)
                    self.assert_models(learners, games.models)
                    order += [side for side, _ in games.sizes]
                    if last == 2:
                        # Also a small rest is learned from, by one side.
                        self.assertLess(games.sizes[-1][1], 300)

                self.assertEqual([(pb.HERO, pb.ENEMY)[number // per_phase % 2] for number in range(len(order))], order)
                self.assertGreaterEqual(turns.phase, 3)
                self.assertGreater(min(turns.dropped.values()), 0, turns.dropped)
                self.assertGreater(starts[-1][0], 0, starts)
                if per_phase > 1:
                    self.assertGreater(max(rest for _, rest in starts), 0, "No phase goes on over the end of a stage.")

    def test_side_that_waits_keeps_weights_and_optimizer_and_the_phase_goes_on_over_a_stage(self):
        learners = self.create(pb.HERO, pb.ENEMY)
        phases = Phases(learners, 2)
        deciders = [(pb.HERO, 0, 1), (pb.ENEMY, 0, 5)]
        # Messages after the first one: 6 give 3 learnings, 5 give 2 and drop a rest, 1 has not enough, 4 give 2.
        for number, count in enumerate((6, 5, 1, 4), 1):
            host = Prepared([deciders] * (count + 1))
            send = host.send

            def checked_send(message: pb.TrainerMessage, send=send) -> None:
                nonlocal states, seen
                now = {side: state_of(learner) for side, learner in learners.items()}
                learned = {learning.side for learning in self.watched[seen:]}
                for side in learners:
                    self.assertEqual(side not in learned, is_same(states[side], now[side]))
                states, seen = now, len(self.watched)
                send(message)

            host.send = checked_send
            states, seen = {side: state_of(learner) for side, learner in learners.items()}, len(self.watched)
            run_stage(host, learners, host.stage(rollout=2, last=2), number, phases)
            self.assert_models(learners, host.sent[-1].stage_models)
        hero, enemy = pb.HERO, pb.ENEMY
        self.assertEqual([hero, hero, enemy, enemy, hero, hero, enemy], [learning.side for learning in self.watched])

    def test_last_learning_of_a_stage_is_only_for_the_side_whose_turn_it_is(self):
        """Both have 256 decisions at the end, and the last learning of the hero ends its phase."""
        learners = self.create(pb.HERO, pb.ENEMY)
        phases = Phases(learners, 1)
        for number, expected in enumerate(([pb.HERO], [pb.HERO, pb.ENEMY]), 1):
            host = Prepared([[(pb.HERO, 0, 1), (pb.ENEMY, 0, 5)]] * 257)
            run_stage(host, learners, host.stage(rollout=8192, last=256), number, phases)
            self.assertEqual(expected, [learning.side for learning in self.watched])
        # One decision less is dropped, and does not end the phase of the hero.
        for count, learned in ((256, 2), (257, 3)):
            host = Prepared([[(pb.HERO, 0, 1), (pb.ENEMY, 0, 5)]] * count)
            run_stage(host, learners, host.stage(rollout=8192, last=256), 3, phases)
            self.assertEqual(learned, len(self.watched))
        self.assertEqual(pb.HERO, self.watched[-1].side)

    @staticmethod
    def messages_of(learning: Learning) -> list[int]:
        """The numbers of the messages in which the decisions were made: the first number of an input of Prepared."""
        return sorted(round(float(own_input[0]) * 100) for own_input in learning.rollout["observations"])

    def assert_models(self, learners: dict[int, Learner], models: pb.StageModels) -> None:
        """Each model is that of its side, as it is after the last learning."""
        self.assertEqual(list(learners), [model.side for model in models.models])
        for model in models.models:
            inputs = np.random.default_rng(1).random((5, SIZES[model.side]), dtype=np.float32)
            logits, = ReferenceEvaluator(onnx.load_from_string(model.onnx)).run(None, {"input": inputs})
            with torch.no_grad():
                expected = learners[model.side].model.policy.get_distribution(torch.from_numpy(inputs)).distribution.logits.numpy()
            # The model has the numbers before the softmax: they differ from the logarithms by one number per row.
            difference = logits - expected
            np.testing.assert_allclose(difference, np.broadcast_to(difference[:, :1], difference.shape), atol=1e-5)


class Prepared:
    """Every message lets the listed actors decide and completes their decision of the message before."""

    def __init__(self, messages: list[list[tuple[int, int, int]]]):
        self._messages = messages
        self._next = 1
        self._pending: set[tuple[int, int, int]] = set()
        self.sent: list[pb.TrainerMessage] = []

    def stage(self, rollout: int, last: int) -> pb.StartStage:
        return pb.StartStage(games=2, rollout_decisions=rollout, min_last_decisions=last, deciders=self._ask(0))

    def _ask(self, number: int) -> list[pb.Decider]:
        self._pending |= set(self._messages[number])
        return [
            pb.Decider(game=game, actor=actor, side=side, input=[(number + place) % 100 / 100 for place in range(SIZES[side])])
            for side, game, actor in self._messages[number]
        ]

    def read(self, expected: str) -> pb.Step:
        completed = [
            pb.Completed(game=game, actor=actor, reward=0.5)
            for side, game, actor in self._messages[self._next] if (side, game, actor) in self._pending
        ]
        step = pb.Step(completed=completed, deciders=self._ask(self._next), finish_stage=self._next == len(self._messages) - 1)
        self._next += 1
        return step

    def send(self, message: pb.TrainerMessage) -> None:
        self.sent.append(message)
