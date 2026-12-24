"""One training: the stages that Host asks for, one after another."""

import importlib.metadata
import logging
import platform
import time

import trainer_pb2 as pb
from trainer.export import to_onnx
from trainer.games import HostGames
from trainer.learner import Learner
from trainer.link import HostLink, MessageError

log = logging.getLogger(__name__)

PACKAGES = ("torch", "stable-baselines3", "gymnasium", "numpy", "onnx", "onnxscript", "grpcio", "protobuf")


def run_training(link: HostLink) -> None:
    """Returns when Host has closed its side of the stream after a stage; ends with an exception in every other case."""
    start = link.read("start_training")
    if start.input_size < 1:
        raise MessageError(f"start_training.input_size is {start.input_size}, at least 1 is needed.")
    log.info("Training: seed %d, input version %d with %d numbers", start.seed, start.input_version, start.input_size)

    # A game that is never played: with it the model exists, so its real parameters can be told before the first stage.
    no_games = HostGames(link, 1, 2, start.input_size, [0.0] * start.input_size)
    learner = Learner(no_games, start.seed)
    link.send(pb.TrainerMessage(started=pb.Started(
        learning_parameters=learner.learning_parameters(), versions=library_versions())))

    number = 0
    while (stage := link.read_or_end("start_stage")) is not None:
        number += 1
        run_stage(link, learner, stage, start.input_size, number)
    log.info("Training ended after %d stages", number)


def run_stage(link: HostLink, learner: Learner, stage: pb.StartStage, input_size: int, number: int) -> None:
    if stage.games < 1 or stage.steps_per_game < 1 or stage.games * stage.steps_per_game < 2:
        raise MessageError(
            f"start_stage has {stage.games} games and {stage.steps_per_game} steps per game; "
            "each has to be at least 1, and the rollout at least 2 steps."
        )
    log.info("Stage %d: %d games, %d steps per game in a rollout", number, stage.games, stage.steps_per_game)
    games = HostGames(link, stage.games, stage.steps_per_game, input_size, stage.inputs)
    learner.start_stage(games)

    rollout = 0
    while not games.finish_stage:
        rollout += 1
        started = time.monotonic()
        learner.play_rollout()
        played = time.monotonic()
        learner.learn()
        log.info("Stage %d, rollout %d: %d steps, played in %.1f s, learned in %.1f s", number, rollout,
                 stage.games * stage.steps_per_game, played - started, time.monotonic() - played)

    model = to_onnx(learner.model.policy)
    link.send(pb.TrainerMessage(stage_model=pb.StageModel(onnx=model)))
    log.info("Stage %d ended, model of %d bytes", number, len(model))


def library_versions() -> dict[str, str]:
    return {"python": platform.python_version()} | {name: importlib.metadata.version(name) for name in PACKAGES}
