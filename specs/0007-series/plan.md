# Plan: 0007-series

Spec: `spec.md` (approved 2026-12-21). Branch: `feature/0007-series` from `main`, merged dependencies: none (0002 and 0004 are in `main`).

## Decisions
- D-1 **Who owns what.** One aggregate `Series` in `Simulation/Domain` has every transition of requirement 3 and the counters. One singleton `SeriesCoordinator` in `Simulation/Application` has the lock for commands, the current run and the signal for the worker. One `SeriesRun` per run has the episodes, the waiting results and the saves. Host has only a `BackgroundService` that calls `ISeriesWorker.RunAsync(stoppingToken)`.
- D-2 **One lock for commands and the choice of the next series** (`SemaphoreSlim(1)` in the coordinator). A command holds it from its first read until it is saved, including the time in which it brings the running series to a stop. A run never takes the lock: it ends by itself while a command waits for it, so there is no deadlock. Waiting for the lock ends when the HTTP request is aborted; after that a command runs to its end. When the database is not ready, a command fails at once, before it waits for the lock, and again after it has the lock.
- D-3 **Persistence port** in `Application/`: `ISeriesUnitOfWork` (find a series, series by states in the order of the queue, next queue position, saved episode numbers of a series, add, remove, add results, save) and its factory. One unit of work = one `DbContext` = one `SaveChangesAsync` = one transaction. Handlers stay "load, call the domain, save" (ADR 0004). The unit tests of Simulation use an in-memory implementation that copies on read and on save.
- D-4 **Limit of 30 seconds (F1).** `SeriesDatabase` in `Application/` runs a unit of work as its own task and waits with `Task.WaitAsync(limit, timeProvider)`. On a timeout it cancels the token, leaves the task alone (observes its exception, never waits for it, never reuses its context) and throws. The same path serves commands, the worker and reads.
- D-5 **A late commit is possible (F1, scenario B)**: a save that was given up can still be committed when the server answers again. So the series row has a concurrency token (`xmin` through `IsRowVersion()`, documented by Npgsql, no column of our own), and every save of a run loads the row and requires `Running`. Either the late save is there before the recovery reads, and counts; or it fails as a whole.
- D-6 **Database errors.** Infrastructure turns an exception into `DatabaseLostException` when it, or one of its inner exceptions, is a `DbException`, `TimeoutException`, `IOException` or `SocketException`, a concurrency conflict, or comes from a missing or malformed connection string. EF Core wraps transient errors in an `InvalidOperationException`, so the whole chain is checked. Everything else is a fault of the program. The log gets the message of a `DbException`, otherwise only the type: the exception for a malformed connection string can contain a part of it (spec 0002).
- D-7 **After a loss**, wherever it was noticed (run, command, choice of the next series): not ready, one `Warning`, the run is dropped, the worker does the recovery step until it succeeds: at once after the loss of a run or one noticed by a command; after a failed recovery, choice or start only after 5 seconds. One `Warning` that the database is back follows when after the recovery the next choice of a series has succeeded, also the choice "nothing to start" (RV-1). So a failed command does not hide a later loss (RV-9). Host start is the same step. Recovery: under the lock, every `Running` series becomes `Interrupted`, saved in one transaction, one `Warning` each.
- D-8 **Codes for 503:** `DatabaseNotReady`: nothing changed. `DatabaseLost`: the database was lost while the command was being saved, the outcome is unknown (requirement 9, last item). Reads always give `DatabaseNotReady`.
- D-9 **The run.**
  - `threads` loops, each started with `Task.Run`, take the next number without a saved result (a bit array filled from the database; not read when the series has no saved result). `await Task.Yield()` between episodes: the episodes are synchronous, and without it all pool threads would be busy and requests and timers would wait. A comment at the loops says why they are not `Parallel.ForEachAsync` (asked for by the user): it throws when it is cancelled, while a stop is a normal end here, and the pause while 1,000 results wait would have to be hidden in the source of the numbers.
  - An outcome is reported under one short lock: a valid result goes to the waiting list, a failure to the counter. At the limit, further failures are dropped. A counted failure is logged after the lock, still inside the scope of its episode.
  - `OperationCanceledException` counts as *cancelled* only while the token of the run is cancelled; otherwise it is a failure.
  - One save loop. A save starts when 1,000 results wait, 1 second after the oldest unsaved outcome (also a failure, so the progress is fresh), or 10 seconds after the last save started. A batch has at most 1,000 results. No episode starts while 1,000 or more results wait.
  - The end is decided in one place, when all loops have ended: limit of failures reached -> `Failed`; nothing left -> `Completed`, or `Failed` without any valid result over all runs; otherwise by the request: stop -> `Stopped`, shutdown -> stays `Running` (requirement 7). Full batches are saved first; the last batch and the new state are one transaction.
  - Stop all: that last transaction also stops all `Queued` and `Interrupted` series. When the running series ended by itself, or nothing ran, the others are stopped in a transaction of their own.
  - Cancel: the episodes are cancelled, a save in progress is waited for, the rest is dropped; then the command deletes the row, and the foreign key deletes the results. When the deletion fails after a run was ended, it is a loss (D-7), so no `Running` series is left without a run.
  - A fault outside an episode: episodes are cancelled, unsaved results dropped, the series becomes `Failed` with `WorkerFault`, `Error` with the exception. A fault with no series: `Error`, then the recovery step after 5 seconds. The worker loop never ends before the shutdown.
