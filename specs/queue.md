# Feature queue

The plan: order of features and their dependencies. This table is the only place where dependencies are recorded. It changes only when the plan changes. Read by `/architect queue` (batch mode); workflow: [SKILL.md](../.claude/skills/architect/SKILL.md#flow).

Rules:
- Order in the table is the order of work. A feature starts only when its spec is approved and the features in its "Depends on" column are `done`. Its branch starts from `main` and merges those not yet in `main`; in a batch run it starts from the batch branch, which must contain them (see Git in SKILL.md).
- No status here. A feature's status is derived when needed: no `specs/<feature>/` folder means planned; otherwise `status` in `spec.md`, `stage` and `status` in `state.md` (a parked feature keeps its stage).

| Id | Name | Depends on |
|---|---|---|
| 0001 | Solution skeleton (interactive pilot of the workflow) | |
| 0002 | PostgreSQL + Docker | 0001 |
| 0003 | Debug logging: log file, level switched in `appsettings.json` without a restart; skill for the agent to enable `Debug` and read the log | 0001 |
| 0004 | Simulation engine: grid, one actor with the Random brain, exit, one repeatable episode; no database, no API | 0003 |
| 0007 | Series on the database: background worker, parallel episodes, API (start, stop, stop all, resume, cancel, progress), continuing after a crash; adds series and episode ids to the log lines | 0002, 0004 |
| 0008 | Results: statistics, episode recordings, loading a recorded state | 0007 |
| 0005 | UI | 0008 |
| 0011 | Diagonal movement: four more actions, before the first trained model | 0005 |
| 0009 | Actor vision: limited sight, objects that are not transparent block it (before the first trained model) | 0005, 0011 |
| 0012 | Go-right brain: a simple algorithm without learning that uses the vision and remembers what it has seen | 0009, 0011 |
| 0013 | Model training: a model learns in a Python container and plays as a brain; training in the UI, one queue with the series | 0009, 0011, 0012 |
| 0010 | Small improvements of the UI, collected in one spec | 0005, 0009, 0013 |
| 0015 | Maps up to 150x100 and free stages of a training | 0010, 0013 |
| 0014 | Enemies: they catch the hero; brains Random, Chaser and trained models; training of the hero, the enemies or both | 0009, 0011, 0012, 0013, 0015 |
| 0019 | Charts in the statistics: how a training goes, how different brains compare on different maps | 0014 |
| 0021 | Improvements of the UI, the statistics and the enemies, and faster tests, collected in one spec | 0010, 0014, 0015, 0019 |
| 0023 | Training settings: enemies by hand for every stage, smaller maps, enemies must fit, a penalty for a hit into a wall; one chosen actor with the probabilities of its moves in the player | 0021 |
| 0024 | Wider use of Codex as a reviewer: where it reviews more than specs, with which triggers and budget; changes the workflow, not the program | |
| 0022 | Experiments: 2 to 10 trainings in which only the chosen settings differ, started together and compared in one table | 0019, 0021, 0023 |
| 0017 | Abilities: running with stamina, shouts of the enemies that the others hear, a cone of vision; for hero and enemies, also in trainings | 0014, 0022, 0023 |
| 0018 | The other algorithms of Stable-Baselines3 for discrete actions, chosen for the hero and for the enemies in runs, series and the viewer | 0014, 0017 |
| 0020 | Saving charts that the user has set up in the statistics (optional, for later; how they are saved is open) | 0019 |
| 0016 | Ready map in the UI: start a series from a step of a recording or from a map given as JSON (optional, for later) | 0014 |
| 0006 | Basic end-to-end tests (Playwright), separate test project (optional, for later) | 0005 |

First batch run: `/architect queue 0002 0003 0004` (user decision, 2026-12-21).
Next batch run: `/architect queue 0010 0015 0014`, in this order (user decision, 2026-12-25).
Order after 0021: 0023, 0024, 0022, 0017, 0018; then optional, for later: 0020, 0016, 0006 (user decision, 2027-01-01).
