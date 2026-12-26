"""One training: the stages that Host asks for, one after another."""

import importlib.metadata
import itertools
import logging
import platform
import time
from collections.abc import Iterable, Mapping
from typing import Any, Protocol

import numpy as np

import trainer_pb2 as pb
from trainer.export import to_onnx
from trainer.learner import Figures, Learner, set_seed
from trainer.link import HostLink, MessageError
from trainer.rollout import Actor

log = logging.getLogger(__name__)

PACKAGES = ("torch", "stable-baselines3", "gymnasium", "numpy", "onnx", "onnxscript", "grpcio", "protobuf")

# The model numbers the actions from 0, ActorAction from 1.
FIRST_ACTION = 1

# The library cannot normalize the advantage of a single decision.
MIN_ROLLOUT = 2

# The learning sides, in the order of StartTraining.
Learners = Mapping[int, Learner]


class Phases:
    """Two sides learn in turns, the first one of the learners begins. The count goes on over the end of a stage."""

    def __init__(self, learners: Learners, learnings_per_phase: int):
        self._learnings_per_phase = learnings_per_phase
        self._learnings = 0
        self._turns = itertools.cycle(learners.items())
        for learner in learners.values():
            learner.wait()
        self._begin()

    def count_learning(self) -> None:
        """Of the side whose turn it is. After the last one of its phase it waits, and the other side goes on."""
        self._learnings += 1
        if self._learnings == self._learnings_per_phase:
            self._learner.wait()
            self._learnings = 0
            self._begin()

    def _begin(self) -> None:
        side, self._learner = next(self._turns)
        self._learner.go_on()
        log.info("%s learns now, %d times", name_of(side), self._learnings_per_phase)


class Link(Protocol):
    """What a stage needs of HostLink."""

    def read(self, expected: str) -> Any: ...

    def send(self, message: pb.TrainerMessage) -> None: ...


def run_training(link: HostLink) -> None:
    """Returns when Host has closed its side of the stream after a stage; ends with an exception in every other case."""
    start = link.read("start_training")
    check_start(start)
    log.info("Training: seed %d, input version %d, learning: %s", start.seed, start.input_version,
             ", ".join(f"{name_of(item.side)} with {item.input_size} numbers" for item in start.sides))

    set_seed(start.seed)
    learners = {item.side: Learner(item.input_size) for item in start.sides}
    any_learner = next(iter(learners.values()))
    link.send(pb.TrainerMessage(started=pb.Started(
        learning_parameters=any_learner.learning_parameters(), versions=library_versions())))

    phases = Phases(learners, start.learnings_per_phase) if start.learnings_per_phase else None
    number = 0
    while (stage := link.read_or_end("start_stage")) is not None:
        number += 1
        run_stage(link, learners, stage, number, phases)
    log.info("Training ended after %d stages", number)


def check_start(start: pb.StartTraining) -> None:
    if not start.sides:
        raise MessageError("start_training.sides is empty, at least one side has to learn.")
    sides = set()
    for item in start.sides:
        if item.side not in (pb.HERO, pb.ENEMY):
            raise MessageError(f"start_training.sides has the side {name_of(item.side)}, allowed are HERO and ENEMY.")
        if item.input_size < 1:
            raise MessageError(f"start_training.sides has the input_size {item.input_size}, at least 1 is needed.")
        if item.side in sides:
            raise MessageError(f"start_training.sides has the side {name_of(item.side)} twice.")
        sides.add(item.side)
    if start.learnings_per_phase < 0 or (start.learnings_per_phase > 0 and len(sides) < 2):
        raise MessageError(
            f"start_training.learnings_per_phase is {start.learnings_per_phase} with {len(sides)} sides, "
            "allowed is 0, or with two sides a number above it.")


def run_stage(link: Link, learners: Learners, stage: pb.StartStage, number: int, phases: Phases | None = None) -> None:
    """phases: None when all sides learn at the same time."""
    if stage.games < 1:
        raise MessageError(f"start_stage has {stage.games} games, at least 1 is needed.")
    if not MIN_ROLLOUT <= stage.min_last_decisions <= stage.rollout_decisions:
        raise MessageError(
            f"start_stage has {stage.rollout_decisions} rollout_decisions and {stage.min_last_decisions} "
            f"min_last_decisions; both have to be at least {MIN_ROLLOUT}, and the second not above the first.")
    log.info("Stage %d: %d games, learning from %d decisions, at the end from %d", number, stage.games,
             stage.rollout_decisions, stage.min_last_decisions)

    for learner in learners.values():
        learner.drop_decisions()
    choose_actions(link, learners, read_inputs(learners, stage.deciders, stage.games, "start_stage"), stage.deciders, {})
    played_from = time.monotonic()
    is_finished = False
    while not is_finished:
        step = link.read("step")
        is_finished = step.finish_stage
        go_on = complete_decisions(learners, step.completed)
        inputs = read_inputs(learners, step.deciders, stage.games, "step")
        check_all_decide(go_on, inputs)

        enough = stage.min_last_decisions if is_finished else stage.rollout_decisions
        learned: dict[int, Figures] = {}
        for side, learner in learners.items():
            # A side that waits has none, also the one whose turn has begun with this message.
            if learner.completed_count >= enough:
                size, started = learner.completed_count, time.monotonic()
                learned[side] = learner.learn(inputs[side])
                log.info("Stage %d, %s, learning %d: %d decisions, %.1f s since the last one, learned in %.1f s", number,
                         name_of(side), learner.learnings, size, started - played_from, time.monotonic() - started)
                played_from = time.monotonic()
                if phases is not None:
                    phases.count_learning()
        if not is_finished:
            choose_actions(link, learners, inputs, step.deciders, learned)

    models = [pb.SideModel(side=side, onnx=to_onnx(learner.model.policy)) for side, learner in learners.items()]
    link.send(pb.TrainerMessage(stage_models=pb.StageModels(models=models, learnings=learnings_of(learners, learned))))
    log.info("Stage %d ended, models of %s bytes", number, " and ".join(str(len(model.onnx)) for model in models))


