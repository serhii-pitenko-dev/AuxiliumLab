"""Games that need no Host, for the tests and for make_model_examples.py."""

import numpy as np

import trainer_pb2 as pb


class ToyGame:
    """Takes the place of the link to Host. An action is right when the input has a 1 in its place, so there is something
    to learn. Episodes end by chance."""

    def __init__(self, games: int, input_size: int, random: np.random.Generator):
        self._games = games
        self._input_size = input_size
        self._random = random
        self._inputs = self.new_inputs(games)
        self._actions = np.zeros(games)
        self.steps = 0

    @property
    def first_inputs(self) -> list[float]:
        return self._inputs.flatten().tolist()

    def new_inputs(self, count: int) -> np.ndarray:
        """Like those of Host: cells that are 0 or 1, and at the end six numbers between them."""
        inputs = self._random.integers(0, 2, (count, self._input_size)).astype(np.float32)
        inputs[:, -6:] = self._random.random((count, 6), dtype=np.float32)
        return inputs

    def send(self, message: pb.TrainerMessage) -> None:
        self._actions = np.array(message.actions.actions)

    def read(self, expected: str) -> pb.Step:
        assert expected == "step", expected
        return self.step()

    def step(self, finish_stage: bool = False) -> pb.Step:
        rewards = np.where(self._inputs[np.arange(self._games), self._actions.astype(int) - 1] > 0, 0.1, -0.1)
        ended = self._random.random(self._games) < 0.05
        self._inputs = self.new_inputs(self._games)
        self.steps += 1
        return pb.Step(
            inputs=self._inputs.flatten().tolist(),
            rewards=rewards.tolist(),
            ended=ended.tolist(),
            last_inputs=self.new_inputs(int(ended.sum())).flatten().tolist(),
            finish_stage=finish_stage,
        )
