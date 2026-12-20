---
paths:
  - "src/AiSandBox.Simulation/Application/**"
  - "src/AiSandBox.Decision/Application/**"
  - "src/AiSandBox.Statistics/Application/**"
---
# Application layer: commands and queries (ADR 0004)

- Every use case is a command or a query, never both. Commands in `Application/Commands/<Name>/`, queries in `Application/Queries/<Name>/`: one folder per use case with its handler, its input and output types and, for a query, its read port.
- Command: load the aggregate through its repository, call domain behavior, save. Return nothing or the id of what was created; never a read model.
- Query: call its read port, return a DTO. Never touch `Domain/` or an aggregate repository. The read port interface lives in the query's folder; its implementation lives in `Infrastructure/` and uses `AsNoTracking` projections or read-only views of the context's own schema.
- Use cases that Host calls are public interfaces in `Contracts/` with their input and result models; the handler here is `internal` and implements that interface.
- Not use cases, so not split: the simulation loop (world step, decisions) and event handlers (`IEventHandler<TEvent>`).
