# Product vision: AiSandBox

The whole picture of the product: what it is for and what it should be able to do. Not a plan and not the current state: the current state is in `docs/architecture/overview.md`, the order of work in `specs/queue.md`. Each feature's spec decides its scope. Build for the current feature and do not implement these capabilities early. When a decision would close off one of the directions below, raise it with the user (ADR). The lists name examples: they do not promise that each example, or every combination of brain and environment, will be supported.

## Purpose
AiSandBox is a non-commercial, extensible platform for researching, training, running and comparing AI decision-making algorithms (brains) in simulated and game environments. It is also a showcase of modern .NET architecture, spec-driven development and agentic AI-assisted development.

## Goals
- Compare brains and trained model versions under the same conditions: the same environment configuration, scenarios and limits. Metrics depend on the environment, for example success rate and number of steps.
- Train models with reinforcement learning, keep their versions and compare them.
- Reusable simulation environments with configurable rules and scenarios.
- Large batch simulations that run efficiently within the resources the user allows.
- Inspect recorded episodes step by step.

## Capabilities
- **Brains**, for example: Random, A*, Scripted; trained models; external AI providers.
- **Environments**, for example: a configurable grid where actors look for an exit; enemies to avoid; several actors, each with its own brain (multi-agent); resource management; strategic decisions; selected third-party open-source games through adapters.
- **Runs and statistics:** a single episode watched live in the UI, step by step; series of episodes and large batch runs, followed by their overall progress; statistics and comparison of brains.
- **Training and models:** training runs; trained model versions saved with their training settings and results; an evaluation series that runs a saved version without further training; comparison of results across versions.
- **Recording and replay:** the user sets the conditions under which an episode is recorded, and only matching episodes are saved; a recording is viewed step by step without asking the brain to decide again; aggregate results are kept even when detailed recording is off.
- **UI:** configure runs, follow them, inspect results and recordings.
- **Integration:** connect compatible external brains and environments, such as AI providers and games.

## Not goals
- A commercial product.
- Several users: one user, no accounts, no shared workspaces, no partitioning of data by user.
- Running anywhere but the user's own machine: no remote or public access. Changing this needs its own decision (ADR) on access protection.
