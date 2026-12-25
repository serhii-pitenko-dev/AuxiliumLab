"""The games of one stage, as the vectorized environment that Stable-Baselines3 plays in."""

from collections.abc import Sequence
from typing import Any, Protocol

import gymnasium
import numpy as np
from stable_baselines3.common.vec_env import VecEnv

import trainer_pb2 as pb
from trainer.link import MessageError

ACTION_COUNT = 9
# The model numbers the actions from 0, ActorAction from 1.
FIRST_ACTION = 1

# The range of the numbers of an input. Host divides the size of the map by 100, and the widest map has 150 cells; all other
# numbers are at most 1. It is only declared: nothing clips or scales the numbers.
MIN_INPUT = 0.0
MAX_INPUT = 1.5


class Link(Protocol):
    """What the games need of HostLink."""

    def read(self, expected: str) -> Any: ...

    def send(self, message: pb.TrainerMessage) -> None: ...


class HostGames(VecEnv):
    """The games are played by Host: a step sends the actions and waits for what they did."""

    def __init__(self, link: Link, games: int, steps_per_game: int, input_size: int, first_inputs: Sequence[float]):
        super().__init__(
            games,
            gymnasium.spaces.Box(MIN_INPUT, MAX_INPUT, (input_size,), np.float32),
            gymnasium.spaces.Discrete(ACTION_COUNT),
        )
        self.steps_per_game = steps_per_game
        self.finish_stage = False
        self._link = link
        self._input_size = input_size
        self._first_inputs = self._to_inputs(first_inputs, games, "start_stage.inputs")
        self._steps_in_rollout = 0

    def reset(self) -> np.ndarray:
        return self._first_inputs

    def step_async(self, actions: np.ndarray) -> None:
        self._link.send(pb.TrainerMessage(actions=pb.Actions(actions=(actions + FIRST_ACTION).tolist())))

    def step_wait(self) -> tuple[np.ndarray, np.ndarray, np.ndarray, list[dict]]:
        step = self._link.read("step")
        inputs = self._to_inputs(step.inputs, self.num_envs, "step.inputs")
        self._check_length(step.rewards, self.num_envs, "step.rewards")
        self._check_length(step.ended, self.num_envs, "step.ended")
        ended = np.array(step.ended, dtype=bool)
        ended_games = np.flatnonzero(ended)
        last_inputs = self._to_inputs(step.last_inputs, len(ended_games), "step.last_inputs")

        self._steps_in_rollout = self._steps_in_rollout % self.steps_per_game + 1
        if step.finish_stage and self._steps_in_rollout < self.steps_per_game:
            raise MessageError(
                f"step.finish_stage is set in step {self._steps_in_rollout} of a rollout of {self.steps_per_game} steps, "
                "allowed is only the last one."
            )
        self.finish_stage = step.finish_stage

        infos: list[dict] = [{} for _ in range(self.num_envs)]
        for game, last_input in zip(ended_games, last_inputs):
            # Both ends of an episode are real. With True the library would add the value it expects after the last input.
            infos[game] = {"terminal_observation": last_input, "TimeLimit.truncated": False}
        return inputs, np.array(step.rewards, dtype=np.float32), ended, infos

    def _to_inputs(self, numbers: Sequence[float], games: int, field: str) -> np.ndarray:
        self._check_length(numbers, games * self._input_size, field, f" ({games} games x {self._input_size})")
        return np.array(numbers, dtype=np.float32).reshape(games, self._input_size)

    @staticmethod
    def _check_length(values: Sequence, expected: int, field: str, explanation: str = "") -> None:
        if len(values) != expected:
            raise MessageError(f"{field} has {len(values)} values, expected are {expected}{explanation}.")

    # The rest of the interface of VecEnv. The games are in Host, so there are no environment objects behind it.

    def close(self) -> None:
        pass

    def get_attr(self, attr_name: str, indices=None) -> list[Any]:
        if attr_name == "render_mode":  # asked for by the constructor of VecEnv
            return [None] * self.num_envs
        raise AttributeError(attr_name)

    def set_attr(self, attr_name: str, value: Any, indices=None) -> None:
        raise NotImplementedError

    def env_method(self, method_name: str, *method_args, indices=None, **method_kwargs) -> list[Any]:
        raise NotImplementedError

    def env_is_wrapped(self, wrapper_class, indices=None) -> list[bool]:
        return [False] * self.num_envs
