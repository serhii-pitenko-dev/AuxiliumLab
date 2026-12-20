---
paths:
  - "src/**/*.cs"
---
# Shared backend rules

- Bounded contexts (`AiSandBox.Simulation`, `AiSandBox.Decision`, `AiSandBox.Statistics`): one project each, folders `Contracts/`, `Domain/`, `Application/`, `Infrastructure/`. Only types in `Contracts/` are `public`; everything else is `internal`.
- Reference another context only through its `Contracts/` (interfaces, models, events). Never use or expose its internals.
- `Domain/` does not depend on `Infrastructure/` or on external libraries (`AiSandBox.SharedKernel` is allowed).
- All randomness in logic comes from the episode-seeded RNG. No `Random.Shared`, `new Random()`, `Guid.NewGuid()` or `DateTime.Now` in logic.
- Episodes run in parallel: no shared mutable state between episodes (no static or singleton state that an episode writes).
- Use the terms from `docs/architecture/glossary.md`: `Actor` (never "Agent"), `DecisionMaker` (never "Policy"), `Observation`, `Action`, `Episode`.
- Use cases are plain handler classes called directly. No MediatR or other mediator library.
- Validate API DTOs with FluentValidation at the Application entry point; the domain enforces its own invariants.
- Failures throw typed exceptions from the `AppException` hierarchy with an error code. Do not catch them locally to translate them; Host and the worker each have one handling point. `AppException` and `ErrorCodes` live in `AiSandBox.SharedKernel` (ADR 0003).
- Expected outcomes (an actor hits a wall, an episode is lost) are results, never exceptions.
- Log through `ILogger` (Serilog and OpenTelemetry are configured in Host). Do not write logs to the database.
- Persistence: each context has its own `DbContext` and entity mappings in its `Infrastructure/`, in its own PostgreSQL schema. Never read or write another context's schema.
