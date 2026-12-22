# Review 5: 0007-series

Date: 2026-12-22. Scope: `git diff 1f34bb6..HEAD` at HEAD `ebc752c`, the whole feature again. Reviewer subagent with effort `xhigh`, asked for by the user. It read the code and ran the reference checker and searches; it did not build or run tests, so everything about behavior is derived from reading. Saved by the Architect: new findings in full with the ids of `state.md`, the rest shortened.

**Verdict: approve.** No blocker, no major, 2 new minor findings, both rare. Neither has to be fixed before the merge.

## Earlier findings
- RV-9: fixed. Every successful choice ends a loss, so an old loss cannot stay open while the database works.
- RV-1: still holds. Only commands of the user can produce repeated pairs of warnings, one per command, as decided.
- RV-2 to RV-8: still fixed.

## New findings

### RV-10, minor: a start committed late between the two reads of the choice leaves two series `Running`
**Location:** `src/AiSandBox.Simulation/Application/SeriesCoordinator.cs:307-317`, `SeriesRun.cs:530-542`.

**Problem.** `ChooseNextAsync` reads in two statements: first the series that are `Running` or `Interrupted`, then the first `Queued` one. There is no transaction around them, so each sees its own state of the database. The comment at line 310 covers a late commit before the first read, not one between the two.

**Scenario** (A first in the queue, B second):
1. The worker saves A as `Running`. The server freezes during the commit, and the save is given up after 30 seconds.
2. The recovery finds nothing `Running`, because A is not committed yet.
3. The first read of the choice finds nothing.
4. A's commit goes through.
5. The second read returns B, because A is no longer `Queued`. B starts.

Now A is `Running` without a run, next to B.

**Why it matters.** The API shows two running series, and B has overtaken A (requirement 4). A *stop all* during B misses A, because `StopOthersAsync` takes only `Queued` and `Interrupted`; A becomes `Interrupted` afterwards and holds the queue (requirement 9). No result is lost or saved twice, and it repairs itself: the next choice interrupts A, and stop or cancel of A works.

**Likelihood:** very low. The server must freeze for 30 seconds exactly in the commit of a start, and the commit must land between two queries.

**Suggested fix.** Read all three states with one `GetByStatesAsync` and take the first `Queued` from that list. Then A is seen either as `Running`, or as `Queued` and first, and its save fails on `xmin`. `FindNextQueuedAsync` can be deleted.

### RV-11, minor: the warning about a wrong setting is repeated at every failed start
**Location:** `SeriesCoordinator.cs:325-326`; `src/AiSandBox.Simulation/Infrastructure/SeriesConfiguration.cs:28`, `:45`.

**Problem.** `GetThreads` and `GetFailedEpisodesLimit` log their warnings inside the change that is passed to `ChangeAsync`, before it is known whether the start was saved. `ThreadsAdjusted` does it after the save.

**Scenario.** `FailedEpisodesLimit` is 0, a series is queued, and the database can be read but not written. Every try, so every 5 seconds, writes "Setting ... is too low" again.

**Why it matters.** Requirement 12 wants one `Warning`. It needs a wrong setting and an unwritable database at the same time.

**Suggested fix.** Return the raw value with the value used, and log after the save as for the threads. Leaving it is defensible.

## Checked without a finding
- Interleavings of run, worker, commands, shutdown and late commits: stop and cancel against the natural end, a save and a fault; *stop all* against the next choice; a command that loses the database while another series saves; loops that wait for room at the last numbers; a given-up access against its own cancellation. All end correctly except RV-10.
- Requirements 1 to 15: met, except the two findings.
- Memory, error classes, no exception text in the database or the API, no password in the log.
- The tests of rounds 3 and 4 prove what they say; no realistic way was found for them to fail falsely.

## Not findings
- A recovery that is committed but reported as lost leaves the series `Interrupted` without its own `Warning`. The state in the API is right.
- The spec does not say what happens when the computer sleeps during a series. The sleep may count as running time, and a save in progress could be given up, which makes the series `Interrupted`. Not checked; can be decided with 0005 or 0008.
