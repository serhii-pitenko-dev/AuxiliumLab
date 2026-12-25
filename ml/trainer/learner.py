"""The model of a training and its learning with PPO, through all stages."""

import copy
import gc

import numpy as np
from stable_baselines3 import PPO
from stable_baselines3.common.utils import set_random_seed

from trainer.games import HostGames

# The only learning parameter that is not the default of the library (spec 0013, requirement 8).
BATCH_SIZE = 256


class Learner:
    """Stable-Baselines3 refuses another number of games for an existing PPO, so every stage gets a new one, with the
    weights and the state of the optimizer of the one before.

    PPO.learn would decide by itself when to end. Here Host decides, so its two parts are called one by one.
    """

    def __init__(self, first_games: HostGames, seed: int):
        # The library takes 32 bits; both halves of the seed count.
        set_random_seed((seed ^ (seed >> 32)) & 0xFFFFFFFF)
        self._start(first_games)

    @property
    def model(self) -> PPO:
        return self._model

    def start_stage(self, games: HostGames) -> None:
        policy = copy.deepcopy(self._model.policy.state_dict())
        optimizer = copy.deepcopy(self._model.policy.optimizer.state_dict())
        # The largest rollout has 530 MB: the old one goes before the new one comes.
        del self._model, self._callback
        gc.collect()
        self._start(games)
        self._model.policy.load_state_dict(policy)
        self._model.policy.optimizer.load_state_dict(optimizer)

    def _start(self, games: HostGames) -> None:
        self._model = PPO("MlpPolicy", games, n_steps=games.steps_per_game, batch_size=BATCH_SIZE, device="cpu")
        # Takes the first inputs of the games. The number of steps is only for schedules and a progress bar, unused here.
        _, self._callback = self._model._setup_learn(total_timesteps=2**62)

    def play_rollout(self) -> None:
        self._model.collect_rollouts(
            self._model.env, self._callback, self._model.rollout_buffer, n_rollout_steps=self._model.n_steps
        )

    def learn(self) -> None:
        self._model.train()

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
