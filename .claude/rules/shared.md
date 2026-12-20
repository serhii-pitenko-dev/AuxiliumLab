---
paths:
  - "src/**/*.cs"
---
# Shared backend rules

- Bounded contexts (`AiSandBox.Simulation`, `AiSandBox.Decision`, `AiSandBox.Statistics`): one project each, folders `Contracts/`, `Domain/`, `Application/`, `Infrastructure/`. Only types in `Contracts/` are `public`; everything else is `internal`.
- Reference another context only through its `Contracts/` (interfaces, models, events). Never use or expose its internals.
- `Domain/` does not depend on `Infrastructure/` or on external libraries.
- All randomness in logic comes from the episode-seeded RNG. No `Random.Shared`, `new Random()`, `Guid.NewGuid()` or `DateTime.Now` in logic.
- Episodes run in parallel: no shared mutable state between episodes (no static or singleton state that an episode writes).
- Use the terms from `docs/architecture/glossary.md`: `Actor` (never "Agent"), `DecisionMaker` (never "Policy"), `Observation`, `Action`, `Episode`.
- Naming, logging, error handling (exceptions vs result types): TBD (ADR).
