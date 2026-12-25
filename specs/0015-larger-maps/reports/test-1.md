# Test report 1: 0015-larger-maps

Result: every criterion with the method `test` passes, and so does OC-2 (AC-12). No defect in production code. One defect in existing tests, found by the first full run and fixed (below). Open: OC-1 (AC-11), for the Architect.

## Coverage
| Criterion | Method | Tests or check | Result |
|---|---|---|---|
| AC-1 | test | `LargerMapsApiTests` (new: 151 and 101 for series, live run, preset, stage, nothing passed on; 150x100 accepted by each); ready map: `SeriesReadyMapsTests.InvalidStateAsJsonIsRejectedWithItsProblem` (151, 101) and `RecordingsOnAnUnusualMapCanBeReadAndStartedFrom` (now 150x100) | pass |
| AC-2 | test | `GeneratedMapHashesTests` (new, 4,000 maps); reference episodes of 0011 and 0012: `MapGenerationTests`, `EpisodeTests`, `GoRightCasesTests`, `GoRightMapsTests`, `GoRightEpisodeTests` | pass |
| AC-3 | test | `ModelInputCasesTests` (old cases unchanged; new `WindowAtTheRightEdgeOfAWideMapAndItsNumbers` for 100, 101, 150) | pass |
| AC-4 | test | `LargestMapTests` (new, 300 maps, way and shortest path by a search of its own); `LargerMapsTests.GoRightPlaysOnTheLargestMapsAndItsRecordingsHaveEveryPosition` (new, 300 recordings in pages, jump back); `VisionTests.LargestRadiusIsNotTheWholeOfTheWidestMap` (new); 14,998 blocks: `RecordingsOnAnUnusualMapCanBeReadAndStartedFrom`; 15,001 objects: `SeriesMapsApiTests` | pass |
| AC-5 | test | `ProposedStagesTests` (table, turns, all sizes; new `EveryProposalFollowsTheFormulaOfTheSpec`: the formula a second time, all sizes and speeds 1 to 10) | pass |
| AC-6 | test | `TrainingsApiTests`, `TrainingRulesTests`; `LargerMapsApiTests` (new: 11 valid stages, 20,001 in the third stage, combinations of errors, huge numbers; all with trainer and database off) | pass |
| AC-7 | test | `TrainingStagesTests` (new); `LargerMapsTests`: `StagesArePlayedInTheirOrderWithResultsOfTheirOwn`, `TwoStagesBelowTheThresholdEndTheTraining` (new, over gRPC, equal after a restart of Host) | pass |
| AC-8 | test | name: `TrainingRulesTests.NameHasTheLargestStage`; the rest: `LargerMapsTests.TrainingsOfTheVersionBeforeStayAndGoOn` (new) | pass |
| AC-9 | test | `StartTrainingPageTests`, `TrainingFormTests`; new on the page: `ValueAndErrorStayWithTheirRow`, `ProposalRemovesTheErrorOfTheServer`, `EverythingIsLockedDuringARequestAndTheRowsStayAfterAnError`, `DefaultNameFollowsAChangedOrRemovedLargestRow`, `NothingIsProposedForAWrongSpeed` | pass |
| AC-10 | test | `TrainingPageTests.StagesAndTheErrorAreNamedByNumberAndSize`, `TrainingsPageTests.StageIsNamedByNumberAndSize` (new); log lines of Host: `TrainingStagesTests` (new: end, error with and without a text of the trainer, error of the engine, interrupted, before the first stage) | pass |
| AC-11 | one-off | OC-1 | pass (Architect, below) |
| AC-12 | one-off | OC-2 | pass |
| AC-13 | test, trainer | `ml/tests/test_games.py` and `test_stages.py` (new: 1.01 and 1.5 first, in the middle, at the end; exported file; stages with 3 and 8 games after one with 1); in .NET `OnnxModelEvaluatorTests.NumbersOfWideMapsAreThoseOfTheTrainer` (new, 256 inputs, limit 0.0001) | pass |

GoRight reached the exit on all 300 maps of 150x100, with at most 282, 385 and 939 steps for the block shares 0, 20 and 50.

## Where the expected values come from
- **TT-2:** commit `f3b0ef304d97a7b9717eaa6379ea9656fb5b942e`, exported with `git archive` into the scratch folder and built there. The class `GeneratedMapHashesTests` was copied into that export with one change: it writes its lines to a file instead of comparing them. The result is `tests/Shared/Fixtures/generated-map-hashes.txt`: seeds 1 to 1,000, 100x100 and 30x30, block share 20 and 50, SHA-256 over size and ordered objects. The changed code gives the same 4,000 lines.
- **AC-8, schema:** `Fixtures/schema-0013.sql` is `schema-0012.sql` plus the output of `dotnet ef migrations script Vision Training` in the same export.
- **AC-8, same episode:** Host of the same export ran on a database of its own with the failed training and its model (`model-r3.onnx`) inserted by SQL. Two live runs with the model were played over its API: seed 77 on 30x30 (83 steps) and seed 78 on 100x100 (86 steps), 30 turns each. Their actions and results are in `Fixtures/old-model-episodes.txt`. The migrated database gives the same steps.
- **AC-13 in .NET:** `model-r3-wide.onnx` and `.json` were made by `ml/make_model_examples.py` in the image of this branch. Only `ToyGame.new_inputs` was replaced, so that the width number is 1.01 to 1.5 (64 inputs or more with exactly 1.01, and as many with 1.5).

