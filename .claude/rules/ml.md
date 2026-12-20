---
paths:
  - "ml/**"
---
# ML

- "policy" means a trained model used by the AI brain; it is ML-side vocabulary only (see glossary).
- Training language and frameworks (Python, Stable-Baselines3 proposed): TBD (ADR).
- Inference: in-process ONNX vs model service in Docker: TBD (ADR).
- Each training run saves its config, seed and dependency versions next to its results.
