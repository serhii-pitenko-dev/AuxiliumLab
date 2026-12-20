# Specs

Process: see the [development workflow](../.claude/skills/architect/SKILL.md#flow).

One folder per feature: `NNNN-short-name/` (4-digit sequence, kebab-case), created by `/architect`.

| File | Content | Written by |
|---|---|---|
| `spec.md` | Requirements, acceptance criteria, `depends_on`; `status: draft | approved` | architect + user |
| `plan.md` | Implementation, test and review scope | architect |
| `state.md` | Stage, mode, branch, loop rounds, findings, blocker | architect |
| `reports/` | `spec-review.md`, `implement-<n>.md`, `test-<round>.md`, `review-<round>.md` | architect, subagents |

`runs/` holds batch run summaries. An approved `spec.md` is read-only for Claude (hook `guard-specs`).

## Queue
Order for `/architect queue`. A feature runs only when its spec is approved and its `depends_on` features are done.

| # | Feature | Depends on |
|---|---|---|
| 0001 | Solution skeleton (interactive pilot of the workflow) | |
| 0002 | PostgreSQL + Docker | 0001 |
| 0003 | Debug tracing: switch on full Serilog tracing to a file for one run; skill for the agent to enable it, read the log and delete the file | 0001 |
| 0004 | Grid simulation on the database (adds per-series tracing scope) | 0002, 0003 |
| 0005 | UI | 0004 |

After 0005: batch mode (`/architect queue`) for the following features. Folders are created by `/architect` when a feature starts.
