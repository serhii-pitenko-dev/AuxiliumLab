# Implement 4: RV-1 to RV-4

Date: 2026-12-22. RV-1, RV-2, RV-3 and RV-4 of `review-1.md` are fixed. Not committed.

## State
- `dotnet build AiSandBox.slnx --no-incremental`: 0 warnings, 0 errors. `check-references.ps1`: no violations.
- Unit tests: 407 passed (Simulation 304, Host 98, Decision 5; 3 new). Simulation run 6 times, the others twice.
- `AiSandBox.IntegrationTests`: 41 passed, run once; afterwards only line breaks in comments changed.

## RV-1
- `SeriesWorker`: only the loss of a run is followed by a recovery at once. After a loss while a series is chosen or started, the worker waits 5 seconds (injected clock).
- `SeriesCoordinator`: the recovery only lets commands in again. The loss ends, with *The database is back*, when the next choice of a series has succeeded, also the choice "nothing to start".
- Loss noticed by a command: there was no loop without a pause, because the worker recovers once per command. But there was a pair of warnings per try: with an empty queue the choice "nothing to start" writes nothing and succeeds.
- **Exception to the decided rule, please confirm.** The decision has two parts that contradict each other in this case: "nothing to start" ends the loss, and no pair of warnings per try. When the save of a command failed, the choice "nothing to start" therefore does not end the loss; it ends at the first choice after something was saved again (a command, a start, an interruption). Consequence: after a short loss during the save of a command, with nothing to start, *is back* comes only with the next successful command. Commands are accepted before that.
- Known rest: a *stop all* with nothing to stop writes nothing, but counts as a successful command. Failing commands alternating with it still give a pair each time.
- With a database that cannot be written and a series in the queue, commands are accepted only between the recovery and the failed start, so a short moment every 5 seconds. Otherwise they get 503.

Tests in `SeriesDatabaseLossTests`; the first two failed on the code before the fix (no 5-second timer; 3 losses instead of 1):
- `StartOfASeriesThatCannotBeSavedIsTriedEveryFiveSecondsAndReportedOnce`
- `CommandsThatCannotBeSavedReportOneLoss`
- `LossNoticedByACommandEndsAlsoWithoutASeriesToStart` (keeps the ordinary case; passed before too)

Existing tests changed because of the decided behavior:
- `StartThatIsCommittedAfterTheRecoveryIsInterrupted`: moves the clock by the 5 seconds.
- `LostDatabaseInterruptsTheSeriesAndIsReportedOnce`: *interrupted* now comes before *is back*.
- `SeriesRestartTests.LossOfTheDatabaseInterruptsTheSeriesAndAResumeCompletesIt` (integration): waits for *is back*, because it is logged shortly after commands are accepted. This is a test of the tester; without the change it could fail by timing.

## RV-2
Order by position, then id, in both queries of `SeriesUnitOfWork` and in `InMemorySeriesStore`; the comments of `ISeriesUnitOfWork` say so. No test of its own for equal positions. Documentation of EF Core: an ordering should be fully unique, `OrderBy(...).ThenBy(...)` (https://learn.microsoft.com/en-us/ef/core/querying/pagination). The index stays on state and position, so no migration.

## RV-3
Overload `SeriesCoordinator.ExecuteAsync(Func<Task>, CancellationToken)`. Stop, stop all, resume and cancel return nothing.

## RV-4
Comment in `SeriesExtensions` as suggested.

## For the Architect
- Confirm or reject the exception under RV-1.
- Plan D-7 says "until it succeeds, then one `Warning` that the database is back"; that is no longer exact.