- D-10 **Waking the worker.** Every successful command signals it. Without a signal it looks once a minute: a start that was reported as lost can still be committed late (D-5), and nobody would signal it.
- D-11 **Ids in the log (F2):** `ILogger.BeginScope` with `SeriesId` and `EpisodeNumber` around the call of `IEpisodeRunner`. No contract changes. The worker starts runs from its own loop, never from a request, so no request properties get in.
- D-12 **Time.** `TimeProvider` from DI. The running time is measured with `GetTimestamp`, stored exactly and shown in whole seconds. Time left is calculated as `ceil(left * run time / episodes of the run)`, not through the rounded speed.
- D-13 **Threads.** Two values: *requested* (null when no request had a number) and *used*. The API shows the requested one until the start, then the used one. `ProcessorCount` (public record in `Contracts/`, registered with `Environment.ProcessorCount`) is what tests replace; Host's validator and the worker both use it.
- D-14 **Settings `Series:*`** are read from `IConfiguration` at every start of a series, by a small class in `Infrastructure/`: binding options in Simulation would need another package (checked with a trial build). A value that is not a number counts as missing: the default (12, 10) and one `Warning`, written after the start was saved (RV-11). The next series is chosen with one read of all open series, so a start committed late cannot fall between two reads (RV-10).
- D-15 **Limits in one place:** the constants move from `EpisodeSetupValidator` to a public `EpisodeLimits` in `Contracts/`, next to `SeriesLimits`. FluentValidation in Host uses them; the domain checks again.
- D-16 **Series seed:** Host takes 8 bytes of `RandomNumberGenerator`, so every 64-bit value is possible. A JSON number; the client is .NET.
- D-17 **Errors in HTTP.** Validators throw `ValidationException`; the one `IExceptionHandler` answers 400 with the code `ValidationFailed` and the errors by field. Bodies and numbers that cannot be read (`InvalidModelStateResponseFactory`) get the same shape. Field names are the JSON names without the `$.` prefix. `AppException`: `SeriesNotFound` 404, `SeriesStateConflict` 409, `DatabaseNotReady` and `DatabaseLost` 503, others 400 as today. The brain is a string in the DTO, so an unknown one is an ordinary field error. The route has no `:long` constraint, because `/api/series/abc` must be 400, not 404.
- ADRs that apply: 0002, 0003, 0004. No new ADR; ADR 0002 and 0003 are updated as requirement 15 says.

### Public contract (`AiSandBox.Simulation.Contracts`)
| Type | Content |
|---|---|
| `SeriesSettings` | `int Episodes`, `MapSettings Map`, `int MaxTurns`, `int ActorSpeed`, `BrainKind ActorBrain`; defaults of `EpisodeSetup` |
| `StartSeriesCommand` | `SeriesSettings Settings, long Seed, int? Threads` |
| `IStartSeries`, `IStopSeries`, `IStopAllSeries`, `IResumeSeries`, `ICancelSeries` | commands; start returns the id, the others nothing |
| `IGetSeries`, `IListSeries` | queries; return `SeriesProgress`, one (or the 404 exception) or a page |
| `SeriesProgress` | everything of requirement 10 |
| `SeriesState`, `SeriesFailureReason` | the six states; `FailedEpisodesLimitReached`, `NoValidResult`, `WorkerFault` |
| `ISeriesWorker` | `Task RunAsync(CancellationToken stoppingToken)` |
| `EpisodeLimits`, `SeriesLimits`, `ProcessorCount` | D-13, D-15 |
| `SeriesNotFoundException`, `SeriesStateException`, `DatabaseNotReadyException`, `DatabaseLostException` | `AppException`s with the codes of D-17 |

### Tables (schema `simulation`)
- `series`: `id` bigint identity; settings; seed; requested and used threads; state; queue position; won, lost, failed; running time; episodes and running time of the latest run; created, first started, ended; failure reason; last error code. Index on state and queue position. States, reasons, brain and outcome are stored as numbers.
- `episode_results`: primary key (`series_id`, `number`), outcome, turns, steps, blocked steps; foreign key with cascade delete.

