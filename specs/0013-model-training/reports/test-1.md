# Test round 1: 0013-model-training

Result: every `test` criterion passes. One minor defect in a text of the UI (D-1), no blocker, no major. The last full run is green: 2,190 unit tests and 156 integration tests.

All numbers are from 2026-12-25. After the first version of this report three integration classes were made shorter (see "Shorter trainings in the tests"); the integration run is from after that, 11:19 to 11:29.

## Coverage
New tests are marked with *. "gRPC" is the new integration class `TrainingOverGrpcTests`: whole trainings with the real API, database, games, gRPC client and ONNX runtime; only the trainer is scripted.

| AC | Method | Tests or check | Result |
|---|---|---|---|
| AC-1 | test | `TrainingsApiTests`: `StartRejectsABodyThatIsNotValid` (*35, speed 11 and reward 0.09 added), `EveryLimitIsAccepted`*, `OmittedSettingsGetTheirDefaults`, `DefaultStagesAreValidWithEverySpeedAndMap`; `TrainingRulesTests`: `SettingOutsideItsLimitsIsRefused`, `LimitsAreAccepted`, `OmittedSettingsGetTheDefaults` | pass |
| AC-2 | test | `TrainingRulesTests.RolloutHasTheSizeOfItsLongestEpisode` | pass |
| AC-3 | test | `TrainingRulesTests`: `EpisodeWithTheExitGetsItsRewardWithoutTheUsedSteps`, `EpisodeWithoutTheExitSumsUpToThePenalty` | pass |
| AC-4 | test | `ModelInputTests` (Decision); `ModelInputCasesTests`* with the real field of view: `FirstInputHasWhatTheSignsOfTheMapSay` (maps of `vision-cases.md`, all numbers), `HiddenCellsKeepWhatWasSeenWithRadius5`, `...WithRadius1`, `CellsThatWereNeverVisibleChangeNothing` (radius 1, 2, 5); gRPC `ModelGetsTheSameInputInATrainingAndInALiveRun`* | pass |
| AC-5 | test | `ModelInputTests.EpisodesKnowNothingOfEachOther`; `TrainingRunTests.EveryMessageHasTheStepOfEveryGameInTheirOrder` | pass |
| AC-6 | test | `TrainingRunTests.EveryMessageHasTheStepOfEveryGameInTheirOrder`; `GrpcTrainerTests.TrainingGoesThroughOneCallThatHostCloses` | pass |
| AC-7 | test | `TrainingRunTests.SameSeedGivesTheSameMessages`; `TrainingRulesTests.TrainingHasOtherEpisodeSeedsThanASeries` | pass |
| AC-8 | test | `TrainingRulesTests`: `TwoStagesOneAfterAnotherBelowTheThresholdEndTheTraining`, `ShareIsNotRoundedForTheThreshold`, `OnlyTheLastThousandEpisodesDecide` | pass |
| AC-9 | test | `TrainingQueueTests`: `SeriesAndTrainingsRunOneAfterAnotherInTheOrderOfTheirStart`, `InterruptedSeriesHoldsTrainingsUntilStopAll`, `InterruptedSeriesHoldsTrainingsUntilItsOwnEnd`* (stop, cancel, resume; a stopped one resumed gets a place behind C), `StopAllLeavesTheRunningTrainingAlone`, `ManyStartsAtTheSameTimeGetEveryPlaceOnce`, `ManyStartsAtTheSameTimeRunOneAfterAnotherInTheirOrder`* | pass |
| AC-10 | test | `TrainingRunTests`: `CancelEndsTheExchangeAndDeletesEverything`, `CancelDuringTheSaveOfAStageWaitsForItAndThenDeletes`; gRPC `CancelledTrainingLeavesNothingAndTheNextOneRuns`* (all four states) | pass |
| AC-11 | test | `TrainedModelTests`: `ModelPlaysUntilItIsDeletedAndLeavesItsName`, `EndedSeriesAreReadAsBeforeAfterTheDeletion`* (`Queued` is 409; `Completed` and `Failed` series, figures and recordings are unchanged; a live run plays through the deletion), `DeletionWaitsForWhatIsAboutToUseTheModel`, `StartAndPresetWaitForTheDeletion`; `TrainingQueueTests.ModelInUseIsNotDeleted`; `ModelInPlayTests`. An `Interrupted` series was not tried on its own: the rule is "not `Completed` or `Failed`" for all states | pass |
| AC-12 | test | gRPC `FailureInTheSecondStageKeepsTheModelOfTheFirst`* (text, broken, silent, wrong model), `TrainingWithoutATrainerHasNoModel`*; `TrainingRunTests`: `FailureKeepsTheStageBeforeAndTheQueueGoesOn` (also the engine), `TrainerIsWaitedForUpToOneMinute` | pass |
| AC-13 | test | `SeriesRestartTests.LossOfTheDatabaseFailsTheTrainingAndTheNextOneRuns`* (container stopped, with and without a finished stage); `TrainingRunTests`: `ShutdownLeavesATrainingThatTheNextStartMakesFailed`, `SaveThatIsReportedAsLostCounts`, `DeletionThatIsReportedAsLostHasHappened`; `TrainingStorageTests.FailureAndRestartKeepTheModelOfTheFirstStage` | pass |
| AC-14 | test | gRPC `FiguresAreThoseOfTheMessagesAlsoAfterARestart`* (calculated a second time from the messages, more than 1,000 episodes, won and lost); without a won one: `TrainingRunTests.ProgressIsSavedAfterEveryRolloutAndTheModelWithTheResult` | pass |
| AC-15 | test | `TrainingQueueTests.NamesAreUniqueIgnoringCase`; `TrainingStorageTests.StartsAtTheSameTimeShareKeysNamesAndTheQueue`; `TrainedModelTests.ModelPlaysUntilItIsDeletedAndLeavesItsName` | pass |
| AC-16 | test | `OnnxModelEvaluatorTests.NumbersAreThoseOfTheTrainer`; `ActionDrawTests.EveryBorderDividesTwoActions` | pass |
| AC-17 | test | gRPC `ModelPlaysTheSameEpisodesAgainAndAgainWithoutTheTrainer`* (live run twice; series with 1, 8, 1, 8 threads; figures; *same conditions* true and false; trainer off); preset: `TrainedModelTests`, `ModelChoiceTests` | pass |
| AC-18 | test | `ModelInPlayTests`: `RadiusComesFromTheModelAndAnotherOneIsRefused`, `ModelThatCannotBeChosenIsRefused`, `ModelThatCannotBeLoadedFailsTheSeriesAndTheQueueGoesOn`, `ResumeWithADamagedModelFailsAndKeepsTheResults`, `DamagedModelFailsTheLiveRun`; `TrainedModelTests.DamagedModelFailsTheSeriesAndTheLiveRun`; `TrainingsApiTests.LiveRunWithAModelNeedsTheDatabase`; gRPC tests* (running and failed trainings as a choice) | pass |
| AC-19 | test | gRPC `RequestKeyFindsItsTrainingWhateverTheTrainerDoes`*; `TrainingQueueTests.RepeatedStartGetsItsTrainingAlsoWithoutTheTrainer` | pass |
| AC-20 | test | `StartTrainingPageTests` (also `LeavingAsksWhileTheStartIsNotConfirmed`*), `TrainingFormTests` | pass |
| AC-21 | test | `TrainingPageTests` (also `CancelWithoutAnAnswerShowsWhatIsThere`*, `WhatTheTrainerReportedIsShown`*), `TrainingsPageTests`, `ModelChoiceTests` (also `DuplicateAndNewPresetKeepTheModel`*), `SeriesFiguresPageTests.DeletedModelIsNamedInTheListAndInTheComparison`*, `RecordingsPageTests.RecordingsOfADeletedModelHaveItsLastName`*, `MainLayoutTests.TrainingIsInTheMenuBetweenSeriesAndStatistics`* | pass, see D-1 |
| AC-25 | one-off, OC-2 | Build without the incremental cache: 0 warnings, 0 errors. `pwsh -NoProfile -File engineering/check-references.ps1`: exit 0. `dotnet ef migrations has-pending-model-changes` for both contexts: no changes, exit 0. Migration (TT-6): `MigrationRunnerTests` (empty database), `OldSeriesTests.SeriesAndPresetsBeforeTheTrainingsStayAndGoOn`* with the new fixture `schema-0012.sql` | pass |
| AC-27, AC-28 | test, trainer | `docker compose run --rm trainer python -m unittest discover -s tests`: 19 tests, OK, 38 s, exit 0 (2026-12-24) | pass |
| AC-22, AC-23, AC-24, AC-29 | one-off | OC-1, OC-3, OC-4, OC-5 | for the Architect |
| AC-26 | manual | See below | for the user |

