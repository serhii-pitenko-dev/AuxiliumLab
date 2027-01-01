# Plan: 0021-ui-improvements-2

Spec: `spec.md` (approved 2026-12-27). Branch: `feature/0021-ui-improvements-2` from `main`, merged dependencies: none.

Order: part T, A, B, C, D, then *Last*. One implementer session per task group (table below), a commit after each. The tester works part by part too; the five slices together are test round 1.

## Decisions

### Part T
- **One shared PostgreSQL server per test process.** `PostgresServer.GetSharedAsync()` starts one container lazily (one `Task` for all askers) for all classes that do not stop, pause or block their server; an `[AssemblyCleanup]` disposes it. It gets `max_connections=500`, because the databases of all tests live in it. `RecordingViewingTests`, `SeriesRestartTests`, `SeriesUnwritableDatabaseTests`, `VisionTests` and `DatabaseHealthTests` keep servers of their own. Migration and runner tests use the shared server with an empty database of their own.
- **Template per server.** The first `CreateMigratedDatabaseAsync` of a server creates `template_<guid>`, runs the real runner on it, sets `ALLOW_CONNECTIONS false`, waits until `pg_stat_activity` has no connection to it, and only then completes the one shared `Task`; every caller then runs `CREATE DATABASE ... TEMPLATE ...`. The work of the template has its own token, not that of the first test, so one cancelled test does not break the others. A failed template keeps its exception with the output of the runner (password replaced), and every asker fails with it.
- **`AiSandBox.Heavy.IntegrationTests`**: `TrainingBySpecTests`, `LostTrainingPointsTests` (the method `LostDatabaseLosesAtMostTheLastPoint` with its 15 rows), `GoRightLongWayTests`. Helpers that both projects need move to `tests/Shared/Integration/` and are linked, namespace unchanged. No Host runs in two tests at once: `[DoNotParallelize]` as today.
- **`full-tests.ps1`**: the required test projects are a list in the script. `affected` gets `-Classes A,B`. The map from file to projects comes from the `.csproj` files (`ProjectReference`, linked `Compile`/`None`/`Content` items), not from a table in the script. A linked file under `specs/` counts as code everywhere. `run` writes a record with `passed: false`, reason `not finished`, before `dotnet test`. `batch.ps1 merge` calls `full-tests.ps1 check` on the tip of the feature.

### Parts A and C
- **Deletion**: the UI sends the existing `DELETE` of one row, one after another (`BulkDeletion`, one class for all pages). No common command: the spec wants each row alone, and a stop between two rows.
- **Single recordings**: command `DeleteRecording`, `DELETE /api/series/{id}/recordings/{episode}`, under the lock of the coordinator like `DeleteRecordings`.
- **Select all N**: one query per list, one statement, that returns id, name and state of all rows with the filter of the list: `GET /api/trainings/ids`, `GET /api/series/ids`, `GET /api/series/{id}/recordings/ids`, `GET /api/statistics/series/ids`. Name and state are for the dialog. `RowSelection` keeps the ticks of a list.
- **Automatic name**: Host and form each make it, as today (`Training.CreateDefaultName`, `TrainingForm.NameOfHost`); one table of cases in `tests/Shared` is tested against both.
- **Threshold**: 55 is the default, 80 a constant of its own for stages without enemies in a training with enemies; both are in the options.
- **Start similar and Run from a training** use the address: `/trainings/start?like=<id>`, `/series/start?like=<id>`, `/run?like=<id>`, `/run?training=<id>&stage=<n>`, `/series/start?training=<id>&stage=<n>`; so a reload fills the form again. The parameters `model` and `side` go away with their only callers. `SeriesDto` gets `RequestedThreads`.

