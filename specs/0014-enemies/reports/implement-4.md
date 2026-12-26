# Implementation 4: T-9, T-10, T-11 (part (b): contract, trainer, input, client)

## State
- All three tasks are done. A training of the hero without enemies runs on the new contract with the old settings, stages, rollouts, threshold and progress. Nothing of T-12 to T-15 is begun. Nothing is committed.
- `dotnet build AiSandBox.slnx`: 0 warnings, 0 errors, the integration tests compile. `check-references.ps1`: exit code 0.
- Unit tests, project after project, 0 failed: Simulation 1,347, UI 672, Host 450, Decision 92, Integrations.AI 58, Statistics 19 (2,638). After the last line-break edits in tests only Decision, Integrations.AI and the 118 training and enemy tests of Simulation ran again.
- Tests of `ml/` in the image `aisandbox-trainer:0014`: 24 passed, 46 s. The image stays for the tester.
- The real C# client against the real trainer container (throwaway program with random inputs, port 15491, container removed): hero alone with input 1, and both sides at once with input 2 and two enemies per game; two stages each. The numbers of learnings were as expected, every model loaded in Host, the trainer was free afterwards.
- **Not run:** integration tests (as told), and a whole training of Host with the real trainer.

## Decision needed: size of a rollout
The task said "always 2,048 decisions per learning over the games together". The spec (0014 requirement 18, 0013 requirement 5) and D-20 say games x steps per game, for example 8 x 2,048 = 16,384. With enemies requirement 18 has 8,192. In spec and plan 2,048 decisions per learning appear only as the setting of probes. I followed spec and plan. The other value would be one line in `TrainingRun.PlayStageAsync`, but it would change today's trainings.

## T-9 Contract and trainer
- `contracts/trainer.proto` is new and complete, also `sides` and `learnings_per_phase`; its comments hold all rules.
- `rollout.py` (new) collects for all trainings, `HostGames` and `collect_rollouts` are gone. The advantages are still calculated by the library, actor by actor. A test compares weights and optimizer with the library's `collect_rollouts` bit by bit, for three sizes of games x steps: equal.
- One learner per side (weights, optimizer, input size), one export per side.
- Both sides **at once** already works, because the structure gives it without extra code. **In turns** is refused: `start_training.learnings_per_phase: this trainer cannot let two sides learn in turns yet.`
- `toy_game.py` and `make_model_examples.py` are adapted; `--input-version 2` makes models with the new input.

## T-10 Input version 2
- 7 groups of cells and the six old numbers: 853 numbers at radius 5. Version 1 is unchanged and only for the hero.
- Each actor has its own memory of the actors it has seen (`SeenActors`), apart from `CellMemory`. Freshness is `(10 - own turns since then) / 10`, not below 0. A sighting is dropped when its cell is visible without that actor, and replaced when the actor is seen elsewhere.
- The loader accepts versions 1 and 2. For others: "it needs version N of the input, which does not exist".
- A decision session plays enemies with a model. `SideBrains` still offers enemies only Random and Chaser; the choice in the API is a later task.

## T-11 `ITrainerSession`, for T-12
```csharp
Task<TrainerActions> StartStageAsync(TrainerStage stage, IReadOnlyList<DecidingActor> deciders, CancellationToken cancellationToken);
Task<TrainerActions> StepAsync(TrainerStep gameSteps, CancellationToken cancellationToken);
Task<TrainerModels> FinishStageAsync(TrainerStep gameSteps, CancellationToken cancellationToken);

record TrainerStart(long Seed, int InputVersion, IReadOnlyList<LearningSide> Sides, int LearningsPerPhase = 0);
record LearningSide(ActorSide Side, int InputSize);
record TrainerStage(int Games, int RolloutDecisions, int MinLastDecisions);
record struct TrainerStep(IReadOnlyList<CompletedDecision> Completed, IReadOnlyList<DecidingActor> Deciders);
CompletedDecision(int Game, ActorId ActorId, float Reward, bool Ended);
DecidingActor(int Game, ActorId ActorId, ActorSide Side, ReadOnlyMemory<float> Input);
record TrainerActions(IReadOnlyList<ActorAction> Actions, IReadOnlyDictionary<ActorSide, int> Learnings);
record TrainerModels(IReadOnlyDictionary<ActorSide, byte[]> Onnx, IReadOnlyDictionary<ActorSide, int> Learnings);
```
Rules for the caller:
1. Games count from 0. Only actors of learning sides are reported.
2. Every decision is completed exactly once: when its actor decides again, or when the episode ends.
3. When an episode ends, all pending decisions of its game are completed in the same message, with `Ended`. The turn limit is a real end too.
4. A completed decision without `Ended` must have its actor among the deciders of the same message.
5. Each actor is at most once a decider in a message. Both lists can be empty.
6. The trainer takes in the completed decisions, then a side with at least `RolloutDecisions` learns from all it has, then the actions are chosen. A rollout can be larger than the number. Pending decisions stay pending over the learning.
7. `FinishStageAsync` also needs the deciders: their inputs give the value after the cut. From at least `MinLastDecisions` the side learns once more, fewer are dropped. `2 <= MinLastDecisions <= RolloutDecisions`.
8. A new stage begins without decisions; weights and optimizer stay.
9. Sides come hero first. There is a model and a number of learnings for each learning side, also when it has never learned. `Learnings` counts from the start of the training.
10. Lists and inputs must not change until the call has returned.

