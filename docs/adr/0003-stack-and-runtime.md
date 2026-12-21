# ADR 0003: Stack, error handling, persistence and background runtime

Status: accepted
Date: 2026-12-20

## Context
ADR 0002 fixed the module structure and left the stack and runtime open. Before the first features we need: platform version, UI hosting, API style, use-case style, validation, error handling, logging, event bus, how series survive restarts, and the database.

## Decision

### Platform and UI
- **.NET 11** (STS, released 2026-11-10, supported until 2028-11-14; [support policy](https://dotnet.microsoft.com/platform/support/policy/dotnet-core)).
- **Blazor WebAssembly** for the UI. UI internal architecture: open, decided before feature 0005 (UI).
- **API: MVC controllers**, not minimal API.

### Application code
- **Use cases are plain handler classes**, called directly (split into commands and queries: ADR 0004). No mediator library; MediatR in particular is not used (it is dual-licensed, RPL-1.5 or commercial, since 2025; [announcement](https://github.com/LuckyPennySoftware/MediatR/discussions/1105)).
- **Validation:** FluentValidation for API DTOs in Host, before they are mapped to context contracts; contexts never see API DTOs. The domain enforces its own invariants in its own code.
- **Context entry point for DI:** each context exposes one public module class in its project root (`<Context>Module.Add<Context>(this IServiceCollection, IConfiguration)`); Host and the migration runner call it; Host never touches internal types. `InternalsVisibleTo` is granted only to `AiSandBox.Migrations` (EF migrations need the internal `DbContext`) and the context's `*.UnitTests` project.
- **Time and ids:** `Domain/` and `Application/` get time from an injected `TimeProvider` and randomness from the episode-seeded RNG; ids and timestamps for persistence (for example `seriesId`) are created in `Infrastructure/` or Host.

### Errors
- Failures are **typed exceptions** (an `AppException` hierarchy with an error code), handled in **one** place: an `IExceptionHandler` in Host that returns `ProblemDetails` with the error code.
  - FluentValidation failures -> 400 with field errors.
  - Any other exception -> 500, no details exposed to the client, full log entry.
- **`AiSandBox.SharedKernel`**: a project with no dependencies that holds the `AppException` base, the `ErrorCodes` constants and basic shared value objects such as `Position`. It also holds the event bus interfaces (see Event bus) and the random number generator of the episodes (see Randomness and reruns), which Simulation and Decision both need. It stays minimal: no context-specific domain types. Bounded contexts, `AiSandBox.Integrations.AI`, `AiSandBox.Api.Dtos` and Host reference it; it is the one allowed shared reference besides another context's `Contracts/`.
- Domain value objects are never exposed to the UI: `AiSandBox.Api.Dtos` keeps its own DTOs and SignalR models (for example `PositionDto`). The duplication is deliberate.
- Exceptions do not cross HTTP. Host maps an `AppException` to `ProblemDetails` carrying the code; the Web API client throws one `ApiException(code)` built from the `ProblemDetails`, and the UI switches on the code. No per-type exception factory on the client.
- **Game outcomes are results, not exceptions.** Hitting a wall or losing an episode is a simulation result. Exceptions in the simulation loop mean real failures only.
- The **background worker** has its own single handling point: catch, log, mark the series `Failed` with an error code, notify the UI over SignalR.

### Logging and observability
- **Serilog + OpenTelemetry.** Full logs go to Serilog sinks, not to the database.
- **Errors go to the log (file and console), never to the database**, in full (exception, stack trace, TraceId). There are no error records in the database: with millions of episodes they would grow without limit, and a log file is limited in size and removed automatically. Internal exceptions are not shown in the UI.
- **The result of a series is application data, not logging:** the series itself stores its status and why it failed, and the UI shows that. Its exact fields are decided in spec 0007.
- **Details for debugging are our own `Debug` messages**, not framework tracing. The level is switched in `appsettings.json` without a restart: feature 0003 (log file, switch, and a skill that lets the agent enable it, read the log and restore the level). Old log files are removed by Serilog's own limit. Feature 0007 adds the series and episode ids to the log lines.

### Randomness and reruns
Decided in spec 0004 (requirement 12).
- **Our own generator:** PCG32 (XSH-RR, 64-bit state) in `AiSandBox.SharedKernel`, checked against its published reference output, with bounded numbers without bias. Not `System.Random`: the same seed can give other numbers in another major version of .NET.
- **Separate sequences from one episode seed:** 0 for the map, the actor's id for its brain. So the map does not depend on the brain, and nothing depends on hash codes or on the order of a collection.
- **Guarantee:** the same setup, the same seed and the same version of our code give the same episode, step by step, when the brain is deterministic.
- **No guarantee across versions:** a change of the rules or of a brain can change what a seed gives. So an old episode is viewed from its recording, which needs no brain and no rules, and is not run again.

### Event bus
- A **simple in-process event bus of our own**, thread-safe (events from parallel episodes arrive concurrently).
- Interfaces `IEventPublisher` and `IEventHandler<TEvent>` live in `AiSandBox.SharedKernel`; the implementation lives in Host. Simulation publishes its events through `IEventPublisher`; Statistics and Host (SignalR progress) implement handlers, registered through DI. Event types stay in the publishing context's `Contracts/`.

### Background worker and recovery
- **Series state is persisted** in the database: settings, seed, completed episodes and their results.
- **Recovery works at episode level** (and so will pausing a series, if it is added). After a restart the worker reruns only unfinished episodes. Each episode's seed is derived from the series seed and the episode number, so a rerun is identical as long as code, configuration and brains are unchanged and deterministic (exact guarantee: Randomness and reruns).
- **No per-step database writes.** Steps are buffered in memory and saved only when the episode matches the save condition.
- **A training run is a non-resumable batch:** `Running -> Completed | Failed`. How a user cancels one is decided with the first training feature. A training run trains an ML model (see glossary); unlike a series it is never resumed. When the worker starts, every training run still `Running` is marked `Failed` ("interrupted") and reported to the UI.
- Worker mechanism (hosted service type, queue) is an implementation detail.

### Database
- **PostgreSQL, EF Core Code First, one schema per context.** Each context's `DbContext` and entity mappings live in its own `Infrastructure/`. A context gets a `DbContext` and a schema when it has data to store (Decision has none yet).
- **`AiSandBox.Migrations`** (separate project): migrations of all contexts (via `MigrationsAssembly`), a console migration runner, SQL scripts, seeds, views.
- **Integration tests** use Testcontainers with their own PostgreSQL container, never the local Compose database (`compose.yaml`, container `aisandbox-postgres`).
- **No credentials in the repository**, not even local ones: .NET user secrets and a git-ignored `.env`, both written by `engineering/setup-local-db.ps1`.
- **No business logic in the database:** no data-changing triggers or stored procedures. Views and materialized views for statistics are allowed, but a context's views read only its own schema.

## Resolves (from ADR 0002 "Open")
.NET version; UI hosting (UI architecture still open); database; background worker mechanism (behavior decided, mechanism left to implementation).

## Rejected alternatives
- **Minimal API:** equivalent capabilities in .NET 11 (endpoint filters, built-in validation, versioning) and identical to clients. Controllers were chosen because one class per resource with fully attributed actions is easier for humans to read and review, and gives agent-written endpoints one uniform convention.
- **MediatR or another mediator:** adds indirection and a licensed dependency; plain handlers are enough for an in-process call.
- **Result types for errors:** one exception path and one handler are simpler to keep consistent across controllers and the worker; game outcomes are modeled as results anyway.
- **Error records in the database** (the first version of this ADR, changed 2026-12-21): unbounded growth when many episodes fail, and cleaning needs a script.
- **Per-step persistence:** too many writes for parallel episodes; episode-level recovery with derived seeds gives the same guarantees.
- **Business logic in the database:** splits rules between C# and SQL and breaks context boundaries.

## Consequences
- Every context shares one PostgreSQL database but owns its schema; cross-context reads go through contracts, never through another schema.
- Error codes become part of the public contract with the UI; changing one is a contract change.
- A change of the random draws or of the seed derivation makes an unfinished series continue with other episodes than it would have had. A reference episode in the unit tests makes a change of the draws visible; the derivation gets its own reference test with feature 0007.
- .NET 11 support ends 2028-11-14; plan the move to .NET 12 (LTS) before then.

## Still open
The single list of open decisions; every TBD in `.claude/rules/` and the docs must appear here.

| Open decision | When | TBD marker in |
|---|---|---|
| UI internal architecture and component library (MudBlazor proposed) | before feature 0005 (UI) | `rules/frontend.md` |
| ML inference: in-process ONNX vs model service in Docker | before the first AI brain | `rules/ml.md` |
| ML training language and frameworks (Python, Stable-Baselines3 proposed) | before the first training feature | `rules/ml.md` |
| How `Integrations.AI` plugs into Decision (`IDecisionMaker` is internal to Decision) | before the first AI brain | `rules/integrations.md`, `rules/decision.md` |
| Integration protocol policy (when HTTP, when gRPC) | before the first integration | `rules/integrations.md`, `stages/plan.md` |
| App under test and base URL for e2e tests | feature 0006 | `rules/tests.md` |
| Series lifecycle and durability: when an accepted series is persisted (before its id is returned?), states and transitions (queued, running, cancelling, cancelled, completed, failed, interrupted), user cancellation vs shutdown vs failure, cancel/complete races, no automatic restart of a user-cancelled series | feature 0007 | - |
| Failed episodes in a series: whether the series continues after an episode fails, and when it stops (for example after the same error repeats N times) | feature 0007 | - |
| Statistics consistency on episode rerun: stable episode identity, idempotent results, no double counting or lost results across a crash | feature 0008 | - |
| Event bus semantics: ordering per episode, whether publishers wait, handler failure, bounds and backpressure; a disconnected SignalR client never affects stored results | feature 0008 | - |
| Progress volume: per-step `StepCompleted` at scale (100,000 episodes x 1,000 steps = 100 million events); what Statistics really needs; benchmark with no UI connected. Direction from the product vision: step-by-step updates over SignalR only for a single episode watched live; series send overall progress (today `rules/host-api.md` and the overview diagram still relay every step). Pacing of the live view (delay between steps or step on demand): UI spec | feature 0007 | `rules/host-api.md` |
| Step buffer memory: limits per episode, an off switch when nothing is saved, compact deltas, policy for oversized recordings | feature 0008 | - |
| Episode recording storage. Proposed, still to be discussed: one table for all environments in PostgreSQL; header in columns (episode, series, brains, seed, outcome, step count, environment type, format version, date); body (initial state and per-step changes) in `jsonb`; a format version in every recording so old ones stay readable; episode results and statistics stay relational. Rejected for now: a NoSQL store (another service, no measured need). Escape hatch for very large recordings: body in compressed files, header stays in PostgreSQL. Check EF Core + Npgsql `jsonb` mapping in the plan | feature 0008 | - |