### Part B
- **The calculation stands once, in `AiSandBox.SharedKernel`**: `EnemyWay` and `EnemyAmount` (way, value, `GetCount(width, height)`, `GetLargestValue(width, height)`). Simulation, Host and the WASM client use the same code, so the form cannot show another number than Host uses. It is a basic value object without dependencies; `SharedKernel` stays minimal. Integers only (value x 100 as `long`); for a side the *n* from requirement 21.
- **The engine does not change**: `MapSettings.EnemyCount` stays the calculated number. The setting is a separate `EnemyAmount` in the settings of series, presets, live runs and trainings. `TrainingSettings.GetDefaults` takes `hasEnemies` instead of the number.
- **API** (requirement 29): `enemies.way` = `FixedNumber`, `PercentOfCells`, `Per10x10ByArea`, `Per10x10BySide`; `enemies.value` (decimal) for the last three; `enemies.count` for the first, and in answers the calculated number. Training: `count` only with a fixed number, every stage has `enemyCount`. Query of the proposed stages: `enemyWay`, `enemyValue` next to `enemyCount`; its answer has `enemyCount` per stage. A too large number is an error at `enemies.count` or `enemies.value`; the text names map or stage, number and largest value.

### Part D
- **Who blocked**: `World.TryMove` returns the reason (block or edge, exit, enemy). Whether the hero sees the enemy it walks into is asked only for a hero step into the cell of an enemy, before the move, so at most once per episode; `VisibleCells` decides it.
- **Sums**: results of episodes, points and the latest episodes of a stage save *blocked steps* (points and stages; results have them), *walked into a visible enemy*, *enemy steps blocked by an enemy*, and *steps of enemies* where it cannot be derived. Null: not recorded. Shares are calculated when read, from sums of the rows that have the number.
- **Time left**: the points are not enough (feasibility check 4). `LearningPace` (Domain, given times) keeps the window; the run of the training publishes an immutable snapshot in a singleton, which the query `GetTraining` reads, like the live episode of ADR 0004. Nothing of it is saved. `TrainingDto.TimeLeft` has state (`NotKnown`, `Finishing`, `Known`), seconds of stage and training, episodes and learnings; the UI rounds.
- **Time per episode** (requirement 43): calculated in the queries of `Simulation` from the ticks of the running time (`SavedStage`, `SavedTraining`, `SavedSeries`), as nullable seconds (`double`): null without an ended episode. DTOs carry it, the UI only formats. `TimeLeft` gets the seconds per episode of its window, so the UI can give every waiting stage its time without a second source.

### Last
- `SettingTexts` has all texts of requirement 34, `NameTexts` the names of requirement 35. `SettingHelp` (around `MudTooltip`) replaces the `title` of `CompactField`. `RowField` puts the label left of a field in New training.

## New packages, project references, migrations
- Packages: none.
- Test project `AiSandBox.Heavy.IntegrationTests` with the references of `AiSandBox.IntegrationTests` (Host, Integrations.AI, Migrations for the build order, Api.Dtos, SharedKernel); `InternalsVisibleTo` for it in `AiSandBox.Integrations.AI`; entries in `AiSandBox.slnx`, `check-references.ps1`, `overview.md`.
- Migration `EnemyWays` (Simulation, part B): `enemy_way`, `enemy_value numeric(4,2)` for series and trainings; `enemy_count` of trainings becomes nullable; existing rows get `FixedNumber`, series on a ready map get none. Presets are JSON: without a way it is a fixed number.
- Migration `Collisions` (Simulation, part D): nullable columns for results, points and stages. No existing value changes.

## Feasibility checks
| Check (from the spec) | How | Result |
|---|---|---|
| 1. A copy of a template is cheap, also at once | experiment 2026-12-27, `postgres:18` container, real runner | confirmed: runner 3.6 s, a copy about 45 ms (`WAL_LOG`, the default of PostgreSQL 18), 8 at once 97 ms together |
| 2. Nothing is connected to the template after the runner | same experiment: 0 rows in `pg_stat_activity`, copies work with `ALLOW_CONNECTIONS false` | confirmed |
| 3. Classes can share a server | read: 27 of the 32 classes with a server use only databases of their own; the 5 that stop, pause or block a server are named above | confirmed by reading; AC-48 proves it |
| 4. Points of 0019 are enough for the time left | read `PointRecorder`: a point is cut after 1% of the episodes of the stage, so it can hold many learnings | not enough: Host keeps the window |
| 5. MSTest runs parallel tests before `[DoNotParallelize]` ones | known from the source of MSTest, not measured here | assumption; nothing depends on it, the heavy project only gets longer by about 1 min |

## Integrations
| Integration | Protocol | Contract (.proto file / endpoint) |
|---|---|---|
| Trainer (exists) | gRPC | unchanged |