## OC-2 (AC-12)
Trainer of this branch built as `aisandbox-trainer-t0015`, in a container of its own on port 15481; Host on port 15482; PostgreSQL in a container of its own on port 15480, migrated by the runner.

`POST /api/trainings` with `{"seed":15,"stages":[{"width":25,"height":10,"episodes":100},{"width":150,"height":100,"episodes":100,"maxTurns":300}]}`

- I gave 150x100 300 turns from the start instead of the default 2,000, to stay within the time.
- Stage 1 (25x10, 500 turns, 3 games): 100 episodes, 6 won, 92 s. Stage 2 (150x100, 6 games, so more than before): 108 episodes, none won, 70 s.
- State `Completed` after 2 min 43 s, with *threshold not reached* (both stages below 80%).
- Log of Host: `Stage 1 (25x10) of training 1 ended: ...`, `Stage 2 (150x100) of training 1 ended: ...`.
- Live runs with the model on 150x100, seed 9: 300 turns gave `Completed`, 891 steps; 10,000 turns gave `Completed`, 29,688 steps. Both ended at the turn limit, without a failure; their steps were readable.

## Full test run
Commit `fcc4c73` plus these uncommitted files:
- new in `tests/`: `AiSandBox.Host.UnitTests/LargerMapsApiTests.cs`; `AiSandBox.IntegrationTests/LargerMapsTests.cs`, `Fixtures/schema-0013.sql`, `Fixtures/old-model-episodes.txt`; `AiSandBox.Simulation.UnitTests/GeneratedMapHashesTests.cs`, `LargestMapTests.cs`, `TrainingStagesTests.cs`; `Shared/Fixtures/generated-map-hashes.txt`, `model-r3-wide.onnx`, `model-r3-wide.json`
- changed in `tests/`: `ModelInputCasesTests.cs`; `AiSandBox.IntegrationTests.csproj` (copies `Fixtures/*.txt`), `OldSeriesTests.cs`, `SeriesReadyMapsTests.cs`, `SeriesScenario.cs` (settings for a start on an existing database); `ModelFiles.cs`, `OnnxModelEvaluatorTests.cs`; `ProposedStagesTests.cs`, `VisionTests.cs`; `StartTrainingPageTests.cs`, `TrainingPageTests.cs`, `TrainingsPageTests.cs`
- changed in `ml/tests/`: `test_games.py`, `test_stages.py`

Command: `dotnet test --solution AiSandBox.slnx`, no filter. Exit code 0, 7 min 39 s.

| Project | Passed | Failed | Skipped |
|---|---|---|---|
| Simulation.UnitTests | 1274 | 0 | 0 |
| UI.Web.UnitTests | 633 | 0 | 0 |
| Host.UnitTests | 421 | 0 | 0 |
| Integrations.AI.UnitTests | 45 | 0 | 0 |
| Decision.UnitTests | 40 | 0 | 0 |
| Statistics.UnitTests | 15 | 0 | 0 |
| IntegrationTests | 166 | 0 | 0 |
| Total | 2594 | 0 | 0 |

Trainer, in the image of this branch with `ml/tests` mounted: `python -m unittest discover -s tests`, 22 passed, exit code 0.

This was the second full run. The first had 5 failures, all from the defect below.

## Open findings from earlier rounds
None.

## New defects
1. **minor, in a test, fixed.** `OldSeriesTests` (5 cases) expected the number of applied migrations of before this feature. Steps: run the class on `fcc4c73`. Expected 2, 1, 5, 4, 3; actual one more each, because of `TrainingStageSize`. The implementer had corrected the same number only in `MigrationRunnerTests` and had not run this class. I raised the five numbers by one; the class passes, and nothing else in it was changed.

## Environment problems
None.

## Manual checks for the user
None in the plan.

## For the Architect
OC-1 (AC-11): not touched. My Hosts, containers, volume, databases and image are removed.

## One-off check of the Architect

OC-1 (AC-11): **pass**. Host of the commit `fcc4c73` in Release, with a throwaway database in a container of its own (removed). Series with the brain Random on 150x100, 20% blocks, radius 5, seed 7, all three episodes recorded; watched episode 1 (2,679 steps).

- Browser: the built-in browser was hidden during the run and painted no frames, so its time would not count. The check ran in headless Edge over the DevTools protocol, 1700 x 950, about 238 frames per second. Processor load before the start: 6.7% on average over one minute.
- Whole map: from (24, 205) to (1101, 926) of 1700 x 950 px, the page has no scrolling, a cell is 6.918 x 6.918 px. The screenshots at step 0 and step 300 show all four corners.
- Time, 5 steps per second, no pause, radius 5: from the click on *Play* until step 300 was painted 60.0 seconds (limit 63). All 300 steps were shown one after another; time between two steps 200 ms in the middle, 210 ms at most.

Also looked at in the built-in browser: *New training* opens with 30x30, *Propose stages* for 150x100 gives the four stages of the spec.