## New packages, project references, migrations
- `FluentValidation` 12.2.0 in Host (spec).
- `Microsoft.Extensions.TimeProvider.Testing` 11.1.0, only in `AiSandBox.Simulation.UnitTests` and `AiSandBox.IntegrationTests`. Not in the spec, approved by the user with this plan (2026-12-22). Reason: AC-17 to AC-19 need a controlled clock with timers; an own fake of timers is code that can itself be wrong.
- Project references: none.
- Migration `Series` of `SimulationDbContext`.

## Feasibility checks
Throwaway programs in a scratch clone, 2026-12-21, EF Core with Npgsql 11.0.0, own `postgres:18` container.

| Check (from the spec) | How | Result |
|---|---|---|
| F1: a save without an answer is given up after 30 s | A transaction with 1,000 results; container paused (A) before the inserts, (B) before `COMMIT`; container killed (C) | confirmed. Given up after 30.0 s in A and B. The driver's own task was still running 20 s after its cancellation. After the server answered again: A nothing saved, B **the save was committed** and the recovery saw it; results and counters agreed in both. C: error after 0.1 s. Consequences: D-4, D-5 |
| F2: ids reach the lines of Decision without a change of its contract | 200 parallel episodes through the real `IEpisodeRunner` and Serilog, a decision service that logs before and after an `await` | confirmed. 36,400 lines inside episodes, 24,000 of them from the decision service, all with the right ids; 200 lines outside, none with ids |

## Integrations
| Integration | Protocol | Contract (.proto file / endpoint) |
|---|---|---|
| None | - | - |

## Implementation tasks (implementer)
| Id | Context / layer | Task | Files | Serves | Depends on |
|---|---|---|---|---|---|
| T-1 | SharedKernel, Simulation / Contracts | Error codes; public contract; limits moved (D-15). | `src/AiSandBox.SharedKernel/ErrorCodes.cs`, `src/AiSandBox.Simulation/Contracts/`, `Domain/EpisodeSetupValidator.cs` | all | - |
| T-2 | Simulation / Domain | `Series` with transitions, counters, running time, rule for the final state; seed of an episode (SplitMix64). Unit tests for the seeds (AC-1) and for the table of requirement 3. | `src/AiSandBox.Simulation/Domain/`, `tests/AiSandBox.Simulation.UnitTests/` | AC-1, AC-9, AC-15, AC-19 | T-1 |
| T-3 | Simulation / Infrastructure, Migrations | Mappings, unit of work (D-3, D-5, D-6), `AddDbContextFactory`, settings (D-14), migration `Series`. The expected number of migrations in `MigrationRunnerTests` changes from 1 to 2 for Simulation. | `src/AiSandBox.Simulation/Infrastructure/`, `src/AiSandBox.Migrations/Simulation/`, `tests/AiSandBox.IntegrationTests/MigrationRunnerTests.cs` | AC-2, AC-26 | T-2 |
| T-4 | Simulation / Application | `SeriesDatabase` (D-4), `SeriesRun` (D-9, D-11, D-12). | `src/AiSandBox.Simulation/Application/` | AC-2 to AC-4, AC-13 to AC-15, AC-18 to AC-22, AC-27 | T-2 |
| T-5 | Simulation / Application | `SeriesCoordinator`, worker loop with recovery (D-2, D-7, D-10), five command handlers, messages of requirement 13, registration in `SimulationModule`. | `src/AiSandBox.Simulation/Application/`, `Application/Commands/`, `SimulationModule.cs` | AC-6 to AC-10, AC-12, AC-16, AC-17, AC-24 | T-3, T-4 |
| T-6 | Simulation / Application | Queries `GetSeries` and `ListSeries` with read ports; one calculation of speed and time left for both. | `src/AiSandBox.Simulation/Application/Queries/`, `Infrastructure/` | AC-19, AC-23 | T-3 |
| T-7 | Host, Api.Dtos | DTOs, validators, `SeriesController`, errors (D-17), hosted service, section `Series` in `appsettings.json`, package. | `src/AiSandBox.Host/`, `src/AiSandBox.Api.Dtos/`, `Directory.Packages.props` | AC-5, AC-9, AC-16, AC-22, AC-23 | T-5, T-6 |
| T-8 | Tests | `HostFactory` sets an empty connection string: from now on every Host starts a worker, and in tests it would read the developer's user secrets and mark series in the local database as `Interrupted`. In-memory unit of work (D-3); one series run to `Completed` through it; one through the real Host and database (AC-2). The tester writes the rest. | `tests/` | AC-2 | T-7 |

Remove a `.gitkeep` when its folder gets a file.

## Doc tasks (Architect)
| Id | Task | Files | Serves |
|---|---|---|---|
| T-9 | Requirement 15. The glossary already has the terms (added with the approval): check only. Also `rules/shared.md` and `rules/tests.md` where they name the settings of a test host. | `docs/architecture/{glossary,overview}.md`, `docs/adr/0002*.md`, `docs/adr/0003*.md`, `.claude/rules/{host-api,simulation,tests}.md` | requirement 15 |