## Implementation tasks (implementer)
| Id | Context / layer | Task | Files | Read first | Serves | Depends on |
|---|---|---|---|---|---|---|
| T-1 | tests | Shared server and template | `PostgresServer.cs`, `MigrationRunner.cs`, the `[ClassInitialize]` of the test classes | `SeriesScenario.cs`, `DatabaseHealthTests.cs`, `SeriesUnwritableDatabaseTests.cs` | AC-45, 46 | - |
| T-2 | tests | Project `AiSandBox.Heavy.IntegrationTests`, shared source, split of `TrainingPointsStorageTests` | new project, `tests/Shared/Integration/`, `AiSandBox.slnx`, `check-references.ps1`, `AiSandBox.Integrations.AI.csproj` | `AiSandBox.IntegrationTests.csproj`, the three moved groups | AC-47, 48 | T-1 |
| T-3 | engineering | `full-tests.ps1`: `affected`, required projects, *not finished*, files of `specs/`; `batch.ps1 merge` | both scripts | requirements 39, 40 | AC-48, 50, 51 | T-2 |
| T-4 | docs | Rules follow (requirement 41) | `CLAUDE.md`, `.claude/rules/tests.md`, agents `implementer`, `tester`, stages `test`, `review`, `batch`, `overview.md` | - | AC-51 | T-3 |
| T-5 | Simulation, Host | `DeleteRecording`; queries of the ids | `Application/Commands/DeleteRecording`, `Application/Queries/...`, readers, controllers, Statistics for the figures | `DeleteRecordings`, `ListSeries`, `ListTrainings`, `ListRecordings`, `ListSeriesFigures` | AC-1, 7, 8 | T-4 |
| T-6 | UI | `RowSelection`, `BulkDeletion`, dialog, five lists | `Shell/`, `TrainingsPage`, `ExecutionsPage`, `SeriesFiguresPage`, `RecordingsPage` | `PollingComponent.cs`, `CommandSender.cs`, `FiguresTable.cs` | AC-1 to 8 | T-5 |
| T-7 | Simulation, Host, UI | Name (speed, follow, *Keep my name*), threshold 55 | `Training.cs`, `TrainingSettings.cs`, `OptionsController.cs`, `TrainingForm.cs`, `StartTrainingPage.razor` | - | AC-9, 14 | T-4 |
| T-8 | UI | List of presets with *Delete* per line, place of *Save as preset* | `EpisodeSettingsFields.razor`, new `PresetField.razor`, `app.css` | spec 0010, requirements 2 and 4 | AC-10, 11 | T-4 |
| T-9 | SharedKernel, Simulation | `EnemyAmount`; settings, limits per map and stage, proposal, storage, migration `EnemyWays` | `SharedKernel`, `Contracts/*Enemy*`, `ProposedStages.cs`, `TrainingSettingsValidator.cs`, `TrainingGames.cs`, `EnemyRules.cs`, mappings, `AiSandBox.Migrations` | `MapGenerator.cs`, `EpisodeSetupValidator.cs`, `SavedPresetMapping.cs`, `JsonBody.cs` | AC-27 to 31, 33 | T-7 |
| T-10 | Host | API of the ways | DTOs, validators, mappings, `OptionsController.cs` | `StartTrainingDtoValidator.cs`, `EpisodeSettingsMapping.cs` | AC-28, 31, 33 | T-9 |
| T-11 | UI, Statistics | Way and value in all forms, number per map and stage, texts, name (`e3%`, `e3a`, `e3s`), chart axis and warnings | `EpisodeForms/`, `Training/Start/`, `SeriesTexts.cs`, `TrainingTexts.cs`, `Charts/Runs/` | `SameConditions.cs`, `RunDifferences.cs` | AC-9, 32, 34, 35 | T-10 |
| T-12 | Host, UI | *Start similar* (three forms), `RequestedThreads` | `Routes.cs`, `EpisodeFormPage.cs`, `RunPage.razor`, `StartSeriesPage.razor`, `SeriesBatch.cs`, `RecordingFields.cs`, `StartTrainingPage.razor`, `TrainingForm.cs`, `SeriesMapping.cs` | `SaveLiveRun`, `EpisodeSeed` | AC-15, 16 | T-11 |
| T-13 | UI | *Run* and *Start series* from a training and from a stage | `TrainingPage.razor`, `StageProgress.razor`, the forms of T-12 | requirement 32 | AC-37, 38 | T-12 |
| T-14 | Simulation | Collisions: `World`, `Episode`, results, points, stages, migration `Collisions` | `World.cs`, `Episode.cs`, `EpisodeResult.cs`, `PointRecorder.cs`, `StageOutcomes.cs`, `StageCounts.cs`, `TrainingStage.cs`, `OutcomeTotals.cs`, mappings | `VisibleCells`, `FieldOfView` | AC-17 to 21, 23, 25 | T-11 |
| T-15 | Statistics, Host, UI | The three figures in table, panel, comparison, charts, training page | `FiguresCalculator.cs`, `SeriesFigures.cs`, DTOs, `Features/Statistics/`, `StageProgress.razor` | spec 0019, requirements 13, 14, 20 | AC-22 to 24 | T-14 |
| T-16 | Simulation, Host, UI | Time left | `LearningPace`, `TrainingRun.cs`, `GetTraining`, `TrainingDto.cs`, `TrainingPage.razor` | `TrainingGames.cs` | AC-12 | T-14 |
| T-17 | UI | `SettingTexts`, `NameTexts`, `SettingHelp`, new labels, all forms and lists | `EpisodeForms/`, `Training/`, `Series/Start/`, `Sandbox/`, `Statistics/` | requirements 33 to 35 | AC-40 to 42, 44 | T-13, T-15, T-16 |
| T-18 | UI | New training in one row | `StartTrainingPage.razor`, `RewardField.razor`, `app.css` | requirement 42 and the drawing in *Constraints* | AC-52, 53 | T-17 |
| T-19 | docs | `glossary.md`, `overview.md`, rules that name the setting | - | requirements 19, 31 | - | T-18 |
| T-20 | Simulation, Statistics, Host, UI | Average time per episode: stage, training, series | `SavedTraining.cs`, `SavedSeries.cs`, `SeriesFigures.cs`, `TrainingStageDto.cs`, `TrainingDto.cs`, `SeriesDto.cs`, `StageProgress.razor`, `TrainingTexts.cs`, `FiguresPanel.razor`, `Format.cs` | `SeriesCardLines.cs`, `FigureTexts.cs` | AC-56 | T-16 |
| T-21 | Simulation, Host, UI | Column *Time left* per stage, time of the training in the heading, no line above the table | `TimeLeft.cs`, `TimeLeftText.cs`, `StageProgress.razor`, `TrainingPage.razor` | requirement 9, *Place* | AC-55, 12 | T-20 |
| T-22 | UI | TD-4: tooltips at most 26rem wide | `app.css`, `SettingHelp.razor` | finding TD-4 | AC-41 | - |
| T-23 | UI | Time per episode below 1 second in milliseconds | `Format.cs` | - | AC-56 | T-20 |

