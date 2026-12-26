"""The decisions of one side, and the buffer from which the library learns."""

from collections.abc import Mapping, Sequence
from dataclasses import dataclass

import gymnasium
import numpy as np
import torch
from stable_baselines3 import PPO
from stable_baselines3.common.buffers import RolloutBuffer

# The game and the actor in it.
Actor = tuple[int, int]


@dataclass(slots=True)
class Decision:
    """The value and the probability are those of the weights that made it, also when these have learned since then."""

    input: np.ndarray | None
    action: int
    value: float
    log_probability: float
    reward: float = 0.0
    ended: bool = False


def to_buffer(
    model: PPO, completed: Mapping[Actor, Sequence[Decision]], later_values: Mapping[Actor, float]
) -> RolloutBuffer:
    """Takes the inputs out of the decisions, because the largest rollout has several hundred MB.

    completed: of every actor in the order of its steps.
    later_values: what is expected after the last one of these decisions, for every actor whose episode goes on.
    """
    buffer = _empty_buffer(model, sum(len(own) for own in completed.values()), model.observation_space)
    first = 0
    for actor, own in sorted(completed.items()):
        for place, decision in enumerate(own, first):
            buffer.observations[place, 0] = decision.input
            decision.input = None
        places = slice(first, first + len(own))
        buffer.actions[places, 0, 0] = [decision.action for decision in own]
        buffer.log_probs[places, 0] = [decision.log_probability for decision in own]
        buffer.values[places, 0] = [decision.value for decision in own]
        buffer.rewards[places, 0] = [decision.reward for decision in own]

        # The library calculates for a list of steps that follow each other, so every actor gets one of its own. It writes
        # its advantages into the large buffer.
        part = _empty_buffer(model, len(own), _NO_INPUT)
        part.values = buffer.values[places]
        part.rewards = buffer.rewards[places]
        part.advantages = buffer.advantages[places]
        part.episode_starts[1:, 0] = [decision.ended for decision in own[:-1]]
        ended = own[-1].ended
        part.compute_returns_and_advantage(torch.tensor([0.0 if ended else later_values[actor]]), np.array([ended]))
        buffer.returns[places] = part.returns
        first = places.stop
    buffer.pos, buffer.full = buffer.buffer_size, True
    return buffer


_NO_INPUT = gymnasium.spaces.Box(0, 1, (1,), np.float32)


def _empty_buffer(model: PPO, size: int, inputs: gymnasium.Space) -> RolloutBuffer:
    return RolloutBuffer(
        size, inputs, model.action_space, device=model.device, gae_lambda=model.gae_lambda, gamma=model.gamma)
