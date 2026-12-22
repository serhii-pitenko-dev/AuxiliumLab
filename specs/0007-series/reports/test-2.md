# Test 2: 0007-series

Date: 2026-12-22, commit `263c749` plus the tests of this round (not committed).

**Result: RV-1 to RV-4 are fixed, no regression, no new defects.** One observation about read-only databases is below. Criteria that the fix did not touch were not checked again one by one: `test-1.md` counts for them, and all their tests are green here.

## Test runs
| What | Runs | Result |
|---|---|---|
| Unit tests on the final code | 5 | 409 passed each time (Simulation 306, Host 98, Decision 5). Before this round 407. |
| `AiSandBox.IntegrationTests` on the final code | 3 | 44 passed each time, 1.6 to 1.9 minutes. Before this round 41. |

`dotnet build AiSandBox.slnx --no-incremental`: 0 warnings, 0 errors. `check-references.ps1`: exit code 0, no violations (PowerShell 7).

## Open findings
| Id | Result | Evidence |
|---|---|---|
| RV-1 | fixed | Unit: the two tests of `implement-4.md`. PostgreSQL: `SeriesUnwritableDatabaseTests` (new). Real Host process, see below. |
| RV-2 | fixed | `SeriesCommandTests.SeriesWithTheSameQueuePositionRunInTheOrderOfTheirIds` (new, PostgreSQL). The positions are made equal with SQL, the highest id first, so the rows lie in the opposite order. Without `ThenBy` in `FindNextQueuedAsync` the test fails. The second query (`GetByStatesAsync`) was only read: its order shows only in the order of messages. |
| RV-3 | fixed | Read: stop, stop all, resume and cancel return nothing; the overload wraps the generic one. |
| RV-4 | fixed | Read: the comment has the suggested text. |
| RV-5 | not checked here | Docs, fixed by the Architect in `eefcb57`. |

## Coverage of this round
"(I)" is `tests/AiSandBox.IntegrationTests`, the others are in `tests/AiSandBox.Simulation.UnitTests`. "New" are tests of this round.

| AC / requirement | Method | Tests | Result |
|---|---|---|---|
| Requirements 7 and 13, RV-1: tries 5 s apart, one `Warning`, runs after the repair without a restart | test | `SeriesUnwritableDatabaseTests` (I, new): `QueuedSeriesInAReadOnlyDatabaseRunsAfterTheRepair` (`default_transaction_read_only`), `SeriesWhoseStartIsRejectedRunsAfterTheRepair` (a trigger; a sequence in the database counts the tries); `SeriesDatabaseLossTests.StartOfASeriesThatCannotBeSavedIsTriedEveryFiveSecondsAndReportedOnce` | pass |
| Requirement 4, RV-2 | test | `SeriesWithTheSameQueuePositionRunInTheOrderOfTheirIds` (I, new) | pass |
| AC-10 | test | `SeriesQueueTests`: `InterruptedSeriesHoldsTheQueueUntilTheUserDecides`, `QueuedSeriesRunAfterAStartOfHost`; `SeriesRestartTests` (I); `SeriesDatabaseLossTests.ShutdownEndsThePauseAndTheNextStartRunsTheSeries` (new) | pass |
| AC-16 | test | `SeriesRestartTests` (I): Host without a database, without tables; `SeriesQueueTests.CommandsBeforeTheRecoveryChangeNothing`; 503 for commands in the pause and 200 for reads: `SeriesUnwritableDatabaseTests` (I, new) | pass |
| AC-17 | test | `SeriesRestartTests.LossOfTheDatabaseInterruptsTheSeriesAndAResumeCompletesIt` (I); `SeriesDatabaseLossTests`, with `StartThatIsSavedButReportedAsLostIsInterruptedAfterThePause` (new); `SeriesWorkerTests` (4 tests of a loss) | pass |
| AC-27 | test | `SeriesFailureTests.FaultOutsideOfAnEpisodeFailsTheSeriesAndTheQueueGoesOn`; `SeriesWorkerTests.FaultWithoutASeriesDoesNotEndTheWorker` | pass |
| AC-11, AC-25, AC-26 | one-off | Not repeated, as ordered; short check below | see `test-1.md` |
| All others | test | see `test-1.md` | pass (regression run) |

## Do the tests notice errors?
Five deliberate errors, one by one, in a scratch clone:

| Error | Failing tests |
|---|---|
| No pause after a failed start (the code before the fix) | 4 unit, 2 integration |
| *Is back* already logged by the recovery | 2 unit, 2 integration |
| No order by id in `FindNextQueuedAsync` | 1 integration |
| A failed save of a command is not remembered | 1 unit |
| Pause also after the loss of a run | 7 unit |

## Search for ways to get stuck
Not permanent, in a scratch clone: 1,000 random runs on the in-memory database. Three clients sent all five commands, while the database went away, rejected all saves, only starts or only interruptions, or saved and then reported a loss. Then the database worked again.

- In every run commands were accepted again, every queued series ran, interrupted ones ran after a resume, counters equalled the results, no `Error` was logged.
- 1,421 losses and 1,421 *is back*, strictly in turn. 331 starts of a series were rejected.
- The first versions of this script failed because of errors in the script itself (its check of the text, its end, a clock that ran too fast), not of the program.
- Limit: in memory, not on PostgreSQL.

## Short check with a real Host process
Release build in a clone, own container `postgres:18`, real clock.

- 20,000 episodes, seed 987654321: `Completed`, 7,874 won, 12,126 lost, 0 failed, as in round 1; 20,000 rows with the numbers 1 to 20,000. List 200, unknown id 404, invalid body 400, resume of a completed series 409.
- Start rejected by a trigger for 21 s: 5 tries, one `Warning`. All 1,349 commands sent in this time got 503. After the repair the series was `Completed` within 4.6 s, without a restart.
- Read-only database, empty queue: 7 failing starts gave one loss. Before it there was one pair of its own, because the test had closed the connections (`57P01`).
- The password was not in the output or the log file.

## Observation, not a defect
After `ALTER DATABASE ... SET default_transaction_read_only = off`, Host's commands still got 503 `DatabaseLost` (8 of 8 in about 6 s) until its open connections were closed. PostgreSQL applies such a setting only to new connections, and Host reuses its pooled ones. I did not measure how long it lasts without closing them. It concerns only this way of making a database writable again, and the fix did not change it. Closing the connections or restarting Host helps.

## New defects
None.

## Environment problems
None that block a criterion.

## Manual checks for the user
None. No check is left for the Architect.

## Changes in `tests/`
- New (I): `SeriesUnwritableDatabaseTests`, `RetryClock`. Changed (I): `SeriesCommandTests` (one test), `SeriesScenario` (clock, `StartHost`), `PostgresServer.SetReadOnlyAsync`, and the package `Microsoft.Extensions.TimeProvider.Testing` in the project file, as the plan allows.
- Changed: `SeriesDatabaseLossTests` (two tests).
- The container, the clones and the processes of the checks are removed. The user's containers were not touched.
