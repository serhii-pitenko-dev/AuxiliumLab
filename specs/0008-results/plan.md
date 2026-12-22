# Plan: 0008-results

Spec: `spec.md` (approved 2026-12-21). Branch: `feature/0008-results` from `main`, merged dependencies: none (0007 is in `main`).

## Decisions
- D-1 **Shortest path.** `World` calculates it once with `PathSearch` (number of cells of the path minus 1) from the initial state; `Episode` puts it into `EpisodeResult.ShortestPath` (`int`). In the results of a series it is `int?`: rows of feature 0007 have none. No random draws change.
- D-2 **Source of the maps.** `SeriesSettings.Map` becomes nullable: null means a ready map. `Series.ReadyMap` (`ReadyMapSource`: size, and the step of a recording when it came from one) says where it came from; exactly one of the two is set, checked in `Series.Create`. The map itself is in its own table with its format version: the row of a series is read at every save and must stay small.
- D-3 **One format, one place.** `Application/Recordings/RecordingFormat` writes version 1 to UTF-8 JSON and reads all known versions, for recordings and for ready maps (the part `initialState`). Own private types for the JSON, never the types of `Contracts/`: a renamed property of a contract must not change saved data. Everything that cannot be read becomes one exception, `RecordingUnreadableException`; the domain type `RecordedEpisode` (initial state, steps, state after step n) checks step numbers and object ids.
- D-4 **Body as bytes.** In the program a body is `byte[]` (UTF-8), so its length is what requirement 5 counts. Mapped to `jsonb` with a value converter (P2).
- D-5 **Recording in a run.**
  - An episode gets a recorder as its `IEpisodeListener` when the series records and has a free place, otherwise the ignoring one. The recorder keeps the initial state and the steps the engine gives it; it writes no JSON while the episode runs.
  - The recorder looks at a flag of the run at every step: when the last place is taken it drops its steps and keeps no more. During a run places are only taken, never freed (a deletion is refused while it is `Running`), so the flag changes once.
  - After the episode, outside the lock: does the result match, and is there still a place? Then the JSON is written. Under the lock of the run, together with adding the result to the waiting ones: a place is taken, or the JSON is dropped. That is the one ordering point of requirement 5.
  - Places at the start of a run = maximum minus the saved recordings, counted in the transaction that starts the series. Dropped results need no bookkeeping: they always end the run.
- D-6 **16 MB.** The run counts the bytes of the waiting recordings. A save starts at 1,000 results, at 16 MB, or by the time rules of 0007. No episode starts while 1,000 results or 16 MB wait. A batch takes results in their order until it has 1,000 of them or has reached 16 MB, at least one; so one save never holds much more than 16 MB, also when many threads have added theirs. The full batches before the last transaction follow the same rule. The limit is an internal record registered in DI, like `ProcessorCount`, so that tests can lower it.
- D-7 **One filter rule.** `RecordingFilter` in `Domain/` gives one `Expression<Func<SeriesEpisodeResult, bool>>`: the run compiles it once, the number of matching results is the same expression translated by EF Core (P4). The path is compared in whole numbers: `steps * 100 <= limit * 100 * shortest path`, 64 bits.
- D-8 **Deleting recordings** is a command under the lock of the coordinator. It reads the numbers (not the bodies), marks the rows for deletion and saves once, like every other command; `SeriesStateException` (409) while the series is `Running`. The log line is written after the save.
- D-9 **Start from a recording** runs under the same lock: read the body, calculate the state after the step, check it with the rules of 0004, save the series and its map in one transaction. So a deletion comes completely before (404) or after it.
- D-10 **Unreadable ready map at the start of a run.** The choice of the next series moves the series from `Queued` directly to `Failed` with the new reason `ReadyMapUnreadable`, saved in the same transaction, one `Error`. Then the worker chooses again at once. New transition in `Series` and in the state diagram.
- D-11 **Figures.** Simulation offers `IGetSeriesResults` (one series): its progress, its ready map, and totals per outcome (`OutcomeTotals`: number of episodes; sums of steps, turns and blocked steps; median, smallest and largest steps and turns; number of results with a shortest path; sum of steps / shortest path). One SQL statement with `percentile_cont`, grouped by outcome, so a later way to lose needs no change. Everything is read in one `REPEATABLE READ` transaction, so it is from one moment (P3).
- D-12 **Statistics** has one query, `ICompareSeries`: asks Simulation once per series, one after another, calculates rates and averages and *same conditions*. The calculation is in `Application/Queries/CompareSeries/`, because a query does not touch `Domain/` (ADR 0004); `Domain/` stays empty.
  - *Same conditions*: the settings are equal as records with the brain made equal, so a setting that comes later is compared without a change here; then the seeds (generated) or the maps as sets of objects (ready).
  - A ready map that cannot be read comes as "missing": the figures still work, and the series has the same conditions only with itself alone. The spec does not name this case.