## Test tasks (tester)
Unit tests use the in-memory unit of work, a fake clock and decision services that hold back, fail or script an episode. Integration tests use the real Host and their own container; a save is held back by a transaction of the test that locks the row of the series, a table by `LOCK TABLE`. No fixed delays: wait for a state with a limit.

| Id | Kind | Covers | Notes |
|---|---|---|---|
| TT-1 | unit, Simulation | AC-1, AC-3, AC-4 | AC-1 exists (T-2): check it. |
| TT-2 | unit, Simulation | AC-13 to AC-15, AC-27 | AC-14: release all failing episodes at the same moment, repeat 20 times. AC-27: the unit of work throws an exception that is not a database error. |
| TT-3 | unit, Simulation | AC-18 to AC-20 | Fake clock; the unit of work holds a save back. AC-18: count the results in memory through what the decision service was asked and what was saved. |
| TT-4 | unit, Simulation | AC-6, AC-7, AC-9, AC-10, AC-24 | Order of commands with held back episodes. |
| TT-5 | unit, Simulation | AC-17 | "Saved but reported as lost": the unit of work saves, then throws. No answer: it never returns, the clock moves 30 s. Late commit after the recovery (D-5). |
| TT-6 | integration | AC-2, AC-7, AC-8, AC-10, AC-12, AC-16, AC-17 | Real transactions. AC-8: a trigger of the test rejects the deletion. AC-17: stop and start the container (own container). |
| TT-7 | integration | AC-5, AC-9, AC-22, AC-23 | HTTP contract. `ProcessorCount` replaced. Also: the text of an exception is not in the answer and not in the tables (AC-14). |
| TT-8 | integration | AC-21 | Collecting sink, `Debug` on. |

Existing unit tests stay green (166 at the start). Run all unit tests 5 times and the integration tests 3 times, report the runs.

## One-off checks
In a disposable clone in the scratch folder with an own PostgreSQL container, never the working copy or the Compose database.

| Id | Covers | Run by | Command or steps | Expected |
|---|---|---|---|---|
| OC-1 | AC-11 | tester | Migrate, start Host as a process, start a series of 20,000 with a fixed seed, kill the process between two reads of the progress with results saved, start it again, check `Interrupted`, resume, wait. Then the same seed without interruption. | `Completed`, one result per number, both sets equal (SQL `EXCEPT` in both directions is empty) |
| OC-2 | AC-25 | tester | Release build, default settings, fixed seed, after a warm-up series: 100,000 episodes with 1, 12 and 24 threads (this computer has 24). A counter for the time in a save only in the clone. Peak working set with 10,000 and 100,000 episodes, each in a new process. A series of 1,000,000 stopped shortly before its end, then resumed. | Table: episodes per second, processor load, peak working set, share of time with a save running. Difference of the peaks below 50 MB. Whether saving limits a series (then `COPY`, see Risks) |
| OC-3 | AC-26 | tester | `dotnet build AiSandBox.slnx --no-incremental`; `engineering/check-references.ps1`; `dotnet ef migrations has-pending-model-changes` for both contexts; the runner on an empty database, on one migrated from the commit of 0002, and a second time on both | 0 warnings, 0 errors, no violations, no pending changes; history rows of 0002 unchanged; the second run applies 0 |

## Manual checks (user)
| Covers | Steps | Expected |
|---|---|---|
| None | - | - |

## Review focus (reviewer)
- Races: stop, cancel and shutdown against the natural end of a run; the last transaction (D-9); no save and no episode after a stop or cancel; no lock held for ever; no task whose exception nobody sees.
- D-4 and D-5: an abandoned save never shares a context, is never waited for, and cannot change a series after the recovery.
- The final state is decided in one place and by the domain; every transition goes through `Series` (requirements 3, 8, 9).
- Memory: at most 2,000 results plus one per thread; no steps kept.
- The classification of errors (D-6): an episode failure, a database loss and a fault of the program are never mixed up.
- No exception text in the database or the API; no part of the connection string in the log.
- ADR 0004: queries do not touch `Domain/`; commands return nothing or the id. ADR 0003: only `Contracts/` and the module are public.
- T-9 against requirement 15.

## Risks
- Saving with EF Core (22,000 results per second, measured for the spec) can limit small maps on 24 threads. Then `COPY` replaces the insert of results, behind the unit of work. The user decides on the numbers of OC-2.
- Stop, stop all and cancel hold the lock until the running episodes react. A brain that blocks its thread without `await` would hold every command. The Random brain does not; to remember for the first AI brain.
- `xmin` as a concurrency token is documented but was not part of the experiment, which used an own version column. T-3 shows it first; the fallback is such a column.
