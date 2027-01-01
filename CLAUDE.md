# AuxiliumLab

Repository AuxiliumLab; the product built here is AiSandBox (projects `AiSandBox.*`).
Main-session context. Subagents do not get this file (`omitClaudeMd: true`); their rules live in `.claude/agents/<role>.md`.
Keep under 100 lines.

## Stack
- Backend: .NET 11 modular monolith of bounded contexts (ADR 0002, 0003): MVC controllers, plain handler classes (no MediatR) split into commands and queries (lightweight CQRS, ADR 0004), FluentValidation, Serilog + OpenTelemetry.
- Database: PostgreSQL, EF Core Code First, one schema and `DbContext` per context that stores data; migrations in `AiSandBox.Migrations` (ADR 0003).
- Frontend: Blazor WebAssembly with MudBlazor, folders by feature, one typed API client, progress by polling (ADR 0005).
- ML: training with PPO of Stable-Baselines3 (Python) in a container, called by Host through gRPC; trained models run in Host with ONNX (ADR 0006).

## Repository map
- `src/AiSandBox.Simulation`, `src/AiSandBox.Decision`, `src/AiSandBox.Statistics`: bounded contexts (`Contracts/` and one DI module class public; `Domain/`, `Application/`, `Infrastructure/` internal)
- `src/AiSandBox.Integrations.AI`: gRPC client of the trainer and ONNX, nowhere else
- `src/AiSandBox.Host`: the only external door (API, DI); `src/AiSandBox.Api.Dtos`: DTOs for the UI
- `src/AiSandBox.SharedKernel`: `AppException`, `ErrorCodes`, basic value objects, the random number generator of the episodes; minimal, no dependencies
- `src/AiSandBox.UI.Web`: UI; `src/AiSandBox.Migrations`: migrations of all contexts, runner (`dotnet run --project src/AiSandBox.Migrations`), SQL scripts, seeds, views
- `compose.yaml`: local PostgreSQL and the trainer (`docker compose up -d --wait`; it does not rebuild the trainer: after a change in `ml/` or `contracts/` first `docker compose build trainer`); `engineering/setup-local-db.ps1`: credentials of the database, run once
- `contracts/`: `.proto` files; `tests/AiSandBox.<Context>.UnitTests`, `tests/AiSandBox.Host.UnitTests`, `tests/AiSandBox.UI.Web.UnitTests`: unit tests; `tests/AiSandBox.IntegrationTests` and `tests/AiSandBox.Heavy.IntegrationTests` (the long ones): tests on PostgreSQL (need Docker); `engineering/`: checks that do not depend on Claude (`check-references.ps1`: allowed project references; `full-tests.ps1`: `affected` runs only the tests that a change can affect, for use during work; `run` is the full test run, once per spec at its end, started by the main session; `check` its verdict, `merge` the merge into `main`); `ml/`: the trainer, its tests in `ml/tests`
- Logs of Host: `src/AiSandBox.Host/logs/` (git-ignored); `Debug` of our code: `Serilog:MinimumLevel:Override:AiSandBox` in `appsettings.json`, no restart; skill `debug-logs`
- `docs/product-vision.md`: where the product is going (direction, not commitment); `docs/architecture/`: `overview.md` (structure, dependencies, flow), `glossary.md` (terms); `docs/adr/`: decisions; `docs/review-log.md`: critical errors that the external reviews found
- `specs/queue.md`: feature order and dependencies (the only place for dependencies); `specs/<NNNN-short-name>/`: one folder per feature: `spec.md`, `plan.md`, `state.md`, `reports/`
- `.claude/`: how we work: agents, rules, skills, hooks
- `.review/` (git-ignored, temporary): file exchange with the external AI reviewer (ChatGPT in a local Codex session; Claude opens it, sends the request and is woken by the answer: `.claude/skills/architect/codex-review.md`). `<id>-request.md`: written by Claude (prompt + material to review); `<id>-response.md`: written by the reviewer. Outcomes are recorded in `specs/<feature>/reports/` (committed); the files are deleted when the review is done. Details: `stages/spec-review.md`.

## Workflow
- Development workflow: [.claude/skills/architect/SKILL.md](.claude/skills/architect/SKILL.md#flow) (single source).
- `/architect` new features, `/architect <id>` resume (`<id>` = 4 digits, e.g. `0004`), `/architect queue <ids>` implement approved features unattended.
- Roles: architect (main session, skill); implementer, tester, reviewer (subagents).
- Only the user approves a spec: the Architect sets `status: approved` only after the user's explicit approval. An approved `spec.md` is read-only for Claude (hook `guard-specs`); only the user reopens it.

## While the user tests
- While the user tests the program, nothing in the repository folder changes without their permission (user rule, 2026-12-27): no builds, tests or other `dotnet` commands, no file changes, no branch switches or merges, no restart of Host or Docker. Host runs from this folder on the local database. Reading is fine.
- Unclear whether they test (Host runs, or they said so): ask and wait. An approval of the work itself is not this permission. Drafts are written outside the folder and sent as files.

## Invariants
- Spec is the source of truth for behavior; code and tests follow the spec, not the other way round.
- A context references another context only through its `Contracts/`, never its internals.
- `Domain/` does not depend on `Infrastructure/` or on external libraries (`AiSandBox.SharedKernel` is allowed).
- In `Domain/` and `Application/` of the contexts all randomness comes from the episode-seeded RNG and time from an injected `TimeProvider` (no `Random.Shared`, `new Random()`, `Guid.NewGuid()`, `DateTime.Now`/`UtcNow`).
- No shared mutable state between episodes (they run in parallel): own world, RNG and decision session each.
