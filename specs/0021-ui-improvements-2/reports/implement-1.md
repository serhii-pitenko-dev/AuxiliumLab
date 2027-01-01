# Implementation 1: T-1, T-2

T-1 and T-2 are done. Nothing is committed; the moves are staged (`git mv`), the edits are not.

## Changed
- T-1, `tests/Shared/Integration/PostgresServer.cs`: `GetSharedAsync`, `DisposeSharedAsync`, one template per server; `CreateMigratedDatabaseAsync` makes a copy. New `AssemblyEnd.cs` has the `[AssemblyCleanup]`.
- T-1, `MigrationRunner.cs`: a run over its limit of 1 minute (unchanged) now returns exit code -1 with the output so far. Before, it threw a cancellation without output.
- T-1, test classes: 27 classes use the shared server and lost their `[ClassCleanup]` (`TrainingBySpecTests` among them), and so does the new `LostTrainingPointsTests`. The five classes named in the plan keep servers of their own.
- T-2, new project `tests/AiSandBox.Heavy.IntegrationTests`: `TrainingBySpecTests`, `GoRightLongWayTests`, `LostTrainingPointsTests` (15 rows), and the helpers only they use (`TrainingBySpec`, `PointsBySpec`, `LearningsBySpec`, `RecordedBrains`, `DatabaseProxy`).
- T-2, linked by both from `tests/Shared/Integration/`: `PostgresServer`, `MigrationRunner`, `SeriesHost`, `SeriesScenario`, `ScriptedBrain`, `AssemblyEnd`, and the new `PointsTraining` (script and expected points, taken from `TrainingPointsStorageTests`).
- T-2, entries in `AiSandBox.slnx`, `engineering/check-references.ps1` and `AiSandBox.Integrations.AI.csproj`.

## Checked
| What | Result |
|---|---|
| Build, `check-references.ps1` | no errors or warnings, no violations |
| Unit tests, all 6 projects | 3,089 passed |
| List of tests before and after, by method and data | the same 253, now 230 + 23 |
| `SeriesTests` (the filter also takes `OldSeriesTests`), `SeriesRestartTests`, `SeriesUnwritableDatabaseTests`, `DatabaseHealthTests`, `MigrationRunnerTests`, `TrainingPointsStorageTests` | 42 passed, 1 min 28 s, at the same time as the next row |
| `LostTrainingPointsTests`, `GoRightLongWayTests` | 16 passed, 2 min 49 s |
| `SeriesRequestKeyTests`, `PresetStorageTests`, `SeriesSavePreparationTests`, `TrainingPointsMigrationTests` | 26 passed, 35 s, at the same time as the next row |
| `TrainingBySpecTests` | 7 passed, 3 min 11 s |
| Runner DLL moved away for one run of `SeriesRequestKeyTests`, then restored | the test read in the output fails with the output of the runner; the summary of that run was cut off, so *none skipped* is not confirmed |

- The container command has `max_connections=500` next to the three default options of Testcontainers.
- In the first pair of runs each shared server was removed about 1 s before the end of its run and about 11 s before the clean-up container of Testcontainers ended, so `[AssemblyCleanup]` did it. No container was left over, and those of others were not touched.

## Deviations
- Servers of their own get `max_connections=500` too: one way to build a server, no extra parameter.
- The heavy project has `[assembly: DoNotParallelize]`, like `Host.UnitTests`, because all its tests start Host. The attributes of the classes stay.
- The moved test classes and their own helpers have the namespace `AiSandBox.Heavy.IntegrationTests`; the shared source keeps its namespace.
- `Integrations.AI` is allowed in the reference table but referenced only through Host, as in `AiSandBox.IntegrationTests`.

## For the architect
1. **AC-49 is at risk.** The tests of the heavy project run one after another. Its two partial runs add up to about 6 min (2:49 + 3:11, each next to other tests), and that is the least a full run can take. I did not measure the full run before part T, so I cannot say if half is reached.
2. Not run: the other classes that moved to the shared server, both projects complete, and each alone after a clean build (AC-48). AC-45 has no test yet (TT-1), and AC-46 still needs its own check, also that the output has no password.
3. `.claude/rules/tests.md` and `overview.md` do not name the new project yet (T-4).