Before every hand-over the implementer runs `full-tests.ps1 affected -Classes ...` with the classes of the test tasks below; until T-3 is done, the changed classes directly.

## Test tasks (tester)
Integration classes that exist and belong to a part are named, so `affected` can take them.

| Id | Kind (unit/integration/e2e) | Covers | Notes |
|---|---|---|---|
| TT-1 | integration | AC-45 | new `DatabaseTemplateTests` |
| TT-2 | unit (UI) | AC-1 to 6, 9, 10, 14 | the name also in `Simulation.UnitTests`, same table of cases |
| TT-3 | integration | AC-1 (ids), 5, 7, 8, 14 | new `SelectedRowsTests`, `SeriesRecordingsTests`, `TrainingStorageTests` |
| TT-4 | unit | AC-27 to 32, 34 | independent slow calculation with `BigInteger` over all sizes 2 to 150 x 1 to 100 |
| TT-5 | integration | AC-28 (raw requests), 30, 31, 33 | new `EnemyWaysMigrationTests`, `SeriesRequestTests`, `PresetStorageTests`, `LiveRunTests` |
| TT-6 | unit (UI), integration | AC-15, 16, 37, 38 | the first map of a repeated live run on PostgreSQL: `LiveRunTests` |
| TT-7 | unit | AC-12, 17 to 22, 24, 25 | fake clock for the time left; reference episodes unchanged |
| TT-8 | integration | AC-18, 22, 23 | new `CollisionsMigrationTests`, `SeriesFiguresTests`, `TrainingPointsStorageTests` |
| TT-9 | unit (UI) | AC-40, 42, 44, 53 | a list of all fields per page, so that a new field without a text fails |
| TT-10 | unit (and the API tests of trainings and series that exist) | AC-55, 56, 12 | known ticks, a resumed and a failed series, below 1 second, no ended episode; states of a failed training |

