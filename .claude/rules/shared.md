---
paths:
  - "src/AiSandBox.SharedKernel/**/*.cs"
  - "src/AiSandBox.Simulation/**/*.cs"
  - "src/AiSandBox.Decision/**/*.cs"
  - "src/AiSandBox.Statistics/**/*.cs"
  - "src/AiSandBox.Integrations.*/**/*.cs"
  - "src/AiSandBox.Host/**/*.cs"
  - "src/AiSandBox.Api.Dtos/**/*.cs"
  - "src/AiSandBox.Migrations/**/*.cs"
---
# Shared backend rules

- Bounded contexts (`AiSandBox.Simulation`, `AiSandBox.Decision`, `AiSandBox.Statistics`): one project each, folders `Contracts/`, `Domain/`, `Application/`, `Infrastructure/`. Only types in `Contracts/` are `public`, plus one public DI module class in the project root (`<Context>Module` with `Add<Context>(this IServiceCollection, IConfiguration)`) that Host and the migration runner (`AiSandBox.Migrations`) call to register the context's internal services; everything else is `internal`.
- `InternalsVisibleTo` is allowed only for `AiSandBox.Migrations` (it needs the context's internal `DbContext`) and the context's `*.UnitTests` project.
- Reference another context only through its `Contracts/` (interfaces, models, events). Never use or expose its internals.
- `Domain/` does not depend on `Infrastructure/` or on external libraries (`AiSandBox.SharedKernel` is allowed).
- In `Domain/` and `Application/`: all randomness comes from the episode-seeded RNG, time from an injected `TimeProvider`. No `Random.Shared`, `new Random()`, `Guid.NewGuid()`, `DateTime.Now` or `DateTime.UtcNow` there. Ids and timestamps for persistence and infrastructure (for example `seriesId`) are created in `Infrastructure/` or Host.
- Episodes run in parallel: no shared mutable state between episodes (no static or singleton state that an episode writes).
- Use the terms from `docs/architecture/glossary.md`: `Actor` (never "Agent"), `DecisionMaker` (never "Policy"), `Observation`, `Action`, `Episode`.
- Use cases are plain handler classes called directly, each a command or a query (`.claude/rules/application.md`, ADR 0004). No MediatR or other mediator library.
- API DTOs are validated with FluentValidation in Host, before they are mapped to context contracts (contexts never see API DTOs). The domain enforces its own invariants in its own code.
- Events between contexts go through the in-process event bus: publish with `IEventPublisher`, handle with `IEventHandler<TEvent>` (both in `AiSandBox.SharedKernel`; the bus is implemented in Host).
- Failures throw typed exceptions from the `AppException` hierarchy with an error code. Do not catch them locally to translate them; Host and the worker each have one handling point. `AppException` and `ErrorCodes` live in `AiSandBox.SharedKernel` (ADR 0003).
- Expected outcomes (an actor hits a wall, an episode is lost) are results, never exceptions.
- Log through `ILogger` (Serilog and OpenTelemetry are configured in Host). Do not write logs to the database.
- Log levels of our code (the file gets `Debug` only when it is switched on, skill `debug-logs`):

  | Level | What |
  |---|---|
  | `Error` | An unexpected failure of the program, with the exception |
  | `Warning` | An expected failure of the program or a degraded state |
  | `Information` | Rare events: a series started, finished, was cancelled, with its result |
  | `Debug` | Details for finding a problem: episode start and end, every step (observation, decision, result) |

  - Nothing that happens per episode or per step is logged at `Information` or above, except a failure of the program. A lost episode or an invalid move is a game outcome, not a failure.
  - Messages are structured (named properties, no string interpolation). Arguments that exist only for a `Debug` message (for example a formatted observation) are not built when `Debug` is off.
  - Never pass secrets to a log call or put them into an exception message.
- Persistence: each context that stores data has its own `DbContext` and entity mappings in its `Infrastructure/`, in its own PostgreSQL schema. Never read or write another context's schema.
