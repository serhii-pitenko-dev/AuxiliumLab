---
paths:
  - "src/AiSandBox.Integrations.*/**"
  - "contracts/**"
---
# Integrations

- Simplified structure, no onion layers.
- `AiSandBox.Integrations.AI` references only `AiSandBox.Simulation` `Contracts/` and `AiSandBox.SharedKernel`, and implements an AI brain (`IDecisionMaker`) that calls a model over gRPC. How it plugs into Decision: TBD (ADR).
- `.proto` files live in `contracts/`.
- Protocol and contract for each integration are defined in the plan (`plan.md`, section Integrations). Never choose or change them. If the plan does not specify them, stop and report.
- Project policy for choosing a protocol (when HTTP, when gRPC): TBD (ADR; listed in "Still open" of ADR 0003).