## One-off checks
Scratch copies are local clones in the scratch folder of the session, never this working copy and no worktree.

| Id | Covers | Run by (tester / Architect for UI or subagents) | Command or steps | Expected |
|---|---|---|---|---|
| OC-1 | AC-46 | tester | scratch copy, a migration that throws; `dotnet test` of one class | fails with the output of the runner, no password, none skipped |
| OC-2 | AC-47 | tester | `--list-tests` before and after; `git diff --color-moved` of the moved tests | the same set, once each; no changed check |
| OC-3 | AC-48 | Architect | the three runs of the candidate in OC-4; each integration project alone after a clean build; the seven broken copies | passes; `run`, `check`, `merge` refuse |
| OC-4 | AC-49 | Architect | Measurement below | median after at most half of the median before |
| OC-5 | AC-50, 51 | tester | scratch copy, every change of the AC; the broken copies run at the same time, at most 3 | exactly the named projects and classes |
| OC-6 | AC-11, 35, 41, 52 | Architect | Host of the branch on a scratch database, browser at 1700 x 950 and 1000 px | as in the spec |

### Measurement of part T (OC-4)
- After T-4 and its tests. Two clones in the scratch folder: the last commit before T-1 and the one after T-4. Both are restored, built and warmed up with one test class before the first run; nothing else runs meanwhile.
- `full-tests.ps1 run`, 3 times each, in turn: before, after, after, before, before, after. The three runs of *after* are also the three passes of AC-48, one failure voids it.
- Pass: median after / median before <= 0.5. Total and time per project go into the report.
- Expected: 3 x 15 min + 3 x 6 min and preparation, about 70 minutes. Below 10% processor load for one minute before the start; the user is told before and after.
- It cannot be shortened: the subject is the full run itself, and one run each would not show the spread (15 to 22 minutes until now).
- No other measurement in this feature. The step into an enemy is asked at most once per episode, so the speed of episodes has no limit in the spec.

## Manual checks (user)
One at a time, after the full run. The local database gets the two migrations first, with a backup and only after the user's yes.

| Covers | Steps | Expected |
|---|---|---|
| AC-13 | tick and delete trainings, series, recordings; use the presets; watch a running training | selection, buttons, time left are clear |
| AC-26 | Series figures, Charts, page of a training with enemies | the three figures are clear |
| AC-36 | New training, each of the four ways | the number per stage is clear |
| AC-39 | page of a finished training, *Run*, *Run* | the model plays under the conditions of the training |
| AC-43 | read the tooltips of the forms | every setting is clear |
| AC-54 | New training with and without enemies | compact and clear |

## Review focus (reviewer)
- T: no test shares a database or changes the template; the gate cannot pass without a project, with a skipped test or after a killed run.
- Nothing is sent twice in a deletion; the confirmed ids are fixed.
- Order of the random numbers and the messages to the trainer are unchanged (invariants, ADR 0006).
- Null (not recorded) never becomes 0; fractions use the same rows above and below the line.
- `EnemyAmount`: no `double`, no overflow. `Contracts/` boundaries (ADR 0003), commands and queries (ADR 0004).
- Migrations change no existing value.
- Time per episode comes from ticks, never from the whole seconds; null never becomes 0; no new column in the database.

## Risks
- Two integration projects at once raise the load; a test can reach its limit of time. A longer limit needs the user.
- The shared server holds about 230 databases of 8 MB (about 2 GB) until the end of the run. If the disk or the start of Host suffers, a database is dropped with its scenario.
- The feature is large: the session is long. `state.md` is updated after every task group, so another session can go on.
- The row of 1700 px in New training is tight (1,547 of 1,604 px in a drawing). The name field gets narrower first.