**Repeated:** `TrainingQueueTests` 8 times (5 on 2026-12-24, 3 on 2026-12-25) and `TrainingOverGrpcTests` three times, always green. Each integration class I changed was also green alone.

## Full test run
Unit projects: the test files that are now in commit c208fbf. Integration tests: c208fbf plus the changes of `SeriesRestartTests`, `TrainingStorageTests` and `TrainingOverGrpcTests`, which are not committed and which no unit project uses. For both: `dotnet build AiSandBox.slnx --no-incremental` (0 warnings, 0 errors), then for each project `dotnet test --no-build --project tests/<project>`, no filter. The unit projects ran at the same time, the integration tests alone.

| Project | Passed | Failed | Skipped | Exit code | Date |
|---|---|---|---|---|---|
| Decision.UnitTests | 40 | 0 | 0 | 0 | 2026-12-25 |
| Host.UnitTests | 385 | 0 | 0 | 0 | 2026-12-25 |
| Integrations.AI.UnitTests | 31 | 0 | 0 | 0 | 2026-12-25 |
| Simulation.UnitTests | 1218 | 0 | 0 | 0 | 2026-12-25 |
| Statistics.UnitTests | 15 | 0 | 0 | 0 | 2026-12-25 |
| UI.Web.UnitTests | 501 | 0 | 0 | 0 | 2026-12-25 |
| IntegrationTests | 156 | 0 | 0 | 0 | 2026-12-25 |

