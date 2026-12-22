# Review 3: 0007-series

Date: 2026-12-22. Scope: `git diff bc374dc...HEAD`, HEAD `895be6d`. The reviewer read the code and ran the reference checker and searches; it did not build or run tests. Saved by the Architect, shortened.

**Verdict: approve.** No blocker, no major, no new minor finding.

## Findings of round 2
| Id | Result | Evidence |
|---|---|---|
| RV-6 | fixed | `savingFailed` is in the group of the holder of the lock; `NoticeSavingFailed` and `NoticeSaved` are gone |
| RV-7 | fixed | The comment in `SeriesWorker.cs:54-56` agrees with the code and with plan D-7 |
| RV-8 | fixed | Both tests wait for the timer of `AnswerLimit` before they move the clock; the same gap in `TestClock.UntilTimerAsync` is closed |

## Checked without a finding
- The behavior of the loss state did not change: `savingFailed` is used only while `commandLock` is held, and is set and cleared at the same places under the same conditions. `EndLoss` logs *is back* exactly as before.
- The changed tests still prove what they proved before; `InterruptedSeriesHoldsTheQueueUntilTheUserDecides` proves more.
- Reference checker, forbidden randomness and clock, layering, error codes, ADR 0004.

## Rest, not a finding
`UntilTimerAsync` recognizes a timer by its due time. In theory a timer of an earlier access that has just ended, set at the same clock time and not disposed yet, could satisfy the wait. Derived from reading, not reproduced. No action needed.
