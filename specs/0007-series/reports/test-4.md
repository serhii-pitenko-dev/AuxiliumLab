# Test 4: 0007-series

Date: 2026-12-22, commit `ec15adf` plus the test changes of this round (not committed).

**Result: RV-9 is fixed, RV-1 still holds, no defect in production code.** One older integration test had a race and failed once; it is fixed (T4-1 below). OC-1 to OC-3 were not repeated, as ordered. Criteria that the change did not touch were not checked again one by one: `test-1.md` to `test-3.md` count for them, and their automated tests are green here.

## Test runs
| What | Runs | Result |
|---|---|---|
| `AiSandBox.Simulation.UnitTests` | 10 | 307 passed each time |
| `AiSandBox.Host.UnitTests` | 3 | 98 passed each time |
| `AiSandBox.Decision.UnitTests` | 3 | 5 passed each time |
| `AiSandBox.IntegrationTests`, before the fix of T4-1 | 3 | 45 of 46, 46, 46 |
| `AiSandBox.IntegrationTests`, final code | 3 | 46 passed each time |
| `SeriesUnwritableDatabaseTests` alone, final code | 8 | 4 passed each time |

`dotnet build AiSandBox.slnx --no-incremental`: 0 warnings, 0 errors. `check-references.ps1`: exit code 0. The unit tests ran before the fix of T4-1, which touches only the integration test project.

## Open findings
| Id | Result | Evidence |
|---|---|---|
| RV-9 | fixed | New integration test `SeriesUnwritableDatabaseTests.LossAfterARejectedCommandIsReportedToo`, two cases. With the old `SeriesCoordinator.cs` (scratch clone) both cases fail: the log has only the first *lost*. |
| RV-1 | still fixed | `QueuedSeriesInAReadOnlyDatabaseRunsAfterTheRepair` and `SeriesWhoseStartIsRejectedRunsAfterTheRepair`: 4 tries, one pause of 5 seconds for each, one `Warning` in all, and one *is back* after the repair. Without the pause in `SeriesWorker.cs` (scratch clone) both fail. |

## New test
`LossAfterARejectedCommandIsReportedToo`, real Host on PostgreSQL, nothing queued:
1. A trigger rejects the insert of a start: 503 `DatabaseLost`, no row. *lost* and *is back* are logged without moving the clock.
2. The trigger is removed, then the container is stopped. The second loss is noticed by the worker's own look after the idle minute (case 1) or by a start (case 2).
3. The container is started again. The warnings of Simulation are exactly lost, back, lost, back; a new series completes and adds none.

For it, `RetryClock` also counts the idle waits of the worker, and the server of the class can be stopped.

## Coverage of this round
| AC / requirement | Method | Tests | Result |
|---|---|---|---|
| Requirement 13, one `Warning` per loss and one *is back* (RV-9) | test | The new test; unit: `EveryCommandThatCannotBeSavedIsALossOfItsOwn`, `LossWhileNothingRunsIsReportedAlsoAfterACommandThatCouldNotBeSaved` | pass |
| Requirements 7 and 13, tries 5 seconds apart (RV-1) | test | The two tests named above; unit: `StartOfASeriesThatCannotBeSavedIsTriedEveryFiveSecondsAndReportedOnce` | pass |
| AC-11, AC-25, AC-26 (OC-1 to OC-3) | one-off | Not repeated, as ordered | see `test-1.md` |
| All others | test | see `test-1.md` | pass (regression run) |

## New defects
None in production code.

**T4-1, minor, in a test, fixed.** `QueuedSeriesInAReadOnlyDatabaseRunsAfterTheRepair` failed in 1 of the first 3 integration runs.
- Cause: `PostgresServer.SetReadOnlyAsync` closes the connections on the server, but the dead ones stay in the pool. After the repair the test sends a `GET` while the worker makes its next try. If the `GET` gets the dead connection, it is answered with 503 and the test fails. That answer is known and accepted (`review-4.md`, "Not findings"). The race is older than this round.
- Evidence: the output of the failed run was not kept, so its message is not known. The test alone then passed 25 of 25 times. With a `GET` forced right after the repair (scratch clone) it failed 3 of 3 times with that 503.
- Fix: the helper also empties the pool. The forced version then passed 5 of 5 times.

## Decided, not a defect
A second command that fails after the recovery and before the worker's next choice belongs to the loss that is still open. Not tested.

## Environment problems
None.

## Manual checks for the user
None. No check is left for the Architect.
