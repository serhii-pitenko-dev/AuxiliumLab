# ADR 0002: Backend as a modular monolith of bounded contexts

Status: accepted
Date: 2026-12-20

## Context
AiSandBox simulates actors in a grid world. Each actor's next action is chosen by a decision maker ("brain"): random, A*, scripted, later a trained AI model behind gRPC/Docker. We run series of episodes and compare brains by statistics.
We need clear boundaries that agents can follow and reviewers can check, without the operational cost of separate services.

## Decision
- The backend is a **modular monolith**. Each module is a **bounded context** with its own onion: `Domain/`, `Application/`, `Infrastructure/`, plus a public `Contracts/`.
- **One project per context**; layers are folders inside it. Only `Contracts/` is public; everything else is `internal` (amended by ADR 0003: plus one public DI module class, and `InternalsVisibleTo` for Migrations and unit tests).
- Contexts talk to each other **only through contracts**: interfaces and models in `Contracts/`, and events over an in-process event bus. (The bus does not exist yet: it comes with the first feature that needs it, spec 0008.)
- **`AiSandBox.Host` is the only external door**. The UI talks only to the Host API (HTTP) using `AiSandBox.Api.Dtos`.
- The UI and integrations do **not** use the onion; they have a simplified structure.
- Contexts:
  - `AiSandBox.Simulation`: world, actors, episode loop, end conditions, saving episodes.
  - `AiSandBox.Decision`: the single entry point for decisions; assigns a brain per actor, groups actors per brain, batches AI calls.
  - `AiSandBox.Statistics`: the meaning of the results: rates, averages, comparison of series. Asks Simulation through its contract at the moment of a query and stores nothing (amended by spec 0008; before: consumes simulation events).
- Dependencies: Simulation -> none; Decision, Statistics, Integrations.AI -> `Simulation.Contracts`; Api.Dtos -> none; Host -> all contexts and Api.Dtos; Web -> Api.Dtos. (Amended by ADR 0003: all of these except Web may also reference `AiSandBox.SharedKernel`. Amended by ADR 0006: Integrations.AI may also reference `Decision.Contracts`. Current picture in `docs/architecture/overview.md`.)
- Determinism: all randomness in logic comes from the episode-seeded RNG, so an episode can be replayed from its seed (what exactly a rerun guarantees: "Randomness and reruns" in ADR 0003).
- **Episodes of a series run in parallel and independently.** Consequences:
  1. `IDecisionService.StartEpisode(setup)` returns a per-episode session (`IEpisodeDecisions`); `DecideAsync` is called on that session. The service itself keeps no per-episode state.
  2. No shared mutable state between episodes: each has its own world, its own seeded RNG and its own decision session.
  3. The in-process event bus, when it comes, is thread-safe: events from many episodes arrive concurrently.
  4. The degree of parallelism is configurable: Random and A* are CPU-bound, the AI brain is bound by the capacity of the model service.
  The concrete mechanism (for example `Parallel.ForEachAsync`) is a plan detail.
- **A series runs in a background worker, never inside an HTTP request.** The request queues the series and returns a `seriesId` immediately; a series can be stopped, resumed and cancelled. The UI reads the progress from the API; the UI polls it (amended by spec 0007 and ADR 0005). Responsibilities:
  - Host accepts the request, hosts the background worker and answers questions about the progress.
  - `Simulation.Application` orchestrates the series: parallel episodes, seeds, decision sessions, events, saving.
  - `Simulation.Domain` holds the rules: world building, step, end conditions.

Structure, flow and diagrams: `docs/architecture/overview.md`. Terms: `docs/architecture/glossary.md`.

## Rejected alternatives
- **Global layers, only Domain split by context** (one Application and one Infrastructure for everything): contexts leak into each other through the shared Application layer; boundaries cannot be enforced by the compiler.
- **Separate Environment context** next to Simulation: the step loop is thin and uses the same model as the world; splitting it would create a context with no model of its own and a chatty interface.
- **Decision makers called per actor directly by Simulation, or the Host picking the implementation**: brain assignment, grouping and batching of AI calls would leak into Simulation or Host. Decision must own them behind one `IDecisionService`.

## Consequences
- The compiler enforces boundaries (`internal`), and reviewers check one simple invariant: no reference to another context except its `Contracts/`.
- Adding a brain touches only Decision (or an integration that plugs into it).
- Parallel episodes make series fast on many cores, at the price of thread safety where their results come together (the run of a series, later the event bus).
- Statistics can grow without touching Simulation, as long as Simulation's contract offers enough data (amended by spec 0008).
- More projects and contract types than a single-project app; acceptable for the boundaries gained.

## Open (separate ADRs)
Kept as written for history. Current status: "Still open" in ADR 0003.
- How `Integrations.AI` plugs into Decision. (resolved by ADR 0006)
- UI hosting (Blazor Server vs WebAssembly) and UI architecture. (hosting resolved by ADR 0003, UI architecture by ADR 0005)
- Database. (resolved by ADR 0003)
- .NET version. (resolved by ADR 0003)
- ML inference: in-process ONNX vs model service in Docker. (resolved by ADR 0006: ONNX in Host)
- Background worker mechanism: hosted service, queue type, queue persistence, behavior on restart. (behavior resolved by ADR 0003; mechanism is an implementation detail)
