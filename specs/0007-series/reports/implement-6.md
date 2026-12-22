# Implement 6: RV-9

Date: 2026-12-22. RV-9 of `review-4.md` is fixed as plan D-7 says. Not committed.

## State
- `dotnet build AiSandBox.slnx --no-incremental`: 0 warnings, 0 errors. `check-references.ps1` (PowerShell 7): exit code 0.
- Unit tests: 410 passed (Simulation 307, Host 98, Decision 5). Simulation run 6 times, the others once.
- `AiSandBox.IntegrationTests`: 44 passed, run once, own Testcontainers only.

## Code
`src/AiSandBox.Simulation/Application/SeriesCoordinator.cs`: `savingFailed` is deleted with every place that set or checked it, and the comment of `EndLoss` is corrected. A loss now ends with the next successful choice, also "nothing to start".

`SeriesWorker.cs` and `ISeriesUnitOfWork.cs` are unchanged: no comment there explains the old rule. The pause of the worker (RV-1) is unchanged.

## Tests
`tests/AiSandBox.Simulation.UnitTests/SeriesDatabaseLossTests.cs`:
- `CommandsThatCannotBeSavedReportOneLoss` is now `EveryCommandThatCannotBeSavedIsALossOfItsOwn`: after each of three failed commands there is one more pair of *lost* and *is back*; the accepted command after them adds none.
- New: `LossWhileNothingRunsIsReportedAlsoAfterACommandThatCouldNotBeSaved`. A failed command, *is back*, then a loss that the worker notices by its own look after the idle minute: the warnings are exactly lost, back, lost, back.
- Both were run on the old code first and failed there: the log had only the first *lost*.

Other tests with expectations about these messages were read; none expects the old rule, so none was changed:
- `SeriesUnwritableDatabaseTests`: a series is queued and its start fails, so no choice succeeds and there is still one *lost* until the repair. This is the check that RV-1 still holds, together with the unit test `StartOfASeriesThatCannotBeSavedIsTriedEveryFiveSecondsAndReportedOnce`.
- `SeriesRestartTests`: the database is stopped or has no tables, so the recovery itself fails: one *lost*, and one *is back* where that is checked.
- `SeriesWorkerTests`, `SeriesFailureTests`: the same, one loss with one end.

## Deviations, open questions
No deviations. One limit of the rule, found by reading: a second command that fails after the recovery but before the next choice of the worker (normally a very short time) belongs to the loss that is still open, so the two give one pair. That fits D-7 ("follows when the next choice has succeeded"), but not its sentence "every failed command is a loss of its own" word for word. Nothing is hidden by it: *is back* still follows, and the next loss is reported.
