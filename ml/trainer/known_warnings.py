"""Hides warnings that are known to be harmless, so that new ones are seen. Each one alone, never a whole category."""

import logging


def hide_known_warnings() -> None:
    # torch: at every first export it names the operators of torchvision, which is not installed and not needed.
    logging.getLogger("torch.onnx._internal.exporter._registration").setLevel(logging.ERROR)