Both were also green on 2026-12-24, before the last changes.

New files: `tests/Shared/ScriptedModel.cs`, `tests/AiSandBox.Host.UnitTests/ModelInputCasesTests.cs`, `tests/AiSandBox.IntegrationTests/TrainingOverGrpcTests.cs`, `tests/AiSandBox.IntegrationTests/Fixtures/schema-0012.sql`.

Changed files: both `.csproj` of Host.UnitTests and IntegrationTests (links to shared files), `TrainingsApiTests`, `TrainingQueueTests`, `OldSeriesTests`, `SeriesRestartTests`, `TrainedModelTests`, `TrainingStorageTests`, and in UI.Web.UnitTests `ModelChoiceTests`, `RecordingsPageTests`, `SeriesFiguresPageTests`, `StartTrainingPageTests`, `TrainingPageTests`, `MainLayoutTests`.

`dotnet format whitespace --verify-no-changes` finds nothing in the three classes changed last. I corrected line 178 of `TrainingOverGrpcTests.cs` and a second place of the same kind.

## Open findings from earlier rounds
None, this is the first round.

## New defects
### D-1, minor, production code: "Completed early" also when all stages were played
- Criterion: AC-21 with requirements 3 and 20 (the reason *threshold not reached* also applies when the second stage below the threshold is the last one of all).
- Steps: let the last two stages of a training stay below the threshold, for example a largest map of 20 with a threshold of 100, and open its page.
- Expected: the reason *threshold not reached*, without the claim that the training ended early.
- Actual: "Completed early, threshold not reached: two stages one after another have found fewer than 100% of the exits.", although no stage is left. The API answer is right (`Completed`, `thresholdNotReached` true, both stages `NotReached`; seen in the gRPC test). The text comes from `TrainingTexts.GetSummary`, which does not look for waiting stages. I read this in the code and did not see it in a browser.

## Environment problems
- Docker did not answer in the morning of 2026-12-25; since it is back the integration tests were repeated. The Python tests were not, nothing of the trainer has changed.
- No command was denied.

## Shorter trainings in the tests
Before, an episode had one turn, so one stage needed 16,384 maps. Now the actor only stays and an episode has 150 turns with speed 1, so it always has exactly 150 steps. By hand: 2,048 steps per game / 150 = 13 whole episodes, x 8 games = 104, more than the 100 of the settings, so a stage is still one rollout. The unfinished 14th episodes are dropped. In `SeriesRestartTests` the second training has one stage.

