# AuxiliumLab

Main-session context. Subagents do not get this file (`omitClaudeMd: true`); their rules live in `.claude/agents/<role>.md`.
Keep under 100 lines.

## Stack
- Backend: .NET (version TBD), ASP.NET Core, EF Core, PostgreSQL.
- Frontend: Blazor WebAssembly (UI library TBD, MudBlazor proposed).
- ML: Python (TBD), models exported to ONNX for .NET inference.

## Commands
- Build: `dotnet build` (solution file TBD)
- Test: `dotnet test`
- Run: TBD
- Preflight: `pwsh -NoProfile -File .claude/skills/architect/scripts/preflight.ps1`

## Repository map
- `src/` application projects (names TBD; rule `paths:` are empty until agreed)
- `tests/` test projects
- `ml/` training code
- `docs/architecture/` what the system is and why (`overview.md`, `layers.md`)
- `docs/adr/` architecture decisions
- `specs/<NNNN-short-name>/` one folder per feature: `spec.md`, `plan.md`, `state.md`, `reports/`
- `.claude/` how we work: agents, rules, skills, hooks

## Workflow
- Development workflow: [.claude/skills/architect/SKILL.md](.claude/skills/architect/SKILL.md#flow) (single source).
- `/architect` new features, `/architect <id>` resume, `/architect queue` implement approved features unattended.
- Roles: architect (main session, skill); implementer, tester, reviewer (subagents).
- An approved `spec.md` is read-only for Claude (hook `guard-specs`). Only the user changes its status.

## Invariants
- Dependencies point inward: Domain <- Application <- Infrastructure / Web. See `docs/architecture/layers.md`.
- Spec is the source of truth for behavior; code and tests follow the spec, not the other way round.
- PostgreSQL is the only relational database.
- TBD
