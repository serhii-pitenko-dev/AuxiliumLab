"""The model of one side and its learning with PPO, through all stages."""

import math
from collections.abc import Mapping
from dataclasses import dataclass

import gymnasium
import numpy as np
import torch
from stable_baselines3 import PPO
from stable_baselines3.common.logger import Logger
from stable_baselines3.common.utils import set_random_seed

from trainer.rollout import Actor, Decision, to_buffer

# The only learning parameter that is not the default of the library (spec 0013, requirement 8).
BATCH_SIZE = 256

ACTION_COUNT = 9

# The range of the numbers of an input. Host divides the size of the map by 100, and the widest map has 150 cells; all other
# numbers are at most 1. It is only declared: nothing clips or scales the numbers.
MIN_INPUT = 0.0
MAX_INPUT = 1.5


def set_seed(seed: int) -> None:
    """For all random numbers of a training. The library takes 32 bits; both halves of the seed count."""
    set_random_seed((seed ^ (seed >> 32)) & 0xFFFFFFFF)


@dataclass(frozen=True)
class Figures:
    """What the library has logged of one learning. None: it was not a finite number."""

    # How many decisions it has learned from.
    decisions: int

    # 1: all actions are equally likely, 0: always one certain action.
    randomness: float | None

    # The share of the variance of the returns that the values explain. Below 0: worse than none.
    prediction: float | None


class Learner:
    """Chooses the actions of a side and keeps its decisions until it learns from them.

    PPO.learn and its collect_rollouts need one action of every game in every step, and they decide by themselves when to
    learn. Here Host decides which actors act. So the decisions are collected here, and the library gets a full buffer.
    """

    def __init__(self, input_size: int):
        # The size of the own buffer of the model is not used.
        self._model = PPO("MlpPolicy", _NoGame(input_size), n_steps=BATCH_SIZE, batch_size=BATCH_SIZE, device="cpu")
        # PPO.learn would set one. It has no output: the figures of a learning are read from it.
        self._model.set_logger(Logger(None, []))
        # None: a decision that this side does not learn from, because it was waiting then or has waited since.
        self._pending: dict[Actor, Decision | None] = {}
        self._completed: dict[Actor, list[Decision]] = {}
        self._is_waiting = False
        self.completed_count = 0
        self.learnings = 0

    @property
    def model(self) -> PPO:
        return self._model

    @property
    def input_size(self) -> int:
        return self._model.observation_space.shape[0]

    @property
    def pending(self) -> Mapping[Actor, Decision | None]:
        return self._pending

    def wait(self) -> None:
        """It is the turn of the other side: this one still chooses actions with its weights, but keeps no decision."""
        self._is_waiting = True
        self._pending = dict.fromkeys(self._pending)
        self._completed = {}
        self.completed_count = 0

    def go_on(self) -> None:
        """It is the turn of this side. It learns from what it decides from now on."""
        self._is_waiting = False

    def drop_decisions(self) -> None:
        self._pending = {}
        self._completed = {}
        self.completed_count = 0

    def choose(self, inputs: Mapping[Actor, np.ndarray]) -> dict[Actor, int]:
        """Draws an action, 0 to 8, for each of these actors, also while it waits. The decisions are pending then."""
        policy = self._model.policy
        policy.set_training_mode(False)
        with torch.no_grad():
            actions, values, log_probabilities = policy(_to_tensor(inputs))
        decided = zip(inputs.items(), actions.tolist(), values.flatten().tolist(), log_probabilities.tolist(), strict=True)
        self._pending |= {
            actor: None if self._is_waiting else Decision(own_input, action, value, log_probability)
            for (actor, own_input), action, value, log_probability in decided
        }
        return dict(zip(inputs, actions.tolist(), strict=True))

    def complete(self, actor: Actor, reward: float, ended: bool) -> None:
        decision = self._pending.pop(actor)
        if decision is None:
            return
        decision.reward = reward
        decision.ended = ended
        self._completed.setdefault(actor, []).append(decision)
        self.completed_count += 1

    def learn(self, next_inputs: Mapping[Actor, np.ndarray]) -> Figures:
        """Learns from all completed decisions. The pending ones stay for the next time.

        next_inputs: of the actors that decide now and are not pending yet.
        """
        later_values = {
            actor: decision.value for actor, decision in self._pending.items() if decision is not None
        } | self._estimate(next_inputs)
        self._model.rollout_buffer = to_buffer(self._model, self._completed, later_values)
        decisions = self.completed_count
        self._completed = {}
        self.completed_count = 0
        # Forgets the figures of the learning before, so that none of them can be taken for one of this learning.
        self._model.logger.dump()
        self._model.train()
        # Its memory is needed for the next decisions.
        self._model.rollout_buffer = None
        self.learnings += 1
        entropy_loss = self._get_logged("train/entropy_loss")
        return Figures(
            decisions,
            randomness=None if entropy_loss is None else -entropy_loss / math.log(ACTION_COUNT),
            prediction=self._get_logged("train/explained_variance"))

    def _get_logged(self, name: str) -> float | None:
        value = self._model.logger.name_to_value.get(name)
        return float(value) if value is not None and math.isfinite(value) else None

    def _estimate(self, inputs: Mapping[Actor, np.ndarray]) -> dict[Actor, float]:
        if not inputs:
            return {}
        self._model.policy.set_training_mode(False)
        with torch.no_grad():
            values = self._model.policy.predict_values(_to_tensor(inputs))
        return dict(zip(inputs, values.flatten().tolist(), strict=True))

    def learning_parameters(self) -> dict[str, str]:
        """Read from the model, so they are those that are really used."""
        model, policy = self._model, self._model.policy
        parameters = {
            "algorithm": type(model).__name__,
            "policy": type(policy).__name__,
            "net_arch": policy.net_arch,
            "activation_fn": policy.activation_fn.__name__,
            "optimizer": type(policy.optimizer).__name__,
            "learning_rate": model.learning_rate,
            "batch_size": model.batch_size,
            "n_epochs": model.n_epochs,
            "gamma": model.gamma,
            "gae_lambda": model.gae_lambda,
            "clip_range": model.clip_range(1.0),
            "clip_range_vf": model.clip_range_vf,
            "normalize_advantage": model.normalize_advantage,
            "ent_coef": model.ent_coef,
            "vf_coef": model.vf_coef,
            "max_grad_norm": model.max_grad_norm,
            "target_kl": model.target_kl,
        }
        return {name: str(value) for name, value in parameters.items()}


class _NoGame(gymnasium.Env):
    """Tells the library the sizes of the model. It is never played: the games are in Host."""

    def __init__(self, input_size: int):
        self.observation_space = gymnasium.spaces.Box(MIN_INPUT, MAX_INPUT, (input_size,), np.float32)
        self.action_space = gymnasium.spaces.Discrete(ACTION_COUNT)


def _to_tensor(inputs: Mapping[Actor, np.ndarray]) -> torch.Tensor:
    return torch.from_numpy(np.stack(list(inputs.values())))
