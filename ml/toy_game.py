"""Games that need no Host, for the tests and for make_model_examples.py."""

import numpy as np

import trainer_pb2 as pb

ACTOR = 1


class ToyGame:
    """Takes the place of the link to Host. In every game one actor decides in every step, as the hero without enemies. An
    action is right when the input has a 1 in its place, so there is something to learn. Episodes end by chance."""

    def __init__(self, games: int, input_size: int, random: np.random.Generator, side: int = pb.HERO):
        self._games = games
        self._input_size = input_size
        self._random = random
        self._side = side
        self._inputs = self.new_inputs(games)
        self._last_step = 0
        self.steps = 0
        self.last_sent: pb.TrainerMessage | None = None

    def start_stage(self, steps_per_game: int, rollouts: int = 1) -> pb.StartStage:
        """The stage ends after so many rollouts of so many steps of every game."""
        self._last_step = self.steps + rollouts * steps_per_game
        size = self._games * steps_per_game
        return pb.StartStage(
            games=self._games, rollout_decisions=size, min_last_decisions=size, deciders=self._deciders())

    def new_inputs(self, count: int) -> np.ndarray:
        """Like those of Host: cells that are 0 or 1, and at the end six numbers between them."""
        inputs = self._random.integers(0, 2, (count, self._input_size)).astype(np.float32)
        inputs[:, -6:] = self._random.random((count, 6), dtype=np.float32)
        return inputs

    def send(self, message: pb.TrainerMessage) -> None:
        self.last_sent = message

    def read(self, expected: str) -> pb.Step:
        assert expected == "step", expected
        return self.step()

    def step(self) -> pb.Step:
        actions = np.array(self.last_sent.actions.actions)
        rewards = np.where(self._inputs[np.arange(self._games), actions - 1] > 0, 0.1, -0.1)
        ended = self._random.random(self._games) < 0.05
        self._inputs = self.new_inputs(self._games)
        self.steps += 1
        return pb.Step(
            completed=[
                pb.Completed(game=game, actor=ACTOR, reward=rewards[game], ended=ended[game])
                for game in range(self._games)
            ],
            deciders=self._deciders(),
            finish_stage=self.steps == self._last_step,
        )

    def _deciders(self) -> list[pb.Decider]:
        return [
            pb.Decider(game=game, actor=ACTOR, side=self._side, input=self._inputs[game].tolist())
            for game in range(self._games)
        ]
