# Test 1: 0007-series

Date: 2026-12-22, commit `8cf2561` plus the tests of this round (not committed). TT-1 to TT-8 and OC-1 to OC-3 are done.

**Result: every acceptance criterion passes. No defects.** For the user's decision: saving limits a series with the default settings (OC-2).

## Test runs
| What | Runs | Result |
|---|---|---|
| Unit tests on the final code | 5 | 404 passed each time (Simulation 301, Host 98, Decision 5). Before this round 355. |
| `AiSandBox.IntegrationTests` on the final code | 3 | 41 passed each time, 1.5 minutes. Before this round 10. |

The build has 0 warnings and 0 errors. No regression: the older unit tests are green.

## Coverage
Classes without another name are in `tests/AiSandBox.Simulation.UnitTests`; "(I)" is `tests/AiSandBox.IntegrationTests`, "(H)" is `tests/AiSandBox.Host.UnitTests`.

| AC | Method | Tests or check | Result |
|---|---|---|---|
| AC-1 | test | `EpisodeSeedTests` (checked: has all 12 numbers of the spec) | pass |
| AC-2 | test | `SeriesTests.SeriesRunsToItsEndWithTheResultsOfItsEpisodes` (I) | pass |
| AC-3 | test | `SeriesCommandTests.ThreadsDoNotChangeTheResults` (I, real brain); `SeriesWorkerTests.SeriesRunsToCompletedWithEveryResultOnce` | pass |
| AC-4 | test | `SeriesThreadsTests.ExactlyAsManyEpisodesAsThreadsAreInProgress` | pass |
| AC-5 | test | `SeriesRequestTests.EveryLimitIsAcceptedAndNothingOutsideIsSaved` (I); `SeriesApiTests.StartRejectsABodyThatIsNotValid` (H, names of the fields) | pass |
| AC-6 | test | `SeriesQueueTests.SeriesRunOneAfterAnotherInTheOrderOfTheirStart` | pass |
| AC-7 | test | `SeriesQueueTests.ResumedSeriesGoesBehindNewerOnesAndRunsOnlyTheMissingEpisodes`; `SeriesCommandTests.StoppedAndResumedSeriesHasTheResultsOfAnUninterruptedOne` (I) | pass |
| AC-8 | test | `SeriesCommandTests` (I): `CancelledSeriesLeavesNothingButOneMessage` (six states), `CancelDuringASaveLeavesNothing`, `DeletionThatFailsKeepsTheSeries` | pass |
| AC-9 | test | `SeriesCommandTests` (I): `CommandThatTheStateDoesNotAllowChangesNothing` (all 7 pairs), `UnknownSeriesIsNotFound` | pass |
| AC-10 | test | `SeriesQueueTests`: `InterruptedSeriesHoldsTheQueueUntilTheUserDecides`, `QueuedSeriesRunAfterAStartOfHost`; `SeriesRestartTests` (I): `ShutdownKeepsFinishedEpisodesAndTheNextStartInterrupts`, `QueueGoesOnWhenTheInterruptedSeriesIsStoppedOrCancelled` | pass |
| AC-11 | one-off | OC-1 | pass |
| AC-12 | test | `SeriesRestartTests.ShutdownKeepsFinishedEpisodesAndTheNextStartInterrupts` (I) | pass |
| AC-13 | test | `SeriesFailureTests.FailedEpisodesAreCountedAndLoggedAndTheOthersGoOn` | pass |
| AC-14 | test | `SeriesFailureTests`: `LimitOfTenIsExactWhenTwelveThreadsFailAtTheSameMoment` (20 rounds), `SeriesWithoutAnyValidResultIsFailedBelowTheLimitToo`; `SeriesWorkerTests.LimitOfFailuresIsExactWhenSeveralThreadsFailAtOnce` (limit 3, valid results kept); `SeriesRequestTests.TextOfAnExceptionIsOnlyInTheLog` (I) | pass |
| AC-15 | test | `SeriesFailureTests`: `ResumeRunsTheFailedEpisodesAgain`, `LastEpisodeThatFailsAfterAResumeDoesNotFailTheSeries`, `SeriesWithoutAWonEpisodeIsCompleted`; `SeriesTests.EndOfARunIsDecidedByTheEpisodes` (every episode lost); `SeriesWorkerTests.CancellationOfTheBrainItselfIsAFailedEpisode` | pass |
| AC-16 | test | `SeriesRestartTests` (I): `HostWithoutAReachableDatabaseWorksWhenItIsBack`, `HostWithoutTablesWorksWhenTheDatabaseIsMigrated`; `SeriesQueueTests.CommandsBeforeTheRecoveryChangeNothing` | pass |
| AC-17 | test | `SeriesRestartTests.LossOfTheDatabaseInterruptsTheSeriesAndAResumeCompletesIt` (I); `SeriesDatabaseLossTests` (5 tests); `SeriesWorkerTests`: `LastSaveThatIsReportedAsLostCounts`, `SaveWithoutAnAnswerIsGivenUpAndCannotBeCommittedLater`, `StartThatIsCommittedAfterTheRecoveryIsInterrupted` | pass |
| AC-18 | test | `SeriesSavingTests`: `SaveStartsOneSecondAfterTheOldestWaitingResult`, `ThousandWaitingResultsAreSavedAtOnce`, `NoEpisodeStartsWhileASaveIsHeldBackAndAThousandWait`; `SeriesWorkerTests.RunningTimeIsSavedEveryTenSecondsWithoutAResult` | pass |
| AC-19 | test | `SeriesWorkerTests.TimeSpeedAndTimeLeftCountOnlyTheRuns`; `SeriesSavingTests`: `SpeedAndTimeLeftAreEmptyUntilAnEpisodeHasEnded`, `RunningTimeAfterACrashIsTheLastSavedOne` | pass |
| AC-20 | test | `SeriesSavingTests`: `OutcomeOfTheLastEpisodeCountsMoreThanTheRequest` (6 cases), `RequestBeforeTheLastStepLeavesTheEpisodeMissing`, `ShutdownDuringTheLastSaveLeavesTheSeriesCompleted`; `SeriesWorkerTests.StopDuringTheLastSaveIsAConflictAndTheSeriesIsCompleted` | pass |
| AC-21 | test | `SeriesRequestTests.LinesOfAnEpisodeHaveItsIdsAndOtherLinesDoNot` (I) | pass |
| AC-22 | test | `SeriesThreadsTests` (4 tests); `SeriesWorkerTests.ThreadsAreBroughtWithinTheLimitsOfTheComputer`; `SeriesApiTests` (H, 5 threads give 400) | pass |
| AC-23 | test | `SeriesRequestTests`: `ListHasTheNewestFirstInPages`, `UnreadableResumeChangesNothing` (I); `SeriesApiTests` (H) | pass |
| AC-24 | test | `SeriesQueueTests`: `StopAllStopsAnInterruptedSeriesAndTheQueueBehindIt`, `ResumeDuringAStopAllTakesEffectAfterIt`; `SeriesWorkerTests.StopAllStopsTheRunningAndTheQueuedSeriesInOneTransaction`; `SeriesCommandTests.StopAllStopsTheRunningAndTheQueuedSeries` (I) | pass |
| AC-25 | one-off | OC-2 | pass, with a decision for the user |
| AC-26 | one-off | OC-3 | pass |
| AC-27 | test | `SeriesFailureTests.FaultOutsideOfAnEpisodeFailsTheSeriesAndTheQueueGoesOn` (both cases); `SeriesWorkerTests.FaultWithoutASeriesDoesNotEndTheWorker` | pass |