The trainer reports a broken rule as a failure with its text. The client refuses an answer with a wrong number of actions, an unknown action, or a missing, second or unknown side in models or learnings. Silence limit, cancel, closed connection and disposal are not changed.

## Deviations and things to know
- `ILastObservationListener` and its hook in `EpisodeRunner` are removed: the new contract has no last inputs, so nothing used them. D-23 says `EpisodeRunner` is not changed for the games; this only takes code away.
- **Same seed, other numbers than before:** one learner object now lives for all stages, so the random sequence after the first weights is not the old one. The first weights are the same, and equal runs stay equal.
- **More memory at the peak.** One measurement each at the largest case (1 game, 60,000 decisions of 2,211 numbers, 2 rollouts): 857 MB before, 1,423 MB now; 68.5 s before, 79.9 s now, which includes one export. The inputs exist as single arrays and in the buffer for a moment.
- Until T-12, `MinLastDecisions` is the whole rollout: without enemies there is never a rest.
- Host and trainer have to be updated together: an old trainer image does not understand the new Host. The image of Compose has to be built again (`docker compose build trainer`); I did not do it.

## Tests
- New: `ml/tests/test_rollout.py`; `ModelInputWithEnemiesTests` (AC-11); models of both sides in one session; episodes with a model of version 2, equal with 1 and 8 threads; two sides over gRPC; answers with wrong sides.
- New fixture `tests/Shared/Fixtures/model-v2-r3.onnx`, made with the script in the image.
- Adapted to the contract: `GrpcTrainerTests`, `TrainingRunTests`, `TestTrainer`, `ScriptedCall`, and `LargerMapsTests`, `TrainedModelTests`, `TrainingOverGrpcTests`, `TrainingStorageTests` of the integration tests.
- One check could not stay as it was: the input **after** the last step is no longer sent. The training test now checks the last input before the end (next to the exit, or last step of the last turn). The observation after a catch is checked directly at `Episode`.

## For the architect: sentences that are now wrong
- `.claude/rules/ml.md` line 11: `collect_rollouts`.
- `.claude/rules/decision.md` line 10 and `docs/adr/0006-training-and-trained-models.md` line 46: "raises its version"; there are two versions side by side now.
- `simulation.md` and `integrations.md` of the rules have nothing wrong about the trainer.

## Open questions
1. Size of a rollout, see above.

## Files changed
- `contracts/trainer.proto`
- `ml/`: `trainer/{rollout (new), learner, training, known_warnings}.py`, `toy_game.py`, `make_model_examples.py`, `tests/{test_rollout (new), test_service, test_stages}.py`; deleted `trainer/games.py`, `tests/test_games.py`
- `src/AiSandBox.Simulation/Contracts/`: new `ModelInputVersion`, `LearningSide`, `CompletedDecision`, `DecidingActor`, `TrainerActions`, `TrainerModels`; changed `ITrainerSession`, `TrainerStart`, `TrainerStage`, `TrainerStep`, `IModelInputs`, `TrainedModelFile`
- `src/AiSandBox.Simulation/Application/`: `EpisodeRunner`, `Trainings/{TrainingGame, TrainingGames, TrainingRun}`; deleted `ILastObservationListener`
- `src/AiSandBox.Decision/`: `Domain/{InputWindow (new), SeenActors (new), ModelInput, TrainedModel, TrainedModelDecisionMaker}`, `Application/{ModelInputs, TrainedModelLoader}`
- `src/AiSandBox.Integrations.AI/`: `Training/GrpcTrainerSession`, `Models/OnnxModelEvaluatorFactory` (comment)
- `tests/`: the files named under Tests, and `ModelInputTests`, `GoRightWithEnemiesTests`, `EnemyEpisodeTests`, `TrainedModelEpisodeTests`, `ModelFiles`, `AiSandBox.Integrations.AI.UnitTests.csproj` (fixture pattern)
