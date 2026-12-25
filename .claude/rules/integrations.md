---
paths:
  - "src/AiSandBox.Integrations.*/**"
  - "contracts/**"
---
# Integrations

- Simplified structure, no onion layers.
- `AiSandBox.Integrations.AI` (ADR 0006) references only the `Contracts/` of `AiSandBox.Simulation` and `AiSandBox.Decision`, and `AiSandBox.SharedKernel`. It implements `ITrainer` (Simulation) and `IModelEvaluatorFactory` (Decision). It is no brain: the input of a model, its memory and the drawing of the action are in Decision.
- gRPC and ONNX only here. Messages generated from a `.proto` file are `internal`; no contract of a context shows a type of these libraries.
- Every gRPC error becomes `TrainerNotAvailableException` or `TrainerFailedException`. The text of the trainer goes only into the second one; never write it to the log of the API errors.
- A loaded model is shared by parallel episodes: evaluating it is thread-safe and uses one thread per call.
- `.proto` files live in `contracts/`, the only source for both sides. After a change build the image of the trainer again: `docker compose build trainer` (`docker compose up` does not).
- Protocol and contract for each integration are defined in the plan (`plan.md`, section Integrations). Never choose or change them. If the plan does not specify them, stop and report.
- Policy (ADR 0006): HTTP with JSON for the UI and other clients of the API, gRPC for a stream of steps with another process.