- D-13 **Errors.**

  | Code | Status | When |
  |---|---|---|
  | `RecordingNotFound` | 404 | the series has no recording of this episode |
  | `RecordingStepNotFound` | 404 | the step is above the last one |
  | `RecordingUnreadable` | 500, `Error` in the log | requirement 6 |
  | `InvalidEpisodeSetup` | 400, now with the field and the text of the problem | an invalid state from JSON (`map`) or from a step (`startFrom`) |

  The exception handler logs an `AppException` with status 500 as `Error`, others stay `Warning`.
- D-14 **Names in the API.**
  - `POST /api/series`: `recording: { outcome, stepsFrom, stepsTo, pathFrom, pathTo, maximum }`, `startFrom: { seriesId, episode, step }`, `map: { width, height, objects }`. The block share stays `blockSharePercent` as in 0007; the examples in requirement 7 write `blockShare` (question to the user, see Risks).
  - `SeriesDto`: `width` and `height` are the size of the map in every case, `blockSharePercent` is null for a ready map; new `mapSource: { kind, seriesId, episode, step }` with the kinds `Generated`, `Recording`, `Json`; new `recording` (null when it does not record) and `recordings` (number).
  - States and outcomes keep the form of 0007 (`ExitReached`); inside a recording and a map the names are those of requirement 6 (`exit`, `right`, `moved`). Input ignores upper and lower case.
- ADRs that apply: 0002, 0003, 0004. No new ADR; 0002 and 0003 are updated as requirement 13 says.

### Public contract, new or changed
| Project | Type | Content |
|---|---|---|
| Simulation | `EpisodeResult` | new `int ShortestPath` |
| | `SeriesSettings` | `MapSettings? Map` |
| | `StartSeriesCommand` | new `RecordingSettings? Recording`, `RecordingStep? StartFrom`, `WorldState? Map` |
| | `RecordingSettings` | `EpisodeOutcome? Outcome`, `int? StepsFrom, StepsTo`, `decimal? PathFrom, PathTo`, `int Maximum` |
| | `RecordingStep`, `ReadyMapSource` | `long SeriesId, int Episode, int Step`; `int Width, int Height, RecordingStep? From` |
| | `RecordingLimits` | the limits of requirement 4 |
| | `SeriesProgress` | new `ReadyMapSource? ReadyMap`, `RecordingSettings? Recording`, `int Recordings` |
| | `SeriesFailureReason` | new `ReadyMapUnreadable = 4` |
| | `IDeleteRecordings`, `IListRecordings`, `IGetRecording`, `IGetSeriesResults` | one command, three queries |
| | `RecordingList`, `RecordingSummary`, `Recording`, `SeriesResults`, `OutcomeTotals` | their results |
| | `RecordingNotFoundException`, `RecordingStepNotFoundException`, `RecordingUnreadableException` | D-13 |
| Statistics | `ICompareSeries`, `SeriesComparison`, `SeriesFigures`, `StatisticsLimits` | D-12; at most 10 series |

### Tables (schema `simulation`)
- `episode_results`: new `shortest_path`, nullable.
- `series`: the three `map_*` columns become nullable; new, all nullable: size and origin of a ready map, the recording settings (path limits `numeric(8,2)`). An existing row reads as "generated map, no recording" without a change of data (requirement 10).
- `ready_maps`: key `series_id`, `format_version`, `body` `jsonb`; deleted with the series.
- `recordings`: key (`series_id`, `number`), `format_version`, `saved`, `body` `jsonb`; foreign key to `episode_results` with cascade, so the database itself refuses a recording without its result.

## New packages, project references, migrations
- Packages: none.
- New project `tests/AiSandBox.Statistics.UnitTests` (MSTest, like the other unit test projects) with references to `AiSandBox.Statistics` and `AiSandBox.SharedKernel`; already in the allowlist. `InternalsVisibleTo` for it in `AiSandBox.Statistics`.
- Migration `Results` of `SimulationDbContext`. The expected number of migrations in `MigrationRunnerTests` changes from 2 to 3.

## Feasibility checks
The spec lists none. These are assumptions of this plan, checked on 2026-12-22 with a throwaway program: EF Core 11.0.1, Npgsql 11.0.0, own `postgres:18` container (removed).

