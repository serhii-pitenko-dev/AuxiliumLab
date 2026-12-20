---
paths:
  - "src/AiSandBox.SharedKernel/**"
---
# Shared kernel

- `AiSandBox.SharedKernel` references no project and no external library.
- Holds only the `AppException` base, `ErrorCodes` constants, the event bus interfaces (`IEventPublisher`, `IEventHandler<TEvent>`; implementation in Host) and basic value objects used by several contexts (such as `Position`). No context-specific domain types; when in doubt, the type belongs to its context.
- Referenced by the bounded contexts, `AiSandBox.Integrations.AI`, `AiSandBox.Api.Contracts` and Host. Its value objects are never exposed to the UI; Api.Contracts has its own DTOs.
