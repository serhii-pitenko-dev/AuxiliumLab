---
paths:
  - "src/AiSandBox.Simulation/Application/**"
  - "src/AiSandBox.Decision/Application/**"
  - "src/AiSandBox.Statistics/Application/**"
---
# Application layer: commands and queries (ADR 0004)

- Every use case is a command or a query, never both. Commands in `Application/Commands/<Name>/`, queries in `Application/Queries/<Name>/`: one folder per use case with its handler, its internal-only types and, for a query, its read port.
- Input and result types of a use case that Host calls are declared once, public, in `Contracts/`, together with the use case's interface; the handler here is `internal` and implements that interface. Do not copy those types into the use-case folder.
- Command: usually load the aggregate through its repository, call domain behavior, save. A command that creates an aggregate builds it through the domain (constructor or factory) and adds it. Return nothing or the id of what was created; never a read model (one exception: ADR 0004, Command).
- Query: call its read port, return a DTO. Never touch `Domain/` or an aggregate repository (one exception, an episode kept in memory for viewing: ADR 0004, Query). The read port interface lives in the query's folder; its implementation lives in `Infrastructure/` and uses `AsNoTracking` projections or read-only views of the context's own schema.
- Not use cases, so not split: the simulation loop (world step, decisions) and event handlers (`IEventHandler<TEvent>`).