| Test | Time before | Time now | What fails when the behavior breaks |
|---|---|---|---|
| `LossOfTheDatabaseFailsTheTrainingAndTheNextOneRuns (1)` | 44.8 s | 5.2 s | The training that lost the database stays `Running` or gets another reason; it has a model without a finished stage; the next one does not run to its end with 104 episodes |
| the same `(2)` | 68.9 s | 4.5 s | As above; also when the result of the finished stage (`NotReached`, 104 episodes) is lost or the model cannot be chosen |
| `TrainingStorageTests.TrainingIsSavedFromItsStartToItsDeletion` | 22.1 s | in the class: 7.6 s | A setting, the name, the size of the rollout, the counts (104, no found exit, no average) or the model of the last stage is not saved or read right; the deletion leaves a row |
| `TrainingStorageTests.StartsAtTheSameTimeShareKeysNamesAndTheQueue` | 61.3 s | | A key or a name gives two trainings; the places or the holder of the queue are wrong; the series behind them does not run |
| `TrainingStorageTests.FailureAndRestartKeepTheModelOfTheFirstStage` | 26.5 s | | Reason, stage or text of a failure are wrong, or the model of the first stage is not in the list |

"Before" is the busy run of 2026-12-24.

**Do they find errors?** Seven errors were planted one at a time in a copy outside the repository, and these five cases were run:

| Planted error | Failed cases |
|---|---|
| The recovery skips trainings | loss (1) and (2), failure and restart |
| The recovery saves another reason | loss (1) and (2), failure and restart |
| One episode too many is saved | loss (1) and (2), start to deletion |
| A failed training has no usable model in its answer | loss (2) |
| A failed training is not in the list of models | failure and restart |
| The one that holds the queue is not counted | starts at the same time |
| `Training.ModelRadius` without failed trainings | none: only the starts of series and presets use it, and these cases start none with a model. `ModelInPlayTests.ModelOfAFailedTrainingCanBeChosen` is the test for it; I did not run it against this error |

Not planted: errors of the request key, the unique name and the deletion.

These tests no longer save a stage with more than 1,000 episodes. `TrainingOverGrpcTests.FiguresAreThoseOfTheMessagesAlsoAfterARestart` does this with the real database.

## Time of the integration tests
The full run took 10 min 26 s with nothing else of the Architect running, against 19 min 10 s on 2026-12-24. This is still more than the 7 to 8 minutes of the task. No test with a wait came near its limit of 60 s; the longest one took 13 s in all.

| Class | Tests | Time | Avoidable without weakening a test |
|---|---|---|---|
| `GoRightLongWayTests` | 1 | 100 s | Not by the test: it is calculation, every step searches 10,000 cells (spec 0012). It needs no database and waits for nothing |
| `SeriesCommandTests` | 21 | 67 s | Partly: every test migrates a database of its own in a new process |
| `SeriesRecordingsTests` | 9 | 49 s | The same |
| `SeriesRestartTests` | 8 | 38 s | Little: it stops and starts the database. It was 150 s |
| `TrainingOverGrpcTests` (new) | 10 | 34 s | Little: more than 1,000 episodes in a rollout are part of AC-14 |
| `TrainingStorageTests` | 3 | 8 s | Done. It was 110 s |

Copying one migrated database (`CREATE DATABASE ... TEMPLATE`) instead of running the migration for every test would help nearly all classes. I did not measure how much, and it was not wanted in this step.

## Not covered, and why
- The real trainer together with Host: OC-1, OC-3 and OC-5 of the Architect.
- `SeriesRestartTests` once failed as a whole at its start for the implementer. It did not happen again in my runs, so the cause is still unknown. One possible cause, not proven: `PostgresServer.GetFreePort` releases the port before Docker takes it.
- Known limit named by the implementer, not a defect: found exits are shown with one decimal, so "80.0%" can stand beside "not reached". The spec wants the share not rounded for the decision.
- Also named by the implementer: after the page is opened again, *Save* of a live run whose model is deleted stays disabled, also when it was saved before. The API answers with the existing series, as requirement 11 says, and the spec also wants *Save* disabled.

