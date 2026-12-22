# Review 2: 0007-series

Date: 2026-12-22. Scope: `git diff 837528a...HEAD`, HEAD `881b1d8`, and completely `SeriesCoordinator.cs`, `SeriesWorker.cs`, `SeriesRun.cs`, `SeriesDatabase.cs`, `WakeSignal.cs`, `SeriesUnitOfWork.cs`, `DatabaseErrors.cs` and the five command handlers. The reviewer read the code and ran the reference checker and searches; it did not build or run tests. Saved by the Architect: new findings in full with the ids of `state.md`, the rest shortened.

**Verdict: approve.** No blocker, no major, 3 minor.

## Findings of round 1
RV-1 to RV-5 are fixed. RV-1: `SeriesWorker.cs:57` pauses after a failed start; only a successful choice ends the loss (`SeriesCoordinator.cs:150`); tests on the in-memory store and on PostgreSQL. RV-2: ordered by id as well, tested on PostgreSQL.

## State of a loss
Correct. No state was found in which nothing wakes the worker or commands stay refused for ever, and no loop without a pause. A command that notices a loss always signals after it has released the lock; the signal is kept when it comes before the wait. After a failed start the queue still has something to start, or a command has changed it by a successful save, so a choice that saved nothing does not end this loss wrongly.

Rest, not a finding: when a run completes by itself and the cancel that waited for it cannot delete the series, one extra pair *lost* / *is back* is possible. It does not repeat.

## New findings

### RV-6, minor: `savingFailed` has a lock and two methods that it does not need
**Location:** `src/AiSandBox.Simulation/Application/SeriesCoordinator.cs:35-36`, `:309-323`, `:333`.

**Problem.** The field is in the group protected by `readinessGate`, with `NoticeSavingFailed` and `NoticeSaved` only to take that gate. Every access (lines 64, 71, 147, 150, 214) already happens while `commandLock` is held.

**Why it matters.** The file separates "used only by the holder of the lock" from "protected by the gate". A reader now looks for a concurrent access that does not exist, in the most difficult class of the feature.

**Suggested fix.** Move the field to the first group (lines 24-27), assign it directly and delete the two methods. `EndLoss` checks it before it takes the gate for `lossLogged`. Behavior does not change.

### RV-7, minor: plan D-7 and the comment in the worker leave out the loss noticed by a command
**Location:** `plan.md`, D-7 ("at once only after the loss of a run"); `src/AiSandBox.Simulation/Application/SeriesWorker.cs:54-55` ("Otherwise with a pause").

**Problem.** When a command notices the loss and no series runs, the worker recovers at once too: the signal of the command wakes it and `pause` is false. `CommandsThatCannotBeSavedReportOneLoss` depends on this. The behavior is fine, because there is at most one immediate recovery per command.

**Why it matters.** The plan says "only", which is not true. Somebody who corrects the code to match would make the user wait 5 seconds after every failed command.

**Suggested fix.** D-7: "at once after the loss of a run or one noticed by a command; after a failed recovery, choice or start only after 5 seconds". Worker comment, for example: "A failed recovery, choice or start is tried again after a pause: ...".

**Architect:** D-7 is corrected; the comment in the code is left.

### RV-8, minor: two tests move the clock before the timer is certain to exist
**Location:** `tests/AiSandBox.Simulation.UnitTests/SeriesWorkerTests.cs:219` and `:240`. Both lines are from before round 1 (`045dc73`).

**Problem.** The tests wait until the save is reached and then advance the clock by `AnswerLimit`. `SeriesDatabase.WaitForAnswerAsync` starts the access with `Task.Run` (line 68) and sets its 30-second timer after that (line 69). If the save is reached first, the clock moves before the timer exists. The timer then never fires, and the test fails by its time limit.

**Why it matters.** A rare failure without a defect in the program. It was not seen; all reported runs were green. The tests at `SeriesDatabaseLossTests.cs:75` and `:115` already guard against it.

**Suggested fix.** Add `await host.Clock.UntilTimerAsync(SeriesDatabase.AnswerLimit);` before both `Advance` calls.

## Checked without a finding
Reference checker, forbidden randomness and clock, layering, error codes, ADR 0004. The new tests make sense: they compare the exact times of the tries and check the cause of RV-1 on PostgreSQL in two ways. ADR 0003, the overview, the glossary and the rules match the code.