## Search for races
- Permanent, repeated in a loop: stop and cancel against the natural end (100 moments each), two equal commands at the same time (20 rounds each), the limit of failures (20 rounds).
- Not permanent, in a scratch clone: 1,500 random runs on the in-memory database. Each had three clients that started, stopped, resumed, cancelled and stopped all, a shutdown in the middle, restarts, and in two thirds of the runs lost, late and wrongly reported saves. No violation: nothing saved after a stop or cancel, counters equal to the results, no episode saved twice, no hanging command, every series could be brought to its end.
- Do the tests notice errors? Eight deliberate errors were put into the clone one by one (a late result dropped, no exact limit, no pause at 1,000, others forgotten by stop all, no waiting for the lock, wrong time of a save, place kept by a resume, the last batch and the state in two transactions). Every one made at least one test fail.
- Limit of this: the random runs use the database in memory. On PostgreSQL only the named integration tests and the one-off checks ran.

## OC-1 (AC-11): pass
Own container `postgres:18`, Host as a process (Release), 20,000 episodes, seed 987654321, 12 threads. Killed after 3,000 saved results; after the start `Interrupted` with 3,000, unchanged 1.5 s later; resume 204; `Completed` with 7,874 won, 12,126 lost, 0 failed. The uninterrupted series gave the same numbers. Both have 20,000 rows with the numbers 1 to 20,000, `EXCEPT` in both directions: 0 rows.