## Manual checks for the user
AC-26:
1. `docker compose up -d --wait`, start Host.
2. Menu *Training*, *New training*, *Start*.
3. Watch the page of the training.

Expected: it is obvious which map the model is learning on, how far it is and how well it does.

## One-off checks of the Architect

### OC-1 (AC-24): pass
- `docker compose build trainer`, `docker compose up -d --wait`: both containers healthy.
- `docker port aisandbox-trainer`: `50051/tcp -> 127.0.0.1:15451`. A connection to the addresses of Ethernet, Wi-Fi and the WSL adapter fails, one to 127.0.0.1 works.
- `pip freeze` in the image: 22 packages, exactly those of `ml/requirements.txt`, none missing, none more.

### OC-3 (AC-23): pass
A copy of Host (Debug, outside the repository) with the real container and the Compose database after the migration `Training`.

| Step | Observed |
|---|---|
| `docker compose stop trainer` during training 1, training 2 waits | 1 is `Failed` (`TrainerFailed`, stage 1, 43 episodes, TraceId) at once; a start while it is off: 503 `TrainerNotAvailable`; after `up -d --wait` 2 is `Completed` |
| Host killed during training 5, training 6 waits, Host started again | 5 is `Failed` (`Interrupted`, 44 episodes), 6 is `Completed` in the same container (same id and start time) |
| Cancel right after the first saved rollout, while the trainer learns, the next one waits | 204 after 0.12 s, then 404; the next one plays 3.3 s after the cancel, in the same container |

### Browser: pass
- *New training*: 30x30 has three rows, calculated values follow (10x10: 600 steps, -0.00167, 2,048 steps, 8 games).
- Page of a running, waiting, failed and completed training; list with the waiting lines; the row of the current map stands out; mark below the threshold.
- *Rename* to a taken name (other case): error under the field. *Cancel* with a preset that uses the model: the message names it, the training stays.
- Run with a model: chosen, radius locked, plays; after the deletion of its training the name has *(deleted)* and *Save* is disabled with the reason.
- Executions: `Waiting for training ui running`, `2 before it in the queue`; the dialog of *Stop all* says that trainings go on.
- Series with a model, 500 episodes, seed 7, 8 threads and 1 thread: 149 won each.

Not part of this feature: a Host from `dotnet publish -c Debug` answers `/` and the client routes with 404, because the endpoints of the published static files have no `index.html`. The normal build has them. The project files concerned were not changed here.

### OC-4 (AC-29), 2026-12-25: reported, no limit
- Release build of Host, real container. One stage of 10x10 with 10,000 turns, speed 2, radius 10: one game, 20,000 steps per episode, 60,000 steps per rollout, input of 2,211 numbers. The plan names a stage of 100x100, but a training needs a stage for every size up to its largest map; the size of the rollout and the load of the trainer do not depend on the map.
- Played in 99.0 s, **learned in 8.5 s**. Memory of the container: 195 MiB before, **peak 810 MiB** (438 readings of `docker stats`), 310 MiB afterwards.

### OC-5 (AC-22), 2026-12-25: pass
- Load of the processor in the minute before: 11.2% (the rule is below 10%; these figures have no limit, so they are marked and not repeated).
- Training with all defaults, started from the form in the browser: `Completed` after 11 min 4 s, threshold reached in all stages. The page showed the end by itself (the hidden browser pane polls less often).

| Stage | Episodes | Found exits | Average steps of won episodes | Time |
|---|---|---|---|---|
| 10x10 | 10,845 | 99.9% | 13.9 | 2 min 6 s |
| 20x20 | 10,403 | 99.9% | 28.5 | 3 min 31 s |
| 30x30 | 10,079 | 100.0% | 44.2 | 5 min 26 s |

- A live run (30x30, GoRight) during the training: 54 steps, finished 97 ms after its start was sent.
- Afterwards the model was chosen in a live run (exit after 10 steps) and in series. Series of 1,000 episodes, seed 20261225, turns 200, 400 and 600, for information:

| Map | Model | Random | GoRight |
|---|---|---|---|
| 10x10 | 1,000 won | 647 | 1,000 |
| 20x20 | 1,000 won | 316 | 1,000 |
| 30x30 | 1,000 won | 175 | 1,000 |
