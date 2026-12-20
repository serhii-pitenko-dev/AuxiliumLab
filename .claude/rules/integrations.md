---
paths:
  - "src/AiSandBox.Integrations.*/**"
  - "contracts/**"
---
# Integrations

- Simplified structure, no onion layers.
- Provisional until the ADR on how `AiSandBox.Integrations.AI` plugs into Decision (before the first AI brain; "Still open" in ADR 0003): it references only `AiSandBox.Simulation` `Contracts/` and `AiSandBox.SharedKernel` and calls a trained model. `IDecisionMaker` is internal to Decision, so it cannot implement it as things stand; do not create this project before that ADR exists.
- `.proto` files live in `contracts/`.
- Protocol and contract for each integration are defined in the plan (`plan.md`, section Integrations). Never choose or change them. If the plan does not specify them, stop and report.
- Project policy for choosing a protocol (when HTTP, when gRPC): TBD (ADR; listed in "Still open" of ADR 0003).
