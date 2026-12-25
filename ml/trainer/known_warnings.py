"""Hides warnings that are known to be harmless, so that new ones are seen. Each one alone, never a whole category."""

import logging
import warnings


def hide_known_warnings() -> None:
    # Stable-Baselines3: the last batch of a rollout can be smaller than the others (spec 0013, requirement 5).
    warnings.filterwarnings("ignore", message="You have specified a mini-batch size of", category=UserWarning)
    # torch: at every first export it names the operators of torchvision, which is not installed and not needed.
    logging.getLogger("torch.onnx._internal.exporter._registration").setLevel(logging.ERROR)