## OC-2 (AC-25): pass; saving limits a series
Release build, default settings of an episode, seed 20261222, i7-14650HX (16 cores, 24 logical processors), PostgreSQL in Docker on the same computer. Containers of the user were running (`rt*`, `religiontexts*`, `auxilium-timescaledb`), so the numbers have some noise. The counter for the time in a save was only in the clone. 100,000 episodes each, after a warm-up of 20,000, two rounds in one process:

| Threads | Episodes per second | Processor load of Host | Load of the computer | A save was running |
|---|---|---|---|---|
| 1 | 9,000 / 13,000 | 11 % / 11 % | 18 % / 19 % | 35 % / 43 % of the time |
| 12 (default) | 27,300 / 28,300 | 38 % / 36 % | 44 % / 51 % | 99 % / 99 % |
| 24 | 25,800 / 26,400 | 50 % / 45 % | 57 % / 56 % | 99 % / 99 % |

The peak working set of this process was 352 MB, for all rows together: a peak only grows.

**Saving limits a series, also with the default settings.** From 12 threads on a save runs all the time, the episodes wait for room, and 24 threads are not faster than 12. For comparison, the same build with the saves switched off:

| Threads | Without saving | With saving |
|---|---|---|
| 1 | 15,100 | 9,000 to 13,000 |
| 12 | 61,200 | about 28,000 |
| 24 | 59,200 | about 26,000 |

So the most that a faster save can bring here is about a factor of 2 on 12 threads. `COPY` itself was not measured. In absolute numbers: 1,000,000 episodes with 24 threads took 44 s.

Smaller maps are limited in the same way: 5x5 with 20 turns 16,900 (24 threads) and 29,900 (12 threads); 2x1 with 1 turn 24,500 (24 threads).

Peak working set, each run in a new process, default threads:

| Pair | 10,000 episodes | 100,000 episodes | Difference |
|---|---|---|---|
| 1 | 283 MB | 304 MB | 21 MB |
| 2 | 254 MB | 288 MB | 34 MB |
| 3 | 258 MB | 289 MB | 31 MB |

All below 50 MB. In the process with 1,000,000 episodes the peak was 307 MB.

Resume of 1,000,000: stopped with 4,977 episodes left. The resume answered after 14 ms, and the series was `Completed` 0.46 s after the request, including the reading of 995,023 numbers. Cancelling it took 0.37 s.

## OC-3 (AC-26): pass
- `dotnet build AiSandBox.slnx --no-incremental`: 0 warnings, 0 errors. `check-references.ps1`: no violations. `has-pending-model-changes`: none for both contexts.
- Empty database: 2 migrations of Simulation, 1 of Statistics; second run 0 and 0.
- Database migrated by the runner of commit `8017fbf` (0002): 1 and 0; second run 0 and 0. The history rows of 0002 are unchanged, also their `xmin`. Both databases have the same schema (`pg_dump -s`).

## Additional checks with the real Host process
- Database that does not answer (container paused during a series of 1,000,000): commands got 503 after 30.0 s; one `Warning` for the loss; 4.9 s after the end of the pause commands worked, the series was `Interrupted`, and its counters equalled its 21,000 results.
- `Series:Threads` changed from 12 to 3 in `appsettings.json` while Host ran: the next series used 3, without a restart.
- The password of the database was not in the output or the log file.

## Open findings
None from earlier rounds.

## New defects
None.

## Environment problems
None.

## Manual checks for the user
None. No check is left for the Architect.

## Changes in `tests/`
- New, Simulation.UnitTests: `SeriesQueueTests`, `SeriesFailureTests`, `SeriesSavingTests`, `SeriesDatabaseLossTests`, `SeriesThreadsTests`, `ThreadGate`. Changed: `CollectingLog.OnEntry`, `SeriesTestHost.RequestShutdownAsync`.
- New, IntegrationTests: `SeriesCommandTests`, `SeriesRestartTests`, `SeriesRequestTests`, `SeriesScenario`, `ScriptedBrain`. Changed: `SeriesHost` (settings, public wait), `PostgresServer` (stop and start with a fixed port), `SeriesTests` (shared formula of the seed).
- The container, the clones and the processes of the one-off checks are removed. The user's containers were not touched.