| Check | Result |
|---|---|
| P1: optional groups of columns, also one inside another (`Settings.Map`, `ReadyMap.From`), saved, tracked and in a projection | confirmed; null and value come back right |
| P2: `byte[]` mapped to `jsonb` with a converter; 1,000 results with 1,000 small recordings in one save; deletion of 1,000 rows without reading the bodies; cascade | confirmed; 170 ms for the save (first use), 62 ms for the deletion |
| P3: totals per outcome of 1,000,000 results (40% won) after the series in one `REPEATABLE READ` transaction; a result committed in between | confirmed; 0.42 to 0.44 s warmed up; the committed result is not seen; sums above 32 bits are right |
| P4: the filter expression in SQL and in memory | confirmed; both find the same number, 40 ms in SQL |

## Integrations
| Integration | Protocol | Contract (.proto file / endpoint) |
|---|---|---|
| None | - | - |

## Implementation tasks (implementer)
| Id | Context / layer | Task | Files | Serves | Depends on |
|---|---|---|---|---|---|
| T-1 | SharedKernel, Simulation / Contracts, Domain | Error codes, public contract; shortest path (D-1); `RecordingFilter` (D-7), `RecordedEpisode` (D-3); `Series` with source, recording settings, the check of exactly one source and the new transition (D-2, D-10). Extend the reference episode by the shortest path only. | `src/AiSandBox.SharedKernel/ErrorCodes.cs`, `src/AiSandBox.Simulation/{Contracts,Domain}/`, `tests/AiSandBox.Simulation.UnitTests/` | AC-1, AC-7, AC-14 | - |
| T-2 | Simulation / Infrastructure, Migrations | Mappings, unit of work (add a ready map, read it, read a recording, count, add and remove recordings), migration `Results`. The in-memory unit of work of the tests gets the same. | `src/AiSandBox.Simulation/{Application/ISeriesUnitOfWork.cs,Infrastructure/}`, `src/AiSandBox.Migrations/Simulation/`, `tests/` | AC-17, AC-21, AC-22 | T-1 |
| T-3 | Simulation / Application | `RecordingFormat` (D-3); recording in `SeriesRun` (D-5, D-6); episodes on a ready map; counting places, reading the ready map and `ReadyMapUnreadable` in `SeriesCoordinator` (D-10). | `src/AiSandBox.Simulation/Application/` | AC-6 to AC-8, AC-10 to AC-13, AC-16 | T-2 |
| T-4 | Simulation / Application | Start with three sources (D-9), `DeleteRecordings` (D-8), messages of requirement 11. | `src/AiSandBox.Simulation/Application/Commands/`, `SeriesLog.cs`, `SimulationModule.cs` | AC-13 to AC-17, AC-23 | T-3 |
| T-5 | Simulation / Application, Infrastructure | Queries `ListRecordings`, `GetRecording`, `GetSeriesResults` (D-11); new values in `GetSeries` and `ListSeries`. | `src/AiSandBox.Simulation/{Application/Queries,Infrastructure}/` | AC-2 to AC-4, AC-7, AC-9, AC-12, AC-18 | T-3 |
| T-6 | Statistics, tests | `CompareSeries` (D-12), registration, the new test project in the solution, first unit tests of the figures. | `src/AiSandBox.Statistics/`, `tests/AiSandBox.Statistics.UnitTests/`, `AiSandBox.slnx` | AC-2, AC-3, AC-5 | T-5 |
| T-7 | Host, Api.Dtos | DTOs, validators (presence of a field before defaults), mapping, `StatisticsController`, `RecordingsController`, errors (D-13, D-14). | `src/AiSandBox.Host/`, `src/AiSandBox.Api.Dtos/` | AC-9, AC-12, AC-14, AC-15, AC-18 | T-4, T-6 |
| T-8 | Tests | One series with recording through the real Host and database: read a recording, start a series from its middle step, read the statistics. The tester writes the rest. | `tests/AiSandBox.IntegrationTests/` | AC-9, AC-13 | T-7 |

Runs of the implementer: T-1 to T-2, T-3 to T-5, T-6 to T-8. Remove a `.gitkeep` when its folder gets a file.

## Doc tasks (Architect)
| Id | Task | Files | Serves |
|---|---|---|---|
| T-9 | Requirement 13. The glossary already has the terms: check only. Also the new transition `Queued -> Failed` (D-10), and the event bus: `shared.md` and `shared-kernel.md` name it as existing, but it waits for its first user. | `docs/architecture/{glossary,overview}.md`, `docs/adr/0002*.md`, `docs/adr/0003*.md`, `.claude/rules/{statistics,simulation,host-api,shared,shared-kernel}.md` | requirement 13 |

