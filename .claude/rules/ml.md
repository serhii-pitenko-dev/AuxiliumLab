---
paths:
---
# ML rules

Applies to: ml/** (glob TBD until solution project names are agreed).

- Training code in Python; separate training, inference and evaluation.
- Models exported to ONNX for .NET inference; record input/output shapes with the model.
- Reproducibility: fixed seeds, pinned dependencies, run config saved next to results.
- TBD: frameworks (e.g. Stable-Baselines3), environment management.