def complete_decisions(learners: Learners, completed: Iterable[pb.Completed]) -> set[Actor]:
    """Returns the actors whose episode goes on."""
    go_on = set()
    ended_games = set()
    for item in completed:
        actor = (item.game, item.actor)
        learner = next((learner for learner in learners.values() if actor in learner.pending), None)
        if learner is None:
            raise MessageError(f"step.completed has {describe(actor)}, which has no pending decision.")
        learner.complete(actor, item.reward, item.ended)
        if item.ended:
            ended_games.add(item.game)
        else:
            go_on.add(actor)
    if ended_games:
        for learner in learners.values():
            for actor in learner.pending:
                if actor[0] in ended_games:
                    raise MessageError(
                        f"step.completed ends the episode of game {actor[0]} without the pending decision of {describe(actor)}.")
    return go_on


def read_inputs(
    learners: Learners, deciders: Iterable[pb.Decider], games: int, message: str
) -> dict[int, dict[Actor, np.ndarray]]:
    """The inputs of every learning side, in the order of the deciders."""
    inputs: dict[int, dict[Actor, np.ndarray]] = {side: {} for side in learners}
    actors = set()
    for item in deciders:
        actor = (item.game, item.actor)
        if not 0 <= item.game < games:
            raise MessageError(f"{message}.deciders has {describe(actor)}, but the stage has {games} games.")
        if item.side not in learners:
            raise MessageError(f"{message}.deciders has {describe(actor)} of the side {name_of(item.side)}, which does not learn.")
        if actor in actors:
            raise MessageError(f"{message}.deciders has {describe(actor)} twice.")
        if any(actor in learner.pending for learner in learners.values()):
            raise MessageError(f"{message}.deciders has {describe(actor)}, whose last decision is not completed.")
        size = learners[item.side].input_size
        if len(item.input) != size:
            raise MessageError(
                f"{message}.deciders has an input of {len(item.input)} numbers for {describe(actor)}, expected are {size}.")
        actors.add(actor)
        inputs[item.side][actor] = np.array(item.input, dtype=np.float32)
    return inputs


def check_all_decide(go_on: set[Actor], inputs: Mapping[int, Mapping[Actor, np.ndarray]]) -> None:
    """Otherwise nothing would be known of the time after the decision."""
    if missing := go_on.difference(*inputs.values()):
        raise MessageError(
            f"step.completed has {describe(min(missing))} without the end of its episode, but it is not in step.deciders.")


def choose_actions(
    link: Link,
    learners: Learners,
    inputs: Mapping[int, Mapping[Actor, np.ndarray]],
    deciders: Iterable[pb.Decider],
    learned: Mapping[int, Figures],
) -> None:
    """learned: the sides that have learned with this message."""
    actions: dict[Actor, int] = {}
    for side, learner in learners.items():
        if inputs[side]:
            actions |= learner.choose(inputs[side])
    link.send(pb.TrainerMessage(actions=pb.Actions(
        actions=[actions[item.game, item.actor] + FIRST_ACTION for item in deciders],
        learnings=learnings_of(learners, learned))))


def learnings_of(learners: Learners, learned: Mapping[int, Figures]) -> list[pb.Learnings]:
    return [
        pb.Learnings(side=side, count=learner.learnings, learned=to_message(learned[side]) if side in learned else None)
        for side, learner in learners.items()
    ]


def to_message(figures: Figures) -> pb.Learned:
    return pb.Learned(decisions=figures.decisions, randomness=figures.randomness, prediction=figures.prediction)


def describe(actor: Actor) -> str:
    return f"actor {actor[1]} of game {actor[0]}"


def name_of(side: int) -> str:
    """A number that is no side is possible: the contract keeps it."""
    return pb.Side.Name(side) if side in pb.Side.values() else str(side)


def library_versions() -> dict[str, str]:
    return {"python": platform.python_version()} | {name: importlib.metadata.version(name) for name in PACKAGES}