## Test tasks (tester)
Means of 0007: in-memory unit of work, fake clock, held back episodes and saves; integration tests with the real Host and their own container. No fixed delays.

| Id | Kind | Covers | Notes |
|---|---|---|---|
| TT-1 | unit, Simulation | AC-1 | The independent search in the test is of another kind than `PathSearch` (for example repeated relaxation of all cells). |
| TT-2 | unit, Statistics | AC-2, AC-3, AC-5 | A fake `IGetSeriesResults`. The database side of AC-2 is TT-6. |
| TT-3 | unit, Simulation | AC-6 to AC-8 | Order 4, 2, 5, 1, 3 with held back episodes. AC-8: release all at the same moment, repeat 20 times. |
| TT-4 | unit, Simulation | AC-10, AC-11, AC-13 | Lowered byte limit. "No steps are kept any more": through a weak reference or the counter of the recorder, not through the memory of the process. |
| TT-5 | unit, Simulation and Host | AC-12, AC-14, AC-23 | Format fixtures as files (`Fixtures/recording-v1.json`, `ready-map-v1.json`), written by hand from requirement 6, not by the program. |
| TT-6 | integration | AC-2 to AC-5, AC-7, AC-10, AC-12, AC-16, AC-17 | Real transactions. AC-4: a transaction of the test commits a batch between the two reads. AC-5: the brain is changed by SQL. AC-17: a trigger of the test rejects the deletion. |
| TT-7 | integration | AC-9, AC-14, AC-15, AC-18 | HTTP contract with every limit. |
| TT-8 | integration | AC-22 | The schema and data of 0007: migrate to the migration `Series`, insert rows by SQL, then run the runner. |

Existing unit tests stay green (414 at the start). Run all unit tests 5 times and the integration tests 3 times, report the runs.

## One-off checks
In a disposable clone in the scratch folder with an own PostgreSQL container, never the working copy or the Compose database.

| Id | Covers | Run by | Command or steps | Expected |
|---|---|---|---|---|
| OC-1 | AC-19 | tester | Release builds of the base commit and of this branch, run in turn, three times each, empty database, fixed seed, 100,000 episodes, 12 threads: without recording; this branch also with a filter that matches nothing and with 1,000 recordings. Then 100x100 with 100,000 steps on 12 threads with recording, with enough episodes to fill the 16 MB several times. | Table: episodes per second and peak working set. Without recording the middle speed is at most 5% below the earlier one |
| OC-2 | AC-20 | tester | 1,000,000 results by SQL, 40% won, statistics through the API; the longest recording saved by a run and read through the API | Below 2 s for the whole answer; all steps and the right last state; times and size in the report |
| OC-3 | AC-21 | tester | `dotnet build AiSandBox.slnx --no-incremental`; `engineering/check-references.ps1`; `dotnet ef migrations has-pending-model-changes` for both contexts; the runner on an empty database, on one with series of the base commit, and a second time on both | 0 warnings, 0 errors, no violations, no pending changes; the second run applies 0 |

## Manual checks (user)
| Covers | Steps | Expected |
|---|---|---|
| None | - | - |

## Review focus (reviewer)
- The ordering point (D-5): a place is taken exactly when the result joins the waiting ones; the maximum holds with many threads, after a loss, a late commit and a resume.
- Memory (D-6): no steps kept without a place; the bytes are counted down for every batch; no pause that nobody ends (a single recording above the limit, stop, cancel and shutdown during the pause).
- Deletion and start against the worker's choice (D-8 to D-10); nothing is logged as success before the save.
- One snapshot for figures (D-11); no integer division and no 32-bit sum; `null` and 0 as requirement 2 says.
- The format (D-3): no type of `Contracts/` in the saved JSON; every unreadable body ends in the one exception; the list and the deletion never read a body.
- An old series of 0007 changes in nothing (requirement 10); the random draws are unchanged.
- ADR 0004: queries do not touch `Domain/` in `Application/`; ADR 0003: Statistics reads nothing but the contract.
- T-9 against requirement 13.

## Risks
- **Names in the spec.** Requirement 7 shows `blockShare`; the API of 0007 has `blockSharePercent`, and requirement 9 says "as before". Proposed: keep `blockSharePercent`. The user decides with this plan.
- With a filter that matches rarely every episode keeps its steps until its end. For the longest episodes this can be some hundred MB on 24 threads; OC-1 measures it.
- A recording is text in UTF-16 for a moment while it is saved (the converter), so a batch of 16 MB needs about 50 MB for that time.
