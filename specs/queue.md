# Feature queue

The plan: order of features and their dependencies. This table is the only place where dependencies are recorded. It changes only when the plan changes. Read by `/architect queue` (batch mode); workflow: [SKILL.md](../.claude/skills/architect/SKILL.md#flow).

Rules:
- Order in the table is the order of work. A feature starts only when its spec is approved and the features in its "Depends on" column are `done`. Its branch starts from `main` and merges those not yet in `main` (see Git in SKILL.md).
- No status here. A feature's status is derived when needed: no `specs/<feature>/` folder means planned; otherwise `spec.md` `status` and `state.md` `stage`.

| Id | Name | Depends on |
|---|---|---|
| 0001 | Solution skeleton (interactive pilot of the workflow) | |
| 0002 | PostgreSQL + Docker | 0001 |
| 0003 | Debug logging: log file, level switched in `appsettings.json` without a restart; skill for the agent to enable `Debug` and read the log | 0001 |
| 0004 | Grid simulation on the database (adds series and episode ids to the log lines) | 0002, 0003 |
| 0005 | UI | 0004 |
| 0006 | Basic end-to-end tests (Playwright), separate test project | 0005 |

After 0006: batch mode (`/architect queue`) for the following features.
