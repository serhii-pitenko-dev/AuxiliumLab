# Test 5: 0007-series

Date: 2026-12-22, commit `ce04814` plus the test change of this round (not committed).

**Result: RV-10 and RV-11 are fixed, no defects.** OC-1 to OC-3 were not repeated, as ordered. Criteria that the change did not touch were not checked again one by one: `test-1.md` to `test-4.md` count for them, and their automated tests are green here.

## Test runs
| What | Runs | Result |
|---|---|---|
| `AiSandBox.Simulation.UnitTests` | 10 | 311 passed each time |
| `AiSandBox.Host.UnitTests` | 3 | 98 passed each time |
| `AiSandBox.Decision.UnitTests` | 3 | 5 passed each time |
| `AiSandBox.IntegrationTests`, with the new test | 3 | 47 passed each time |
| The new test alone | 8 | passed each time |

`dotnet build AiSandBox.slnx --no-incremental`: 0 warnings, 0 errors. `check-references.ps1` (`pwsh`): exit code 0.

## Open findings
| Id | Result | Evidence |
|---|---|---|
| RV-10 | fixed | New integration test (below), and a one-off on PostgreSQL that commits the late start right after the first read of the choice. Old code (`src` of `26af383`): both series are `Running`. New code: the first is `Running`, the second stays `Queued`; then `Interrupted`, resume, both `Completed`. |
| RV-11 | fixed | One-off with the real Host on PostgreSQL, `Threads` = `many`, `FailedEpisodesLimit` = 0, starts rejected by a trigger. New code: no warning about a setting in 4 failed tries; one for each of the two settings after the saved start; none more in 3 idle minutes (test clock). A later series with its own number of threads gives one, for the limit. Old code: 8 warnings in the 4 failed tries. |

## New test
`SeriesUnwritableDatabaseTests.StartCommittedDuringTheNextStartDoesNotLetASecondSeriesRun`, real Host on PostgreSQL:
1. One series runs, two are queued. A transaction of the test sets the first queued one to `Running` and stays open. The running series ends, and the worker's own start waits for the row lock (seen in `pg_stat_activity`). Then the test commits.
2. The worker's start is rejected and it pauses. The first is `Running`, the second `Queued`.
3. After 5 seconds the first is `Interrupted`. The warnings are exactly: lost, interrupted, back.
4. After a resume both complete, one result each.

A trigger records every update of a row. The full list for the two series is: first `Running`, `Interrupted`, `Queued`, `Running`, `Completed`, then second `Running`, `Completed`. So two were never `Running` together, and nothing was written for the second before its own start; its `xmin` also stayed the same up to the resume.

What the test guards:
- The version check on the real `xmin`. Without the concurrency token (scratch clone) it fails: the start is not rejected.
- **Not** the single read: it also passes on the old code, because there the late start was committed after both reads. The single read is guarded by the unit test `StartThatIsCommittedDuringTheChoiceDoesNotLetTheNextSeriesStart` (it fails on the old code according to `implement-7.md`), and was checked on PostgreSQL only by the one-off above.

## Duration of a choice
Time of the whole choice: read, change and save. Scratch clones, Release build, own container on the development computer, after a warm-up of 200 series. Median of the first 50 choices, with nearly the full queue:

| Queued series | New code | Old code |
|---|---|---|
| 1,000 | 6.7 ms (maximum 22 ms) | 2.1 ms |
| 10,000 | 70 ms (maximum 125 ms) | 3.4 ms |

With almost nothing queued it is 2 to 3 ms in both. Running 1,000 queued series of one episode took 7.2 s instead of 5.2 s. The spec has no limit for this, so it is not a defect. In the case of 10,000 the throwaway test itself hit its 60 s wait limit after about 570 series on the new code; the measured choices are valid.

## Coverage of this round
| AC / requirement | Method | Tests | Result |
|---|---|---|---|
| Requirements 4 and 7, a late start (RV-10) | test | The new test; unit: `StartThatIsCommittedDuringTheChoiceDoesNotLetTheNextSeriesStart` (2 cases) | pass |
| Requirement 12, D-14, warning about a wrong setting (RV-11) | test | Unit: `WrongSettingsAreReportedOnceWhenTheStartIsSaved` (2 cases), `SeriesConfigurationTests` | pass |
| AC-22 | test | `SeriesThreadsTests`, `ThreadsAreBroughtWithinTheLimitsOfTheComputer`, `SeriesApiTests` | pass |
| AC-11, AC-25, AC-26 (OC-1 to OC-3) | one-off | Not repeated, as ordered | see `test-1.md` |
| All others | test | see `test-1.md` | pass (regression run) |

## New defects
None, neither in production code nor in a test.

## Environment problems
None that blocks a criterion. `check-references.ps1` needs `pwsh`; in Windows PowerShell 5.1 it stops with an error of its own.

## Manual checks for the user
None. No check is left for the Architect.
