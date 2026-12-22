# Implement 1: T-1, T-2, T-3

Date: 2026-12-22. T-1 and T-2 are done. T-3 is written, but **nothing of it has run against a PostgreSQL server yet**, because Docker does not start on this computer (see Blocker).

## State
- `dotnet build AiSandBox.slnx --no-incremental`: 0 warnings, 0 errors. `check-references.ps1`: no violations. No pending model changes in `SimulationDbContext`.
- Unit tests: 254 passed (Simulation 211, Host 38, Decision 5); 166 before.
- Not run: `AiSandBox.IntegrationTests`, including the changed `MigrationRunnerTests` (they compile).

## Blocker: the proof of D-5
| Part | Result |
|---|---|
| The migration creates no own column | Confirmed from the SQL of `dotnet ef migrations script`. The C# migration and the snapshot do list `xmin` (type `xid`); Npgsql leaves it out of the SQL. Do not delete it from the file |
| EF Core uses `xmin` as the token | Confirmed with an interceptor, no server: `UPDATE simulation.series SET ... WHERE id = @p1 AND xmin = @p2 RETURNING xmin`, and `DELETE ... WHERE id = @p0 AND xmin = @p1` |
| A conflicting update fails with `DbUpdateConcurrencyException` | **Not proved**, needs a server |
| The migration applies; the mappings can be written and read back | **Not proved**, needs a server |

The fallback (own version column) was not used: nothing speaks against `xmin` so far.

**Why Docker does not start.** The engine was off, so I started Docker Desktop. Its backend crashes: `initializing Inference manager: ... remove C:\Users\Serhii\AppData\Local\Docker\run\dockerInference: The file cannot be accessed by the system`. I did not touch that file, because it is state of the user's Docker, and closed the processes that my start had created. The error dialog offers "Reset to factory defaults": **that would presumably also delete the volume of `aisandbox-postgres`**, so it should not be the first attempt. The user has to repair Docker; the integration tests of the tester need it too.

**When Docker works,** before T-4 to T-6 build on D-5: start an own `postgres:18` container, apply the migrations to it with the runner, put the code of the appendix into `tests/AiSandBox.Simulation.UnitTests/` as a temporary file, set `PROBE_DATABASE`, run it, delete file and container. It was compiled and run here up to the first connection. Then run `AiSandBox.IntegrationTests`.

## Files
- T-1: `SharedKernel/ErrorCodes.cs` (five codes); `Simulation/Contracts/`: all types of the plan's table; `EpisodeLimits` replaces the constants of `Domain/EpisodeSetupValidator.cs`. `EpisodeSetup` has its defaults as internal constants, which `SeriesSettings` uses too.
- T-2: `Domain/Series.cs`, `SeriesEpisodeResult.cs`, `EpisodeSeed.cs`, `RunEndRequest.cs`.
- T-3: `Application/ISeriesUnitOfWork.cs`, `ISeriesUnitOfWorkFactory.cs`, `ISeriesConfiguration.cs`; `Infrastructure/`: `SeriesUnitOfWork(Factory)`, `SeriesMapping`, `SeriesEpisodeResultMapping`, `SimulationDbContext`, `DatabaseErrors` (D-6), `SeriesConfiguration` (D-14); `SimulationModule.cs`; migration `20261222092226_Series`; `MigrationRunnerTests` (1 -> 2).
- Tests: `EpisodeSeedTests`, `SeriesTests`, `DatabaseErrorsTests`, `SeriesConfigurationTests`, `TestConfiguration`.

