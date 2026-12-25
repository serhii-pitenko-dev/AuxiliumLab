# Test round 2: 0013-model-training

Result: TD-2 is fixed. No new defect. The full run is green: 2,203 unit tests and 157 integration tests. All numbers are from 2026-12-25.

## TD-2: fixed
A connection that breaks during a write (AC-12). "Unit" is `GrpcTrainerTests`; the red results without the fix in the unit tests are those of the implementer (`implement-6.md`), I did not repeat them.

| Expected | Tests | Proven |
|---|---|---|
| *Trainer not available* before the trainer was reached | Unit: `ConnectionThatBreaksInTheFirstMessageIsNotAvailable` (3 exceptions), `ConnectionThatClosesAtOnceIsNotAvailable` (the test that found TD-2), `ConnectionThatBreaksInTheQuestionForTheStatusIsNotReachable` | yes, in the client; see "Limits" |
| *Trainer failed* after it | Unit: `ConnectionThatBreaksInALaterMessageIsAFailure` (3 exceptions), `ConnectionThatBreaksInALargeMessageIsAFailure` (real HTTP/2); integration: `ConnectionThatBreaksWhileHostWritesIsAFailureOfTheTrainer` (new) | yes, up to the API |
| A cancel stays a cancel | Unit: `CancelTogetherWithABrokenConnectionIsACancel` (cancel in the write and after it) | yes, in the client |
| The silence limit keeps its own message | Unit: `SilenceTogetherWithABrokenConnectionIsAFailure` | yes |
| An error of our own code stays visible | Unit: `ErrorThatIsNotOfTheConnectionStaysVisible` | yes, for `InvalidOperationException` |

`BreakingHandler` fixes the order (first the write fails, then the request), so these tests do not depend on luck.

**Added:** `TrainingOverGrpcTests.ConnectionThatBreaksWhileHostWritesIsAFailureOfTheTrainer`, a whole training with the real API, database and gRPC client. Before, no test showed the reason that the API gives in this case.
- Method: real messages are small, so the script answers in advance without reading, until the window of the call (768 KiB) is full. Then Host is held in the middle of a message, and the connection breaks.
- Checked: `Failed`, `TrainerFailed`, stage 1, 0 episodes, no text, a TraceId, no usable model; the next training is `Completed`.
- With `GrpcTrainerSession.cs` of 9fe9116, in a copy outside the repository, it fails: `EngineFailed` instead of `TrainerFailed`, with `IOException: The request was aborted`. This is TD-2.
- With the fix: green alone, 5 more times alone, and in the full run.

**Limits**
- *Not available* because of a broken first write was not tried in a whole training: the first message is too small to break it reliably. The client is tested as above; `TrainingWithoutATrainerHasNoModel` tests the way from *not available* to the API, with a trainer that is off.
- A cancel together with a broken write was not tried in a whole training either.

## Coverage
| AC | Method | Tests or check | Result |
|---|---|---|---|
| AC-12 | test | Those of round 1 and those above | pass |
| Other `test` criteria | test | As in `test-1.md`; all C# tests ran again | pass |
| AC-27, AC-28 | test, trainer | Python tests not repeated, `ml/` is unchanged; result of round 1 | pass |
| AC-25 | one-off, OC-2 | Repeated, see below | pass |
| AC-22, AC-23, AC-24, AC-29 | one-off | OC-5, OC-3, OC-1, OC-4, see below | for the Architect |
| AC-26 | manual | See below | for the user |

## One-off checks
| Check | Still counts? | Why |
|---|---|---|
| OC-1 (AC-24) | yes, from round 1 | Nothing in `ml/`, `contracts/` or `compose.yaml` has changed since a1cd607, before round 1. The fix does not change the image or the ports |
| OC-2 (AC-25) | repeated, pass | The fix changes `src/`. Results below |
| OC-3 (AC-23) | the result of round 1 does not | The fix changes how a lost trainer is handled. Repeated by the Architect on the fixed build, who adds the numbers here |
| OC-4 (AC-29) | yes, from round 1 | A figure without a limit. The fix changes only `catch` blocks and a constructor for tests; the way of a message without an error is the same |
| OC-5 (AC-22) | yes, from round 1 | The same |

OC-2:

| Command | Result |
|---|---|
| `dotnet build AiSandBox.slnx --no-incremental` | 0 warnings, 0 errors, exit 0 |
| `pwsh -NoProfile -File engineering/check-references.ps1` | no violations, exit 0 |
| `dotnet ef migrations has-pending-model-changes --no-build --project src/AiSandBox.Migrations --startup-project src/AiSandBox.Migrations --context <SimulationDbContext, StatisticsDbContext>` | no changes in both, exit 0 |

## Full test run
Commit b0cb1f1 plus my uncommitted changes in `tests/AiSandBox.IntegrationTests/TrainingOverGrpcTests.cs`, `tests/Shared/ScriptedCall.cs` (`WaitForFullWindowAsync`) and `tests/Shared/ScriptedTrainer.cs` (the window is set to Kestrel's default, so that the test knows it). Nothing was changed after the run.

After the build above: `dotnet test --no-build --project tests/<project>`, no filter. The six unit projects ran at the same time, then the integration project alone.

| Project | Passed | Failed | Skipped | Exit code |
|---|---|---|---|---|
| Decision.UnitTests | 40 | 0 | 0 | 0 |
| Host.UnitTests | 385 | 0 | 0 | 0 |
| Integrations.AI.UnitTests | 44 | 0 | 0 | 0 |
| Simulation.UnitTests | 1218 | 0 | 0 | 0 |
| Statistics.UnitTests | 15 | 0 | 0 | 0 |
| UI.Web.UnitTests | 501 | 0 | 0 | 0 |
| IntegrationTests | 157 | 0 | 0 | 0 |

The integration run took 6 min 24 s (13:10 to 13:16). `dotnet format whitespace --verify-no-changes` finds nothing in the three changed files. Output: `C:/Users/Serhii/AppData/Local/Temp/claude/s/793686117465/scratchpad/r2-*.log`.

## Open findings from earlier rounds
| Id | Result |
|---|---|
| TD-2 | fixed |
| TD-1, TD-3, RV-1 to RV-6 | not fixed, known, stay as they are; not checked again |

## New defects
None.

## Environment problems
None. No command was denied.

## Manual checks for the user
AC-26, still pending:
1. `docker compose up -d --wait`, start Host.
2. Menu *Training*, *New training*, *Start*.
3. Watch the page of the training.

Expected: it is obvious which map the model is learning on, how far it is and how well it does.

## One-off check of the Architect: OC-3 (AC-23) repeated on b0cb1f1, 2026-12-25: pass
A copy of Host (Debug, outside the repository), the real container and the Compose database.

| Step | Observed |
|---|---|
| Host killed during training 11, training 12 waits, Host started again | 11 is `Failed` (`Interrupted`, 186 episodes), 12 is `Completed` in the same container |
| `docker compose stop trainer` during training 13, training 14 waits | 13 is `Failed` (`TrainerFailed`, 45 episodes, TraceId) at once; a start while it is off: 503 `TrainerNotAvailable`; after `up -d --wait` 14 is `Completed` |
| Cancel of training 15 while the trainer learns, training 16 waits | 204 after 0.09 s, then 404; 16 plays 3.3 s after the cancel, in the same container |

A first try sent its starts before Host had finished its recovery and got 503 `DatabaseNotReady`; the script did not wait long enough.
