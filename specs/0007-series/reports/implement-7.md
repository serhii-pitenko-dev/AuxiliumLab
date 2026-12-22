# Implement 7: RV-10 and RV-11

Date: 2026-12-22. RV-10 and RV-11 of `review-5.md` are fixed. Not committed.

## State
- `dotnet build AiSandBox.slnx --no-incremental`: 0 warnings, 0 errors. `check-references.ps1`: exit code 0.
- Unit tests: 414 passed (Simulation 311, Host 98, Decision 5). Simulation run 5 times, the others once.
- `AiSandBox.IntegrationTests`: 46 passed, run once, own Testcontainers only.

## RV-10
- `SeriesCoordinator.ChooseNextAsync` reads `Running`, `Interrupted` and `Queued` with one `GetByStatesAsync` call. A `Running` or `Interrupted` series holds the queue; otherwise the first of the list starts. A comment says why it is one read.
- `FindNextQueuedAsync` is deleted from `ISeriesUnitOfWork`, `SeriesUnitOfWork` and the in-memory store.
- Only the started or interrupted series are changed. The unit test checks on the in-memory store that the series behind is never saved again. For PostgreSQL this was not tested, it rests on the documentation below.

Test `SeriesWorkerTests.StartThatIsCommittedDuringTheChoiceDoesNotLetTheNextSeriesStart`, with a second series queued behind the late one. For it `InMemorySeriesStore.HoldRead` got `afterReading`: the query has read, but its answer is held back.

| Late commit | Old code | New code |
|---|---|---|
| Before the choice reads | passes, was covered before | the choice interrupts the first series |
| After the (first) read | fails: the second series is `Running` too | the choice still starts the first series, its save is rejected because of the changed version, and the recovery after 5 seconds interrupts it |

So the late commit can still be reproduced with one read. What cannot happen any more is a commit between two reads, because there is only one. The second row now proves that the outdated view is rejected and the second series does not overtake. The test uses the version check of the in-memory store, not `xmin` of PostgreSQL.

Documented behavior it rests on:
- PostgreSQL 18, Read Committed: one `SELECT` sees one snapshot, two successive ones can see different data (https://www.postgresql.org/docs/18/transaction-iso.html).
- EF Core: `SaveChanges` compares every tracked entity with its snapshot to find what has changed (https://learn.microsoft.com/en-us/ef/core/change-tracking/change-detection).

## RV-11
- `ISeriesConfiguration` returns a `SeriesSetting`: key, value to use, and the wrong value if there is one. `SeriesConfiguration` has no logger any more.
- `SeriesCoordinator.StartNextAsync` logs it after the save, before `ThreadsAdjusted`. The texts, properties and their types are unchanged; the messages are now in `SeriesLog`.
- `Series:Threads` is not read when the series has its own number, so there is no warning about it.

Tests:
- `SeriesDatabaseLossTests.WrongSettingsAreReportedOnceWhenTheStartIsSaved`, with and without an own number of threads: four rejected starts without a warning about a setting, then exactly one per wrong setting that is used, none more at the next look at the empty queue. On the old code both cases failed, with 8 and 4 warnings during the rejected starts.
- `SeriesConfigurationTests` checks the returned `SeriesSetting` instead of counting log calls.

## Files
- `src/AiSandBox.Simulation/Application/`: `ISeriesConfiguration.cs`, `ISeriesUnitOfWork.cs`, `SeriesCoordinator.cs`, `SeriesLog.cs`
- `src/AiSandBox.Simulation/Infrastructure/`: `SeriesConfiguration.cs`, `SeriesUnitOfWork.cs`
- `tests/AiSandBox.Simulation.UnitTests/`: `InMemorySeriesStore.cs`, `SeriesConfigurationTests.cs`, `SeriesDatabaseLossTests.cs`, `SeriesWorkerTests.cs`

## To know
- The log category of the two setting warnings changes from `SeriesConfiguration` to `SeriesCoordinator`.
- Every choice now loads all queued series instead of one: at each start and at least once a minute while nothing runs. The length of the queue has no limit in the code read here; *stop all* already loads the same list.

No deviations, no open questions.