## For the next rounds
- **End of a run:** load the series, `AddProgress(results, failures, lastErrorCode, elapsed)`, then `EndRun(request, limit, now)`. `EndRun` alone decides the final state. `Series.Stop()` is only for a series without a run; on a `Running` one it throws `InvalidOperationException`.
- `AddProgress` takes what happened since the last save, not totals. `EndByWorkerFault` needs `Running`; a fault before `Start` was saved has no transition (spec: only a running series becomes `Failed`).
- Times go in as UTC (`TimeProvider.GetUtcNow()`): Npgsql accepts only offset 0.
- The infrastructure throws only `DatabaseLostException`, never `DatabaseNotReadyException`; D-8 is the job of `SeriesDatabase`, the coordinator and the read side. Read ports of T-6 must go through `DatabaseErrors.GuardAsync` and `CheckConnectionString`.
- `GetThreads()` gives the configured number as it is, also below 1: the caller clamps it to 1..`ProcessorCount` with the one `Warning`. `GetFailedEpisodesLimit()` is already at least 1.
- The API value of D-13 is `UsedThreads ?? RequestedThreads`; a resume empties `UsedThreads`.
- `TimeProvider` and `ProcessorCount` are not registered yet (T-5).
- In-memory unit of work (T-8): all state of `Series` is immutable values, so a shallow copy is enough. `Id` has a private setter for EF Core, so the test sets it by reflection.

## Deviations and choices
- `Episodes` and `Threads` outside their limits are an `InvalidEpisodeSetupException`, because the plan names no exception for a series setup. Its comment names the new sources. Host's validators come first, so the API does not show it.
- `DatabaseLostException` has no inner exception, only a reason (D-6). So the log has no stack trace of a database error.
- A `FailedEpisodesLimit` below 1 is lifted to 1 with a `Warning`; I read the last sentence of requirement 12 as meaning both settings.
- `Microsoft.Extensions.TimeProvider.Testing` was not added: no test of this round needs a clock.
- No package was added for test settings either; `TestConfiguration` is a small `IConfiguration` in memory.

## Sources
- `uint` with `IsRowVersion()` maps to `xmin`: https://www.npgsql.org/efcore/modeling/concurrency.html and https://www.npgsql.org/efcore/release-notes/7.0.html. Shadow property and migration are not mentioned there; the results above come from the experiment with 11.0.0.
- `AddDbContextFactory` also registers the context as a scoped service (runner and `dotnet ef` need it): XML documentation of EF Core 11.0.1.

## Appendix: check on a server
```csharp
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using AiSandBox.Simulation.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AiSandBox.Simulation.UnitTests;

[TestClass]
public sealed class TempProbe
{
    [TestMethod]
    public async Task ConflictingSaveFailsAsAWhole()
    {
        // An own, migrated, throwaway database; never the Compose one.
        var options = new DbContextOptionsBuilder<SimulationDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("PROBE_DATABASE")).Options;
        await using var creator = new SeriesUnitOfWork(new SimulationDbContext(options));
        var created = Series.Create(new SeriesSettings { Episodes = 3 }, 1, null, new(8), 1, DateTimeOffset.UtcNow);
        created.Start(1, DateTimeOffset.UtcNow);
        creator.Add(created);
        await creator.SaveAsync(default);

        await using var lateContext = new SimulationDbContext(options);
        await using var recovery = new SeriesUnitOfWork(new SimulationDbContext(options));
        var late = await lateContext.Series.SingleAsync(series => series.Id == created.Id);
        (await recovery.FindAsync(created.Id, default))!.Interrupt();
        await recovery.SaveAsync(default);

        SeriesEpisodeResult[] results = [new(created.Id, 1, EpisodeOutcome.ExitReached, 1, 1, 0)];
        late.AddProgress(results, 0, null, TimeSpan.FromSeconds(1));
        lateContext.EpisodeResults.AddRange(results);
        await Assert.ThrowsExactlyAsync<DbUpdateConcurrencyException>(() => lateContext.SaveChangesAsync());

        await using var check = new SeriesUnitOfWork(new SimulationDbContext(options));
        var saved = (await check.FindAsync(created.Id, default))!;
        Assert.AreEqual((SeriesState.Interrupted, 0, created.Settings), (saved.State, saved.Won, saved.Settings));
        Assert.IsEmpty(await check.GetSavedEpisodeNumbersAsync(created.Id, default));
        check.Remove(saved);
        await check.SaveAsync(default);
    }
}
```

## Added by the Architect, 2026-12-22
Docker runs again. The check of the appendix passed against an own, migrated `postgres:18` container; `simulation.series` has no own column for `xmin`; `AiSandBox.IntegrationTests`: 9 passed. The blocker is closed. `FailedEpisodesLimit` below 1 lifted to 1: correct, requirement 12 means both settings.
