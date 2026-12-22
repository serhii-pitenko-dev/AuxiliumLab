# Implement 5: RV-6 to RV-8

Date: 2026-12-22. RV-6, RV-7 and RV-8 of `review-2.md` are fixed. Not committed.

## State
- `dotnet build AiSandBox.slnx --no-incremental`: 0 warnings, 0 errors. `check-references.ps1` (PowerShell 7): exit code 0.
- Unit tests: 409 passed (Simulation 306, Host 98, Decision 5). Simulation run 6 times, the others once.
- `AiSandBox.IntegrationTests`: 44 passed, run once, own Testcontainers only.

## RV-6
Checked first, by reading: every access to `savingFailed` happens while `commandLock` is held. `ExecuteAsync` has the lock from `EnterForCommandAsync` until its `finally`; `StartNextAsync` (also its call of `EndLoss`, the only one) and `RecoverAsync` use the field between `WaitAsync` and the release in `finally`.

`SeriesCoordinator.cs`: the field is in the group of the holder of the lock and is assigned directly; `NoticeSavingFailed` and `NoticeSaved` are gone. `EndLoss` checks it before it takes the gate for `lossLogged`. Behavior is the same.

## RV-7
Only the comment in `SeriesWorker.cs`; it now says the same as D-7.

## RV-8
- `SeriesWorkerTests.cs`: `UntilTimerAsync(SeriesDatabase.AnswerLimit)` before the clock moves in `SaveWithoutAnAnswerIsGivenUpAndCannotBeCommittedLater` and `StartThatIsCommittedAfterTheRecoveryIsInterrupted`.
- Every other `Advance` in the unit and integration tests was read. None that has to fire a timer lacks a wait for it.
- **The same pattern was in the helper `TestClock.cs`, fixed too.** `CreateTimer` lists the timer before it creates the one of `FakeTimeProvider`, so `UntilTimerAsync` could return in between, and the guard was not certain either. It now counts a timer only when the inner one exists. `RetryClock` (integration) already has the right order.
- `FakeTimeProvider`: a new timer counts from the current time of the clock, so an `Advance` before it does not count (source, branch `main`, not the tag of our version 11.1.0: https://github.com/dotnet/extensions/blob/main/src/Libraries/Microsoft.Extensions.TimeProvider.Testing/FakeTimeProvider.cs).
- The race was not reproduced, before or after the fix; the fix follows from the order in the code.

## For the Architect
Not fixed, because it is the opposite pattern (a timer that must not fire): `TimeSpeedAndTimeLeftCountOnlyTheRuns` in `SeriesWorkerTests.cs` moves the clock by one hour right after `StopAsync`. The worker can still be choosing the next series then, and its 30-second limit would fire: a false loss, and the following resume could be refused. Found by reading, never seen. Possible fix: wait for `UntilTimerAsync(SeriesWorker.IdleInterval)` before that `Advance`.
