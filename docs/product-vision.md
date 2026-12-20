# Product vision: AiSandBox

Direction, not commitment. Each feature's spec decides its scope; approved requirements live in `specs/`, decisions in `docs/adr/`. Build for the current feature: keep the directions below possible, do not implement them early. When a decision would block one of them, raise it with the user (ADR).

## Purpose
AiSandBox is a non-commercial, extensible platform for researching, training, running and comparing AI decision-making algorithms (brains) in simulated and game environments. It is also a showcase of modern .NET architecture, spec-driven development and agentic AI-assisted development.

## Goals
- Compare brains on the same setups by statistics: success rate, steps, and later other metrics.
- Train models with reinforcement learning, manage them, and compare trained models and their versions.
- Reusable simulation environments, configurable per run.
- Large batch simulations that use all cores (episodes in parallel, ADR 0002).
- Watch and replay recorded episodes.

## Now: first iteration (features 0001-0006, `specs/queue.md`)
A configurable grid; one actor with the Random brain looks for the exit; a series of N episodes; statistics; PostgreSQL; a Blazor UI; basic end-to-end tests. No AI.

## Later (order not fixed)
- **Brains:** A* and Scripted; trained models (AI brain); external AI providers.
- **Environments:** enemies to avoid; several actors, then several intelligent actors (multi-agent); resource management; strategic decisions; third-party open-source games through adapters.
- **Training and models:** training runs, model management, comparison of model versions, batch evaluation. ML stack proposed: Python with Stable-Baselines3; inference in-process (ONNX) or as a model service in Docker (open, ADR 0003).
- **Integration:** external services in Docker behind versioned contracts (gRPC proposed; protocol policy open, ADR 0003).
- **Replay:** recorded episodes viewed step by step.

## Not goals
- A commercial product.
- Several users at the same time: it is a single-user sandbox (ADR 0004 relies on this).

## What this means for design now
- New brains and AI providers plug in behind one `IDecisionService` (ADR 0002); Simulation does not know which brain decides.
- There is one environment today, the grid in the Simulation context. How several environments coexist is decided when the second one is specced, not earlier.
- Questions the later directions raise for feature 0004 (series lifecycle, event volume, step recording, replay vs rerun) are listed in "Still open" of ADR 0003.
