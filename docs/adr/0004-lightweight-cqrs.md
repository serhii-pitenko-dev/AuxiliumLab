# ADR 0004: Lightweight CQRS for application use cases

Status: accepted
Date: 2026-12-20, amended 2026-12-23 (feature 0005)

## Context
ADR 0003 made use cases plain handler classes but did not say how reads differ from writes. In a growing onion application, reads and writes drift into each other: a statistics screen loads aggregates it does not need, a "query" saves something on the way. Agents write most of the code here; without a visible rule they mix both styles, and reviewers have nothing concrete to check.

## Decision
- **Every use case in `Application/` is either a command or a query.** No handler does both.
- **Command:** changes state. Usual flow: handler -> load the aggregate through its repository -> call domain behavior -> save (`SaveChanges`). A command that creates an aggregate builds it through the domain (constructor or factory) and adds it. A command handler returns nothing or the id of what it created; never a read model. When the server chose a value of the new object (its seed) or the command has a request key, the result also has that value and whether something was created.
- **Query:** reads state, changes nothing. Flow: handler -> read port -> DTO. It never goes through `Domain/`: no aggregates, no aggregate repositories. The read port is an interface in `Application/Queries/<Name>/`, implemented in `Infrastructure/` with `AsNoTracking` projections or read-only views of the context's own schema (ADR 0003). Exception: an episode that is being viewed is kept in memory: a live run, which has no store, and the recording opened last, which is read from the database once. Such a query asks the keeper in `Application/` and may use the domain type it holds, only to read.
- **Folders:** `Application/Commands/<Name>/` and `Application/Queries/<Name>/`, one folder per use case with its handler, its internal-only types and, for a query, its read port.
- **Boundary with Host:** Host reaches a context only through `Contracts/` (ADR 0002, 0003). Use cases that Host calls are exposed as public interfaces in `Contracts/`, with their input and result types declared there once; the internal handlers in `Application/` implement them.
- **Same store:** one PostgreSQL database, one `DbContext` per context for both sides. No separate read store, no event sourcing, no mediator (plain handlers, ADR 0003).
- **Scope:** CQRS applies to application use cases only (start or cancel a series, query statistics, and the like). The simulation loop (world step, decisions, events between contexts) is not split into commands and queries; event handlers (`IEventHandler<TEvent>`) are not use cases either.
- **Checked by the reviewer** (`.claude/agents/reviewer.md`): query handlers and read ports do not reference `Domain/` or aggregate repositories, except for an episode kept in memory for viewing; command handlers return nothing, a `Task`, or an id with the additions above. No architecture test library (decided with feature 0001: boundaries are kept by the compiler, a project reference checker and the reviewer).

## Rejected alternatives
- **No split (handlers as they come):** the problem this ADR solves.
- **Full CQRS with a separate read store or event sourcing:** sync, eventual consistency and replay for a single-user sandbox with one database; no measurable benefit now.
- **Queries through the domain model:** loads and tracks aggregates only to map them to DTOs; slower and couples screens to the domain.
- **A mediator library to dispatch commands and queries:** rejected in ADR 0003; folders and review checks give the same visibility without indirection.

## Consequences
- A reader or an agent knows from the folder whether code may change state.
- Read-side DTOs are deliberately separate from domain types; some mapping code is duplicated.
- Simple queries have a thin handler over a read port; accepted for one uniform shape.
- The reviewer recognizes commands and queries by folder and namespace (`*.Application.Commands.*`, `*.Application.Queries.*`), so the folder convention is part of the contract.
- The rules hold only as well as review applies them; a mechanical check can be added later if review misses violations.
