---
paths:
  - "src/AiSandBox.SharedKernel/**"
---
# Shared kernel

- `AiSandBox.SharedKernel` references no project and no external library.
- Holds only the `AppException` base, `ErrorCodes` constants, later the event bus interfaces (with their first user, ADR 0003), basic value objects used by several contexts (such as `Position`), and `Pcg32`, the random number generator that Simulation and Decision both use. No context-specific domain types; when in doubt, the type belongs to its context.
- `Pcg32`: sequence 0 of an episode seed is the map, the actor's id is its brain. Never change the numbers it gives: old seeds would give other episodes.
- Referenced by the bounded contexts, `AiSandBox.Integrations.AI`, `AiSandBox.Api.Dtos` and Host. Its value objects are never exposed to the UI; Api.Dtos has its own DTOs. Only exception: `EnemyAmount` and `EnemyWay`, so that the UI and Host calculate the number of enemies and the room for them with the same code.
