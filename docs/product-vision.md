# Product vision: AiSandBox

The whole picture of the product: what it is for and what it should be able to do. Not a plan and not the current state: the current state is in `docs/architecture/overview.md`, the order of work in `specs/queue.md`. Each feature's spec decides its scope. Build for the current feature: keep these capabilities possible, do not implement them early. When a decision would block one of them, raise it with the user (ADR).

## Purpose
AiSandBox is a non-commercial, extensible platform for researching, training, running and comparing AI decision-making algorithms (brains) in simulated and game environments. It is also a showcase of modern .NET architecture, spec-driven development and agentic AI-assisted development.

## Goals
- Compare brains on the same setups by statistics: success rate, steps and other metrics.
- Train models with reinforcement learning, manage them, and compare trained models and their versions.
- Reusable simulation environments, configurable per run.
- Large batch simulations that use all cores (episodes in parallel, ADR 0002).
- Watch and replay recorded episodes.

## Capabilities
- **Brains:** Random, A*, Scripted; trained models (AI brain); external AI providers.
- **Environments:** a configurable grid where actors look for an exit; enemies to avoid; several actors, including several intelligent actors (multi-agent); resource management; strategic decisions; third-party open-source games through adapters.
- **Runs and statistics:** series of episodes, large batch simulations, statistics and comparison of brains.
- **Training and models:** training runs, model management, comparison of model versions, batch evaluation. ML stack proposed: Python with Stable-Baselines3; inference in-process (ONNX) or as a model service in Docker (open, ADR 0003).
- **Replay:** recorded episodes viewed step by step.
- **UI:** a Blazor UI to configure runs, follow them and see results.
- **Integration:** external services in Docker behind versioned contracts (gRPC proposed; protocol policy open, ADR 0003).

## Not goals
- A commercial product.
- Several users: AiSandBox is a sandbox for one user, with no sign-in and no per-user data (ADR 0004 relies on this).

## Design principles that follow
- Brains and AI providers plug in behind one `IDecisionService` (ADR 0002); Simulation does not know which brain decides.
- How several environments coexist is decided when the second environment is specced, not earlier.
- Open questions these capabilities raise are tracked in "Still open" of ADR 0003.
