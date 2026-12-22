# Test 3: 0007-series

Date: 2026-12-22, commit `5be82b9` plus the test changes of this round (not committed).

**Result: RV-6 to RV-8 are fixed, no regression, no defect in production code.** Three tests had races or a wait that proved too little; they are fixed (below). OC-1 to OC-3 were not repeated, as ordered. Criteria that the change did not touch were not checked again one by one: `test-1.md` and `test-2.md` count for them, and their automated tests are green here.

## Test runs
All on the final code.

| What | Runs | Result |
|---|---|---|
| `AiSandBox.Simulation.UnitTests` | 20 | 306 passed each time |
| The same under processor load (36 busy loops on 24 logical processors, started and stopped by the tester) | 5 | 306 passed each time |
| `AiSandBox.Host.UnitTests` | 5 | 98 passed each time |
| `AiSandBox.Decision.UnitTests` | 5 | 5 passed each time |
| `AiSandBox.IntegrationTests`, own Testcontainers | 3 | 44 passed each time |

`dotnet build AiSandBox.slnx --no-incremental`: 0 warnings, 0 errors. `check-references.ps1`: exit code 0.

## Open findings
| Id | Result | Evidence |
|---|---|---|
| RV-6 | fixed | Read: the five accesses to `savingFailed` (`SeriesCoordinator.cs:64`, `71`, `147`, `214`, `315`) are all between taking and releasing `commandLock`. `EndLoss` has one caller, `StartNextAsync`, inside the lock. The value is set and cleared in the same places as before, and *is back* is logged under the same condition. The tests of a loss are green, among them `CommandsThatCannotBeSavedReportOneLoss`, which depends on this field. |
| RV-7 | fixed | Read: the comment agrees with the code and with D-7. |
| RV-8 | fixed | With a forced delay of 30 ms before the 30-second timer is set, exactly the two tests of the finding fail in their old version. With the fix all 306 pass. |

## `TestClock`
**It cannot hang.** `CreateTimer` sets the inner timer first and calls `watch.Pulse()` after it. `StateWatch.UntilAsync` takes the task of the next pulse before it checks the condition, so a pulse between the check and the wait is not missed.

Checked with forced delays of 30 ms in a scratch clone, 3 runs each: before the inner timer is created, and between its creation and the pulse. 306 passed each time. With the old condition and the first delay at least 20 test cases fail, so the race that `implement-5.md` found by reading was real.

## Changes in `tests/`
All in `tests/AiSandBox.Simulation.UnitTests`.

1. **`SeriesWorkerTests.TimeSpeedAndTimeLeftCountOnlyTheRuns`.** The race is real: with forced delays the old test fails with `DatabaseNotReadyException`.
   - The suggested fix, only waiting for the idle timer, is not enough. A command releases the lock first and signals the worker after that. In between the worker can already set an idle timer, which the signal then ends; the worker looks at the queue once more, and the hour would fall into that access. With forced delays the test still fails this way.
   - Now the worker's first look at the queue is held until the stop has returned. The signal is then there before the worker waits, so the only idle timer is the last one. It passes with the same delays.
2. **`SeriesDatabaseLossTests.CommandThatIsSavedButReportedAsLostHasHappened`.** The same short-lived idle timer, here before the recovery: the next command could be rejected. Reproduced with forced delays (`cancel`). It now waits for the message *database is back*.
3. **`SeriesQueueTests.InterruptedSeriesHoldsTheQueueUntilTheUserDecides`.** No false failure, but the wait could end on the old idle timer, before the worker had looked at the queue; the check would then prove nothing. The clock now moves by one second before the start, so the timer must be a new one. Found by reading.

Every other `Advance` and every other wait for the idle timer in the unit and integration tests was read; no further case was found.

The delays were put into a scratch clone only. None of these races was seen in a run without them.

## Coverage of this round
| AC / requirement | Method | Tests | Result |
|---|---|---|---|
| Requirements 7 and 13, AC-16, AC-17 (loss of the database, RV-6) | test | `SeriesDatabaseLossTests`, `SeriesWorkerTests`; integration: `SeriesUnwritableDatabaseTests`, `SeriesRestartTests` | pass |
| AC-10 (interrupted series holds the queue) | test | `SeriesQueueTests`; integration: `SeriesRestartTests` | pass |
| Running time, speed and time left | test | `TimeSpeedAndTimeLeftCountOnlyTheRuns`, `SeriesSavingTests` | pass |
| AC-11, AC-25, AC-26 (OC-1 to OC-3) | one-off | Not repeated, as ordered | see `test-1.md` |
| All others | test | see `test-1.md` | pass (regression run) |

## New defects
None in production code. The three test problems above are fixed.

## Environment problems
None.

## Manual checks for the user
None. No check is left for the Architect.
