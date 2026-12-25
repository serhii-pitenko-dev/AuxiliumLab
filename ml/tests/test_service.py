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


class Host:
    """The side of Host in one call."""

    def __init__(self, stub: trainer_pb2_grpc.TrainerStub):
        self._requests: queue.Queue[pb.HostMessage | None] = queue.Queue()
        # The time limit only ends a test that would wait for ever.
        self.call = stub.Train(iter(self._requests.get, None), timeout=60)
        self.signs_of_life = 0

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
        self.send(start_training=pb.StartTraining(seed=-(2**63), input_version=1, input_size=input_size))
        return self.read("started")

    def play_rollouts(self, games: int, steps: int, rollouts: int = 1, input_size: int = INPUT_SIZE) -> None:
        """A whole stage, up to the message that lets the trainer learn for the last time."""
        toy = ToyGame(games, input_size, np.random.default_rng(games))
        self.send(start_stage=pb.StartStage(games=games, steps_per_game=steps, inputs=toy.first_inputs))
        for number in range(1, rollouts * steps + 1):
            actions = self.read("actions")
            assert len(actions.actions) == games and all(1 <= action <= 9 for action in actions.actions), actions
            toy.send(pb.TrainerMessage(actions=actions))
            self.send(step=toy.step(finish_stage=number == rollouts * steps))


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
        host.read("stage_model")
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
            model = onnx.load_from_string(host.read("stage_model").onnx)
            numbers.append(ReferenceEvaluator(model).run(None, {"input": inputs})[0])
        for earlier, later in zip(numbers, numbers[1:]):
            self.assertTrue(np.isfinite(later).all())
            self.assertFalse(np.array_equal(earlier, later))

        host.close()
        self.assertEqual([], host.rest())
        self.assertEqual(grpc.StatusCode.OK, host.call.code())
        self.assertFalse(self.is_busy())

    def test_second_training_is_refused_and_the_first_goes_on(self):
        first = Host(self.stub)
        first.start()
        with self.assertRaises(grpc.RpcError) as refused:
            Host(self.stub).start()
        self.assertEqual(grpc.StatusCode.RESOURCE_EXHAUSTED, refused.exception.code())
        first.play_rollouts(2, 50)
        first.read("stage_model")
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
        host.send(start_stage=pb.StartStage(games=1, steps_per_game=50, inputs=[0] * INPUT_SIZE))
        host.read("actions")
        host.call.cancel()
        self.wait_until_free()
        self.assert_next_training_runs()

    def test_wrong_messages_are_answered_with_a_failure(self):
        def stage(**changes) -> dict:
            values = {"games": 2, "steps_per_game": 5, "inputs": [0] * (2 * INPUT_SIZE)} | changes
            return {"start_stage": pb.StartStage(**values)}

        start = {"start_training": pb.StartTraining(input_size=INPUT_SIZE)}
        step = {"step": pb.Step(inputs=[0], rewards=[0, 0], ended=[False, False])}
        cases = (
            ([stage()], "Host sent start_stage, expected was start_training."),
            ([{}], "Host sent an empty message, expected was start_training."),
            ([{"start_training": pb.StartTraining()}], "start_training.input_size is 0"),
            ([start, step], "Host sent step, expected was start_stage."),
            ([start, stage(games=0)], "start_stage has 0 games and 5 steps per game"),
            ([start, stage(inputs=[0] * 7)], "start_stage.inputs has 7 values, expected are 502 (2 games x 251)."),
            ([start, stage(), step], "step.inputs has 1 values, expected are 502 (2 games x 251)."),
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
        host.send(start_stage=pb.StartStage(games=1, steps_per_game=5, inputs=[float("nan")] * INPUT_SIZE))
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
