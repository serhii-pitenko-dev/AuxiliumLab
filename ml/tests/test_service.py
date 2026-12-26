"""AC-28: the whole exchange over real gRPC, two calls at the same time, and every way a training can end."""

import importlib.metadata
import logging
import queue
import signal
import subprocess
import sys
import time
import unittest

import grpc
import numpy as np
import onnx
from onnx.reference import ReferenceEvaluator

import trainer_pb2 as pb
import trainer_pb2_grpc
from toy_game import ToyGame
from trainer.known_warnings import hide_known_warnings
from trainer.service import serve

INPUT_SIZE = 5 * 7 * 7 + 6
CONTAINER_ADDRESS = "127.0.0.1:50051"


def start_of(input_size: int, **changes) -> pb.StartTraining:
    values = {"sides": [pb.LearningSide(side=pb.HERO, input_size=input_size)]} | changes
    return pb.StartTraining(seed=-(2**63), input_version=1, **values)


def one_decider(own_input: list[float], side: int = pb.HERO) -> list[pb.Decider]:
    return [pb.Decider(game=0, actor=1, side=side, input=own_input)]


class Host:
    """The side of Host in one call."""

    def __init__(self, stub: trainer_pb2_grpc.TrainerStub):
        self._requests: queue.Queue[pb.HostMessage | None] = queue.Queue()
        # The time limit only ends a test that would wait for ever.
        self.call = stub.Train(iter(self._requests.get, None), timeout=60)
        self.signs_of_life = 0
        self.learnings = 0

    def send(self, **message) -> None:
        self._requests.put(pb.HostMessage(**message))

    def close(self) -> None:
        self._requests.put(None)

    def rest(self) -> list[pb.TrainerMessage]:
        """What comes until the end of the call, without signs of life."""
        return [message for message in self.call if message.WhichOneof("message") != "alive"]

    def read(self, expected: str):
        while True:
            message = next(self.call)
            kind = message.WhichOneof("message")
            if kind != "alive":
                assert kind == expected, message
                return getattr(message, kind)
            self.signs_of_life += 1

    def start(self, input_size: int = INPUT_SIZE) -> pb.Started:
        self.send(start_training=start_of(input_size))
        return self.read("started")

    def play_rollouts(self, games: int, steps: int, rollouts: int = 1, input_size: int = INPUT_SIZE) -> None:
        """A whole stage, up to the message that lets the trainer learn for the last time."""
        toy = ToyGame(games, input_size, np.random.default_rng(games))
        self.send(start_stage=toy.start_stage(steps, rollouts))
        for number in range(rollouts * steps):
            actions = self.read("actions")
            assert len(actions.actions) == games and all(1 <= action <= 9 for action in actions.actions), actions
            learnings, = actions.learnings
            has_learned = number > 0 and number % steps == 0
            assert (learnings.side, learnings.count) == (pb.HERO, self.learnings + number // steps), actions
            assert learnings.HasField("learned") == has_learned, actions
            assert learnings.learned.decisions == (games * steps if has_learned else 0), actions
            toy.send(pb.TrainerMessage(actions=actions))
            self.send(step=toy.step())
        self.learnings += rollouts

    def read_model(self) -> bytes:
        models = self.read("stage_models")
        learnings, = models.learnings
        assert (learnings.side, learnings.count) == (pb.HERO, self.learnings), learnings
        assert learnings.learned.decisions > 0, learnings
        model, = models.models
        assert model.side == pb.HERO
        return model.onnx


class ServiceTests(unittest.TestCase):
    def setUp(self):
        hide_known_warnings()
        # The refusals and errors of these tests are wanted.
        logging.disable(logging.CRITICAL)
        self.addCleanup(logging.disable, logging.NOTSET)
        self.server, port = serve("127.0.0.1:0", alive_seconds=0.1)
        self.addCleanup(lambda: self.server.stop(None).wait())
        channel = grpc.insecure_channel(f"127.0.0.1:{port}")
        self.addCleanup(channel.close)
        self.stub = trainer_pb2_grpc.TrainerStub(channel)

    def is_busy(self) -> bool:
        return self.stub.GetStatus(pb.StatusRequest(), timeout=5).busy

    def wait_until_free(self) -> None:
        end = time.monotonic() + 30
        while self.is_busy():
            self.assertLess(time.monotonic(), end, "the trainer does not become free")
            time.sleep(0.02)

    def assert_next_training_runs(self) -> None:
        host = Host(self.stub)
        host.start()
        host.play_rollouts(2, 50)
        host.read_model()
        host.close()
        self.assertEqual([], host.rest())

    def test_training_through_five_stages(self):
        self.assertFalse(self.is_busy())
        host = Host(self.stub)
        started = host.start()
        self.assertEqual("256", started.learning_parameters["batch_size"])
        self.assertEqual("3.13", started.versions["python"][:4])
        for package in ("torch", "stable-baselines3", "gymnasium", "numpy", "onnx", "onnxscript", "grpcio", "protobuf"):
            self.assertEqual(importlib.metadata.version(package), started.versions[package])

        inputs = np.random.default_rng(1).random((4, INPUT_SIZE), dtype=np.float32)
        numbers = []
        for games, steps, rollouts in ((8, 64, 2), (4, 100, 1), (3, 71, 1), (1, 257, 1), (1, 130, 2)):
            host.play_rollouts(games, steps, rollouts)
            self.assertTrue(self.is_busy())
            model = onnx.load_from_string(host.read_model())
            numbers.append(ReferenceEvaluator(model).run(None, {"input": inputs})[0])
        for earlier, later in zip(numbers, numbers[1:]):
            self.assertTrue(np.isfinite(later).all())
            self.assertFalse(np.array_equal(earlier, later))

        host.close()
        self.assertEqual([], host.rest())
        self.assertEqual(grpc.StatusCode.OK, host.call.code())
        self.assertFalse(self.is_busy())

    def test_sides_learn_at_the_same_time_or_take_turns_as_the_start_says(self):
        """Every message completes one decision of each side, and two are enough. The count goes on in the second stage."""
        for learnings_per_phase, expected in (
            (0, [(0, 0), (1, 1), (1, 1), (2, 2), (2, 2), (3, 3), (3, 3), (4, 4), (4, 4), (5, 5)]),
            (2, [(0, 0), (1, 0), (1, 0), (2, 0), (2, 0), (2, 1), (2, 1), (2, 2), (2, 2), (3, 2)]),
        ):
            with self.subTest(learnings_per_phase=learnings_per_phase):
                self.assertEqual(expected, self.get_learnings_of_both_sides(learnings_per_phase))
                self.wait_until_free()

    def get_learnings_of_both_sides(self, learnings_per_phase: int) -> list[tuple[int, ...]]:
        """After every step of a stage with 6 of them and one with 4."""
        sizes = {pb.HERO: 5, pb.ENEMY: 7}
        deciders = [pb.Decider(game=0, actor=side, side=side, input=[0.5] * size) for side, size in sizes.items()]
        completed = [pb.Completed(game=0, actor=side, reward=1) for side in sizes]
        host = Host(self.stub)
        host.send(start_training=start_of(
            0, sides=[pb.LearningSide(side=side, input_size=size) for side, size in sizes.items()],
            learnings_per_phase=learnings_per_phase))
        host.read("started")
        learnings = []
        for messages in (6, 4):
            host.send(start_stage=pb.StartStage(games=1, rollout_decisions=2, min_last_decisions=2, deciders=deciders))
            host.read("actions")
            for number in range(1, messages + 1):
                is_last = number == messages
                host.send(step=pb.Step(completed=completed, deciders=deciders, finish_stage=is_last))
                answer = host.read("stage_models" if is_last else "actions")
                learnings.append(tuple(item.count for item in answer.learnings))
            self.assertEqual([pb.HERO, pb.ENEMY], [model.side for model in answer.models])
        host.close()
        self.assertEqual([], host.rest())
        return learnings

    def test_second_training_is_refused_and_the_first_goes_on(self):
        first = Host(self.stub)
        first.start()
        with self.assertRaises(grpc.RpcError) as refused:
            Host(self.stub).start()
        self.assertEqual(grpc.StatusCode.RESOURCE_EXHAUSTED, refused.exception.code())
        first.play_rollouts(2, 50)
        first.read_model()
        first.close()
        self.assertEqual([], first.rest())

    def test_cancel_during_a_learning(self):
        """The learning goes on to its end with signs of life; until then the trainer is busy, afterwards it is free."""
        large = 5 * 21 * 21 + 6
        host = Host(self.stub)
        host.start(large)
        host.play_rollouts(1, 3000, input_size=large)
        for _ in range(2):
            self.assertEqual("alive", next(host.call).WhichOneof("message"))
        host.call.cancel()
        self.assertTrue(self.is_busy())
        with self.assertRaises(grpc.RpcError) as refused:
            Host(self.stub).start()
        self.assertEqual(grpc.StatusCode.RESOURCE_EXHAUSTED, refused.exception.code())
        self.wait_until_free()
        self.assert_next_training_runs()

    def test_cancel_while_the_trainer_waits_for_a_step(self):
        host = Host(self.stub)
        host.start()
        host.send(start_stage=pb.StartStage(
            games=1, rollout_decisions=50, min_last_decisions=50, deciders=one_decider([0] * INPUT_SIZE)))
        host.read("actions")
        host.call.cancel()
        self.wait_until_free()
        self.assert_next_training_runs()

    def test_wrong_messages_are_answered_with_a_failure(self):
        def stage(**changes) -> dict:
            values = {
                "games": 2, "rollout_decisions": 10, "min_last_decisions": 10, "deciders": one_decider([0] * INPUT_SIZE)}
            return {"start_stage": pb.StartStage(**(values | changes))}

        def training(*sides: tuple[int, int], learnings_per_phase: int = 0) -> dict:
            learning = [pb.LearningSide(side=side, input_size=size) for side, size in sides]
            return {"start_training": start_of(0, sides=learning, learnings_per_phase=learnings_per_phase)}

        start = training((pb.HERO, INPUT_SIZE))
        step = {"step": pb.Step(completed=[pb.Completed(game=1, actor=1)])}
        cases = (
            ([stage()], "Host sent start_stage, expected was start_training."),
            ([{}], "Host sent an empty message, expected was start_training."),
            ([training()], "start_training.sides is empty"),
            ([training((pb.HERO, 0))], "start_training.sides has the input_size 0"),
            ([training((pb.SIDE_UNSPECIFIED, 5))], "start_training.sides has the side SIDE_UNSPECIFIED"),
            ([training((3, 5))], "start_training.sides has the side 3"),
            ([training((pb.HERO, 5), (pb.HERO, 5))], "start_training.sides has the side HERO twice."),
            ([training((pb.HERO, 5), learnings_per_phase=3)], "start_training.learnings_per_phase is 3 with 1 sides"),
            ([training((pb.HERO, 5), learnings_per_phase=-1)], "start_training.learnings_per_phase is -1"),
            ([training((pb.HERO, 5), (pb.ENEMY, 5), learnings_per_phase=-1)], "learnings_per_phase is -1 with 2 sides"),
            ([start, step], "Host sent step, expected was start_stage."),
            ([start, stage(games=0)], "start_stage has 0 games"),
            ([start, stage(min_last_decisions=0)], "10 rollout_decisions and 0 min_last_decisions"),
            ([start, stage(deciders=one_decider([0] * 7))], "input of 7 numbers for actor 1 of game 0, expected are 251."),
            ([start, stage(), step], "step.completed has actor 1 of game 1, which has no pending decision."),
            ([start, stage()], "Host closed its side of the stream, expected was step."),
        )
        for messages, text in cases:
            with self.subTest(text):
                host = Host(self.stub)
                for message in messages:
                    host.send(**message)
                host.close()
                last = host.rest()[-1]
                self.assertIn(text, last.failure.text)
                self.assertFalse(self.is_busy())
        self.assert_next_training_runs()

    def test_error_in_the_learning_is_sent_with_the_end_of_its_traceback(self):
        host = Host(self.stub)
        host.start()
        host.send(start_stage=pb.StartStage(
            games=1, rollout_decisions=5, min_last_decisions=5, deciders=one_decider([float("nan")] * INPUT_SIZE)))
        text = host.read("failure").text
        self.assertIn("ValueError", text)
        self.assertLessEqual(len(text), 4000)
        self.assertEqual([], host.rest())
        self.assert_next_training_runs()


class ProcessTests(unittest.TestCase):
    """The program as the container starts it."""

    def test_health_check_and_a_clean_end_during_a_training(self):
        process = subprocess.Popen([sys.executable, "-m", "trainer"], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
        self.addCleanup(process.stdout.close)
        self.addCleanup(process.kill)
        self.assertIn("Ready", process.stdout.readline())
        subprocess.run([sys.executable, "-m", "trainer.healthcheck"], check=True, timeout=30)

        with grpc.insecure_channel(CONTAINER_ADDRESS) as channel:
            host = Host(trainer_pb2_grpc.TrainerStub(channel))
            host.start()
            process.send_signal(signal.SIGTERM)
            with self.assertRaises(grpc.RpcError):
                list(host.call)
        self.assertEqual(0, process.wait(timeout=10))
        output = process.stdout.read()
        self.assertIn("SIGTERM received", output)
        self.assertNotIn("Warning", output)
        self.assertNotIn("Traceback", output)
        self.assertNotEqual(0, subprocess.run(
            [sys.executable, "-m", "trainer.healthcheck"], capture_output=True, timeout=30).returncode)
