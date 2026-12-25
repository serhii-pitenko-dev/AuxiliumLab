# Review round 1: 0013-model-training

- Reviewed commit: `04665c2d1e1324e6d827eb5e4c478546556fa096` (whole feature, base `08aa81a39396bef034ee4d458b55f68fed7f8dfc`)
- **Verdict: approve.** No blocker, no major, 6 minor findings. TD-1 is known and not repeated.
- Reviewed by reading code and tests; no test project was run and nothing built.

(Saved by the Architect from the reviewer's report, slightly shortened.)

## Mandatory checks
| Check | Result |
|---|---|
| `engineering/check-references.ps1` | exit 0 |
| Forbidden randomness and time in `Domain/` and `Application/` | no match |
| `Domain/` without `Infrastructure` and external libraries | ok |
| Only Host and Migrations call `Add<Context>` | ok, otherwise only tests |
| Host uses no type of `AiSandBox.UI.Web` | ok |
| New `AppException` subtypes take their codes from `ErrorCodes` | ok, all 7 |
| ADR 0004 | ok except RV-2 |
| gRPC, Protobuf, ONNX only in `AiSandBox.Integrations.AI` | ok |

## Findings, all minor
- **RV-1** `docs/adr/0003-stack-and-runtime.md:104`: an empty line between the head and the first row breaks the table of open decisions. Fix: delete the line.
- **RV-2** `Simulation/Contracts/AddedPreset.cs:6`, `SavePresetHandler.cs:34` (ADR 0004): the command returns `ModelName`, which belongs to another aggregate and is not a value the server chose. Fix: return id and radius only, or add the exception to ADR 0004 on purpose.
- **RV-3** `Decision/Application/TrainedModelLoader.cs:40`, `Integrations.AI/Models/OnnxModelEvaluator.cs:42` (AC-12, AC-18), not proven by a run: a file that loads but fails when it is run gives an `OnnxRuntimeException` instead of `ModelUnreadableException`, so a series ends with `WorkerFault`, a live run with `Unexpected`, a training with `EngineFailed`. Models of our own trainer should not cause it. Fix: convert the exception for the test evaluation too, inside Integrations.AI.
- **RV-4** `CancelTrainingHandler.cs:22` (requirement 11 in the case of AC-13): when a deletion is committed but its answer is lost, `NoticeDeletedModel` is never called, also not by a second cancel (404). *Save* of a kept live run stays enabled until it gets the 409. No data is wrong. Fix: call it also when the training is not found.
- **RV-5** `Simulation/Domain/TrainingStage.cs:48`: `IsFinished` is not used, except for its `Ignore` in `TrainingStageMapping.cs:13`. Fix: delete both or use it in `Training.ModelRadius`.
- **RV-6** `tests/AiSandBox.Simulation.UnitTests/InMemorySeriesStore.cs:198`: a doubled carriage return; Git keeps the whole file with Windows line ends, so its diff shows all lines. Fix: normal line ends.

## Review focus
1. One sequence over two tables: no defect. Place = highest of both tables + 1 under the lock of the coordinator; choice and recovery read both in one REPEATABLE READ transaction; recovery also catches a start that was committed late; *Stop all* touches only series; `Training.Revision` refuses a save after a recovery or deletion.
2. `TrainingRun`: no defect. Every end disposes games, then session; the test model is in a `using`; the token is checked inside the semaphore of the saves; strict order of the games.
3. Input: no defect. The same class in training and play; numbers of the actions are converted only in `ActionDraw` and `ml/trainer/games.py`.
4. Threads: no defect. Only the ONNX session and its run options are shared.
5. Text of the trainer: no defect. Database, `GET /api/trainings/{id}`, its page as plain text and the `Error` line of requirement 24; nowhere else.
6. Boundaries: ok except RV-2.
7. Old database: no defect. The migration only adds.

## Additional places
- Rename against the saves of a run: coordinator lock, then `saving`; a run never takes the first one, so no deadlock.
- Deletion against a new use of a model: every pair of the table in `implement-4.md` is protected, the order is the same everywhere (presets, training, series); both orders have tests.
- AC-11 with an `Interrupted` series is covered by `ModelInPlayTests.cs:128`.
- Disposal of a loaded model, `ModelDeleted`, `TrainerNotAvailable` in the UI, `ml/`, the shortened tests: no defect.

## Not checked
Test runs, browser and real container (relies on the reports); OC-4, OC-5 and AC-26 are open; of most UI tests only names and data rows were read; RV-3 is not proven.
