# Implement 2: T-4, T-5, T-6

Date: 2026-12-22. T-4, T-5 and T-6 are done, with the in-memory unit of work of T-8. Not committed. `src/AiSandBox.Host` and `src/AiSandBox.Api.Dtos` were not touched.

## State
- `dotnet build AiSandBox.slnx --no-incremental`: 0 warnings, 0 errors. `check-references.ps1`: no violations.
- Unit tests: 295 passed (Simulation 252, Host 38, Decision 5). Simulation was run 5 times on the final code, all green. Host and Decision ran 5 times before the last small fix in `SeriesCoordinator` (below), as did `AiSandBox.IntegrationTests` (9 passed, once; includes the migration runner with the new `AddSimulation`).
- Checked once on an own `postgres:18` container (removed again) with a throwaway test: the projection of the readers, the smallest 64-bit seed, 20,000 episodes to `Completed`, stop all, resume with 2 threads, cancel (no results left), list with `skip` and `take`. No errors.

## Files
- T-4, `Application/`: `SeriesDatabase` (D-4), `SeriesRun`, `SeriesRunEnd`, `WakeSignal`, `SeriesLog` (all messages of requirement 13).
- T-5: `Application/SeriesCoordinator.cs`, `SeriesWorker.cs` (`ISeriesWorker`), `SeriesExtensions.cs`; five handlers in `Application/Commands/`; `SimulationModule.cs`.
- T-6: handlers and read ports in `Application/Queries/GetSeries/` and `ListSeries/`; `Application/Queries/SavedSeries.cs` (the one calculation); `Infrastructure/SeriesReader.cs`.
- `Contracts/DatabaseLostException.cs`: internal `NothingSaved`, needed for D-8.
- Tests: `SeriesTestHost`, `InMemorySeriesStore`, `TestClock`, `SeriesBrain`, `CollectingLog`, `StateWatch`; `SeriesWorkerTests`, `SeriesDatabaseTests`, `SavedSeriesTests`. Package `Microsoft.Extensions.TimeProvider.Testing` 11.1.0.

## Found on the way
- **Deadlock, fixed.** When the last outcomes of a series filled a batch of 1,000 exactly, the episode loops waited for room and the last save waited for the loops. Covered by `ResultsInMemoryAreLimitedWhileASaveIsHeldBack`.
- **Late start (gap in D-5), fixed.** A start (`Queued` -> `Running`) that was given up can be committed after the recovery, because the recovery does not change a queued series. It would stay `Running` without a run. So the choice of the next series also interrupts a `Running` series, and stop and stop all accept one that has no run.
- **Stop during a shutdown, fixed.** Stop or stop all, when the shutdown had already decided the end of the run, would have logged a loss that did not happen. It is now only 503. The fix came after the integration run.

## Choices and deviations
- After the shutdown of the worker, commands get `DatabaseNotReady`: nobody would run what they start.
- After a fault without a series, commands also get 503 until the recovery 5 seconds later. There is no `Warning` for it, because the database is not lost.
- The first recovery after a loss comes at once, the next ones every 5 seconds.
- A command that has ended a run and then fails answers `DatabaseLost`, also when its own save had not started.
- A failed deletion through any database error, also a trigger (AC-8), counts as a loss (D-6): 503, one `Warning`, then "is back".
- A shutdown writes no message for the series; the next start writes the `Warning` of the interruption.

## For T-7 and T-8
- **EF Core's own log.** The `Default` level in `appsettings.json` is `Warning`, so EF Core's own errors would also get into the log. As far as I know it logs failed connections, queries and saves as `Error` at every try, which would break "once per loss" every 5 seconds. Not tested. T-7 should look at it and probably set an override for `Microsoft.EntityFrameworkCore`.
- The hosted service only calls `ISeriesWorker.RunAsync(stoppingToken)`. The last save can take up to 30 seconds, and the default shutdown limit of Host is also 30 seconds.
- `TimeProvider` and `ProcessorCount` are replaced by a registration before or after `AddSimulation`.
- The ids are a logger scope with the template `Series {SeriesId}, episode {EpisodeNumber}`; Serilog may also write a property `Scope`. Check with TT-8.

## For the tester
- `SeriesTestHost` registers through the real module. `HoldSave` and `HoldRead` return an access to release, fail, save and then fail, or leave without an answer (move the clock by 30 seconds).
- Before the clock is moved, wait with `Clock.UntilTimerAsync(...)`, otherwise the timer may not be set yet.
- Not covered by my tests: AC-6, AC-10 and AC-24 in full, AC-15 (resume after failures), a changed setting for a waiting series (AC-22).

## Open questions
- None.
