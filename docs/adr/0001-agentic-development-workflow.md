# ADR 0001: Agentic development workflow

Status: accepted
Date: 2026-12-20

## Context
Features are built with Claude Code agents, with the user as product owner and technical decision maker.
Agent context must stay small and role-specific; critical rules must hold even when a model forgets them.

## Decision
- `.claude/` describes how we work; `docs/` and `specs/` describe what we build.
- The development workflow is defined in one place: [.claude/skills/architect/SKILL.md](../../.claude/skills/architect/SKILL.md#flow). Architect is the main session with that skill, because it needs a dialogue with the user; batch mode (`/architect queue`) implements approved specs unattended.
- Implementer, tester and reviewer are subagents with `omitClaudeMd: true`; their rules live in the agent file body.
- Area rules (`.claude/rules/`) load by `paths:`. Path rules load only after the first touch of a matching file (verified 2026-12-19), so agents read the relevant rule before their first write.
- Each feature lives in `specs/NNNN-short-name/` with `spec.md`, `plan.md`, `state.md`, `reports/`.
- Specs get an external review by ChatGPT (manual), exchanged through git-ignored files in `.review/` and recorded in `reports/spec-review.md` with a decision per finding.
- Hooks enforce what must always hold: `guard-specs` (approved spec is read-only for Edit/Write; a change through Bash is not caught yet, see `stages/batch.md`), `verify-build` (sends the implementer back while the build, the project reference checker or the unit tests are red, up to 3 times; then the Architect re-checks and a still-red result is a blocker).
- No further agents until a real feature shows a need (an ML agent is deferred).
- Rules contain only project-specific decisions, conventions where reasonable people differ, and TBD placeholders. Test: "would you tell this to an experienced .NET developer new to this project?" New rules are added after an agent actually got something wrong.
- General correctness (async misuse, missing CancellationToken, nullability) is enforced by analyzers through the build, not by rules. Enabled in feature 0001: .NET analyzers with `AnalysisMode` Recommended and warnings as errors for all projects (`Directory.Build.props`), CA2016 as error (`.editorconfig`). The VSTHRD rules (Microsoft.VisualStudio.Threading) are not enabled.

## Consequences
- Small, predictable subagent context; more files to keep consistent.
- Rule `paths:` use the project names from ADR 0002 and 0003; renaming a project means updating the matching rule.
- Hooks and scripts require PowerShell 7 (`pwsh`) and the .NET SDK on the machine.
