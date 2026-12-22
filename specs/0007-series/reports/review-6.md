# Review 6: 0007-series

Date: 2026-12-22. Scope: `git diff 496120e...HEAD` at HEAD `cf83487` (RV-10, RV-11, their tests, plan D-3 and D-14), plus the code these changes can affect. Reviewer subagent with effort `xhigh`. It read the code and ran the reference checker, searches and read-only git commands; it did not build or run tests, so everything about behavior is derived from reading. Saved by the Architect, shortened.

**Verdict: approve.** No blocker, no major, no new minor findings.

## Earlier findings
- RV-10: fixed. One `GetByStatesAsync` for `Running`, `Interrupted` and `Queued`: one statement, one snapshot. `FindNextQueuedAsync` is gone.
- RV-11: fixed. `SeriesConfiguration` returns what is wrong as data; `StartNextAsync` logs it only after `ChangeAsync` has returned.
- RV-1 to RV-9: still fixed as far as this change touches them. No loop without a pause was found, and `EndLoss` still follows every successful choice.

## A start committed late
A is first in the queue and its start was given up; B is second.

| A's start is committed | What happens |
|---|---|
| Before the recovery reads | The recovery interrupts A. A holds the queue. |
| After the recovery has read, before the choice reads | The choice sees A as `Running`, interrupts it and starts nothing. |
| After the choice has read, before its save | The new start of A fails on `xmin`: a loss, 5 seconds pause, then the recovery interrupts A. B is not touched. |
| While the choice waits for A's row lock | The same, when the lock is released. |
| After the choice has saved its own start of A | The late one fails on `xmin`. A has exactly one run. |

A command between recovery and choice either sees the late state or fails as a whole on `xmin`. After a shutdown the next Host meets one of the rows above. No series can be skipped.

**Rest case, not a finding.** Two series can still be `Running` together when two given-up transactions are pending at the same time: a resume or start of X at position p, and a start of A that got the same position p. X is committed first, has the lower id and runs, then A's start is committed. The old code had this case too, and the next choice repairs it.

## Checked without a finding
- Order by `QueuePosition`, then `Id`. Nothing is written for series that are only loaded.
- Setting warnings: once per started series, after the save; texts and properties unchanged; requirement 12 and AC-22 hold. Besides the category, the event name of the two messages changed; nothing in the repository searches for it.
- The new tests prove what they say. One theoretical window for a false failure: `UntilTimerAsync(AnswerLimit)` in `SeriesWorkerTests` could take the timer of the previous save for the new one. Older tests use the same pattern; never seen. Useful to know if "Waited in vain: a timer of 00:00:05" ever appears.
- Plan D-3 and D-14, overview, glossary, ADR 0002 to 0004 and the rules agree with the code.

## Not checked
- The runs, timings and one-off checks of `test-5.md` were taken as reported. OC-1 to OC-3 were not repeated.
