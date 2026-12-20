---
paths:
  - "ml/**"
---
# ML

- "Policy" is not a project term: in .NET code the decision maker is `DecisionMaker` (see glossary); on the ML side say "trained model".
- Training language and frameworks (Python, Stable-Baselines3 proposed): TBD (ADR).
- Inference: in-process ONNX vs model service in Docker: TBD (ADR).
- Each training run saves its config, seed and dependency versions next to its results.
