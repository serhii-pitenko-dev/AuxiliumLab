# Feature queue

Order of work and status per feature. Read by `/architect queue` (batch mode); workflow: [SKILL.md](../.claude/skills/architect/SKILL.md#flow).

Rules:
- Order in the table is the order of work. A feature starts only when its spec is approved and its `depends_on` features are `done`.
- This file is edited only on `main`, by the Architect (see Git in SKILL.md).
- `spec.md` (approval) and `state.md` (stage) are the source of truth for a feature; `status` here is their summary. On conflict they win and this file is corrected.

| Status | Meaning |
|---|---|
| `planned` | In the queue, no spec yet; the id is reserved |
| `specced` | `spec.md` is a draft (spec or spec-review stage) |
| `approved` | Spec approved, work not started |
| `in-progress` | Plan, implement, test or review |
| `done` | Stage `done` on the feature branch |
| `parked` | Blocked; reason in `state.md` |

| Id | Name | Status | Depends on |
|---|---|---|---|
| 0001 | Solution skeleton (interactive pilot of the workflow) | planned | |
| 0002 | PostgreSQL + Docker | planned | 0001 |
| 0003 | Debug tracing: switch on full Serilog tracing to a file for one run; skill for the agent to enable it, read the log and delete the file | planned | 0001 |
| 0004 | Grid simulation on the database (adds per-series tracing scope) | planned | 0002, 0003 |
| 0005 | UI | planned | 0004 |

After 0005: batch mode (`/architect queue`) for the following features.
