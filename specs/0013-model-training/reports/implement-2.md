# Implementation round 2 (B): T-2, T-3

Result: T-2 and T-3 done. The solution builds with 0 warnings, all 1,932 unit tests are green, `check-references.ps1` passes. The integration tests were not run (as told). Nothing is committed. `aisandbox-trainer` runs and is healthy, no other container of mine is left.

## Done
- **Simulation `Contracts/`:** `ITrainer`, `ITrainerSession`, `IModelInputs`, `IModelInput`, `ITrainedModelLoader`, `ITrainedModel` with their data types and three exceptions; `BrainKind.TrainedModel`. `EpisodeSetup.Model`; `DecisionSetup` with radius, speed and model. `EpisodeRunner` refuses a model without its brain, the brain without a model and another radius (`EpisodeSetupValidator.CheckModel`).
- **Decision:** `Contracts/` (`IModelEvaluatorFactory`, `IModelEvaluator`), `Domain/` (`ModelInput`, `ActionDraw`, `TrainedModel`, `TrainedModelDecisionMaker`), `Application/` (`ModelInputs`, `TrainedModelLoader`).
- **`AiSandBox.Integrations.AI`:** `Models/` (ONNX), `Training/` (gRPC client), `IntegrationsAIModule.AddIntegrationsAI`. Registered in Host, setting `Trainer:Address`; without it the address of `compose.yaml` is used.
- **Host, for now:** `TrainedModel` is not in `GET /api/options`, so no form offers it, and it is 400 with the field `brain` in live runs, series and presets. Two places, both marked with T-7: `OptionsController`, `EpisodeSettingsValidator`.
- **Tests:** new project `AiSandBox.Integrations.AI.UnitTests` (31), `ModelInputTests`, `ActionDrawTests`, `TrainedModelTests` in Decision, cases in Simulation and Host. `tests/Shared`: `ScriptedTrainer.cs`, `ScriptedCall.cs`, four files `Fixtures/model-r*`.
- `Directory.Packages.props`, `AiSandBox.slnx`, `check-references.ps1`, `overview.md` (only the rows and the arrow of the new project; the rest is T-9).

## Check with the real container (a program outside the repository, deleted)
| What | Result |
|---|---|
| Two stages (4 games x 100, 1 game x 150 steps, two rollouts each) | done in 3 s; both models loaded by our loader; the log of the trainer says *Training ended after 2 stages*; free at once |
| A second `OpenAsync` meanwhile | refused as busy; `GetStatus` says busy |
| Cancel while playing | free at the next status |
| Cancel 0.5 s into the answer after 16,384 steps | returned at once; busy for 1.1 s more, then free without a restart |
| Container stopped | `GetStatus` answers after 2.0 s, `OpenAsync` gives `TrainerNotAvailableException` |

## Deviations and notes
- `ErrorCodes.TrainerFailed` is new and not in D-16: every `AppException` needs a code.
- `ErrorTexts.cs` in the UI has texts for the three new codes, because a UI test demands one for every code. T-8 can improve them.
- `EpisodeStateTests` had a test that `DecisionSetup` has only seed and actors. D-3 changes that; the test now expects radius and speed too, and still no map.
- `ITrainedModel` has one member, `VisionRadius`, so that the runner can check it. Otherwise it is opaque.
- The parameter of `StepAsync` and `FinishStageAsync` is `gameSteps`: the analyzer forbids `step`.
- `rules/integrations.md` and `rules/decision.md` still say that this project must not exist before the ADR. I followed the plan; T-9 changes them.
- ONNX Runtime does not say in the pages I read that one session can be used by many threads. Our tests and the trial of the spec confirm it.
- `reports/implement-1.md` was already changed in the working copy while I worked; not by me.

## For the tester
- **`ScriptedTrainer`:** `await ScriptedTrainer.StartAsync(script, port)`, `Address`, `Port`, `IsBusy`, `AnswersStatus = false`, `WaitForCallAsync`, `BreakConnections`; `DisposeAsync` is "trainer off", a new one with the same port is "on again". The project needs both files of `tests/Shared` and, if it has no ASP.NET Core yet, the framework reference.
- **`ScriptedCall.PlayAsync(model, chooseAction, insteadOf)`** plays the normal course. `insteadOf` sees every message first and returns true when it has ended the script, for example after `SendFailureAsync`; `StaySilentAsync` and `BreakConnectionAsync` end by themselves. `Ended` says how the call ended: `ClosedByHost`, `Cancelled` or `EndedByScript`.
- `WatchedClock` (Integrations.AI.UnitTests) tells when the client has set its limit anew. Before `Advance`, wait until the script has got the message; the limit is set before it is sent.
- AC-16 is covered by `OnnxModelEvaluatorTests` and `ActionDrawTests`; AC-4 and AC-5 by `ModelInputTests` with observations made by hand. Open for you: AC-4 with the real field of view, and the same input in a training and in a live run.
- `TrainedModelEpisodeTests` plays 60 episodes with 1 and 8 threads through the real modules.
- Two faults put in on purpose were found: `Alive` not setting the limit anew, and a cancel instead of a clean end after the last model.

## For the next implementer (round C)
- **Last input of an episode (AC-6):** `EpisodeRunner` does not observe after the last step, so the decision session never gets that observation. `TrainingRun` needs a way to it inside Simulation, for example `Episode.Observe()` after the end. The contracts have no place for it yet.
- **Order of a session:** `OpenAsync`, then per stage `StartStageAsync`, `StepAsync`..., `FinishStageAsync`. Always `await using`. After a finished stage `DisposeAsync` closes the stream and waits at most 5 seconds for the end; in every other case it cancels. It never throws.
- **Memory:** the arrays of a call can be used again after it has returned.
- **Errors:** a cancelled token gives `OperationCanceledException`. `TrainerNotAvailableException` comes only from `OpenAsync`, both when off and when busy. Silence of 2 minutes counts only while an answer is awaited.
- **Text of the trainer:** `TrainerFailedException.Text` has the whole text and is not in `Message`, so it has to be logged separately. The domain cuts it to the last 4,000 characters. PostgreSQL does not take the character 0 in a text.
- **Model of a stage:** `FinishStageAsync` returns it unchecked. `ITrainedModelLoader.Load` checks it; its `ModelUnreadableException` is *Trainer failed* there.
- **Tests that start Host:** `Trainer:Address` in `appsettings.json` is the real container. As soon as something in Host opens a training, `HostFactory` should set another address, as it does for the database.
- `EpisodeSetupValidator.Validate` accepts `TrainedModel` without a model on purpose, because series and presets are checked with it before a model is loaded.
- `ApiExceptionHandler` gives 400 for the new codes until T-7 maps them.

## Open questions and blockers
- None.
