# Test report 1: 0014-enemies

## Pass (a)

Result: no defect found in production code; every criterion of part (a) with the method `test` passes. The plain full run `dotnet test --solution AiSandBox.slnx` was red twice, each time with 3 timeouts in `Simulation.UnitTests`; the same run with the projects one after another is green (2,776 tests, exit code 0). The timeouts exist on the base commit too (T-1 below). Whether the green run counts as the required one is for the Architect to decide.

Scope: TT-1 to TT-5 and OC-3. Trainings with enemies, enemy models and input version 2 are not tested here.

### Coverage
Tests marked * are new or extended in this round; the others are those of the implementers, which I read against the spec.

| Criterion | Method | Tests or check | Result |
|---|---|---|---|
| AC-1 | test | `EpisodesWithoutEnemiesTests`* (maps, steps and results of the seeds 1 to 1,000 against base commit `45d8f51`; 0, 1, 3, 50 enemies), `EnemyPlacingTests`, `GeneratedMapHashesTests`, the reference episodes of 0011 and 0012 | pass |
| AC-2 | test | `EnemyMapsAndSightTests.PlacesOfTheEnemiesAreRightOnEverySize`* (2x1 to 150x100, shares 0/20/50, distances 1/5/100, union-find of its own), `EnemyPlacingTests` | pass |
| AC-3 | test | `EnemiesApiTests` (outside the limits; ready map with a number, also 0; `EveryLimitIsAccepted`*, `LongestEpisodeCountsTheStepsOfAllActors`*), `EnemiesTests.PresetAndSavedLiveRunKeepBothSides`* (limits of a preset), `EpisodeSetupTests`, `LiveRunsApiTests`, `SeriesApiTests` (Chaser for the hero) | pass; open: trainings, stage width, models of the wrong side |
| AC-4 | test | `EnemyEpisodeTests.HeroMakesAllItsStepsThenEveryEnemyAllOfItsOwn` | pass |
| AC-5 | test | `EnemyEpisodeTests` (4 kinds of *blocked*, caught both ways and in the middle of a turn, exit next to an enemy) | pass |
| AC-6 | test | `EnemyEpisodeTests.ResultCountsTheStepsOfTheHeroAndAllSteps`, `EnemyMapsAndSightTests.NumbersAndChangesOfTheStepsGiveEveryState`*, `EnemiesTests.EveryOutcomeIsSavedCountedFilteredAndViewed`*, `EnemiesApiTests`, `EnemyPagesTests` | pass |
| AC-7 | test | `EnemyMapsAndSightTests.EnemiesSeeAndAreSeenAsInThePictures`*, `EnemyEpisodeTests` (own sight only, late read) | pass |
| AC-8 | test | `ChaserTests` (maps by hand), `BrainsByTheSpecTests`* (the rules written a second time from the spec, 3,000 seeds per pair of brains) | pass |
| AC-9 | test | `GoRightCasesTests` (the 26 cases), `GoRightWithEnemiesTests`, `BrainsByTheSpecTests`* | pass |
| AC-10 | test | `EnemyBrainsTests`, `ChaserTests.EveryEnemyHasItsOwnMemory`, `TrainedModelEpisodeTests.EpisodesAgainstEnemiesAreTheSameAgainAlsoInParallel`* | pass; open: enemies with a model |
| AC-12 | test | only: a model of version 1 plays the hero against enemies (`TrainedModelEpisodeTests`*, `GoRightWithEnemiesTests.InputOfVersion1IsTheSameWithAndWithoutEnemies`) | this part passes; the rest is open |
| AC-18 | test | `EnemiesTests`* (outcomes, figures, filter, recording and series from a step, through the database), `EnemySeriesTests`, `SavedFormatTests`, `RecordingFormatTests`, `RecordingFilterTests`*, `EpisodeSetupTests` (corridor, walled in, 51 enemies, two in one cell), `CompareSeriesTests` (`EverySettingOfTheEnemiesIsACondition`*) | pass; open: two models of the enemies |
| AC-19 | test | `EnemiesMigrationTests`* (0015 to `Enemies`), `EnemiesTests.ResumedSeriesPlaysAsIfItHadNeverStopped`*, `OldSeriesTests`, `LargerMapsTests` (older versions) | pass; open: migration of the trainings |
| AC-20 | test | `EnemyPagesTests`, `EnemyViewTests`, `MapViewTests`*, `TrailTests`, `HeroJournalTests`*, `JournalTextsTests` | pass; in the browser: for the Architect (OC-4) |
| AC-21 | test | `EnemyFieldsTests`, `ModelChoiceTests.ModelOfTheHeroLocksOnlyItsOwnRadius`*, `EnemiesTests.PresetAndSavedLiveRunKeepBothSides`* | pass; open: New training, lists of opponents |
| AC-22 | one-off | OC-1 | for the Architect |
| AC-24 | one-off | OC-3, below | pass for part (a) |
| AC-25 | manual | below | for the user |

AC-11, AC-13 to AC-17, AC-23 and AC-26 belong wholly to later passes.

### One-off checks
**OC-3**, on the final tests: `dotnet build AiSandBox.slnx --no-incremental`: 0 warnings, 0 errors. `pwsh -NoProfile -File engineering/check-references.ps1`: exit code 0. `dotnet ef migrations has-pending-model-changes --project src/AiSandBox.Migrations` for `SimulationDbContext` and `StatisticsDbContext`: no changes.

**Migration `Enemies` on data**, in a PostgreSQL 18 container of my own (removed): schema of 0015 with series on generated and ready maps, presets, results, recordings, ready maps, a training and a model.
- `Up`, `Down`, `Up`: the old columns of all rows in the 8 tables are the same after each step. The schema after `Down` is that of before, and after the second `Up` that of the first.
- Old rows have the values of the spec; no default is left on a column (`EnemiesMigrationTests`).
- `Down` with enemies in the rows works, but loses them, as removing the columns must: after `Up` the series has 0 enemies, and a *caught* result stays *caught* without the enemy that caught.

### Where the expected values come from
- `Shared/Fixtures/episodes-before-enemies.txt`: written by the code of `45d8f51`, exported with `git archive` into the scratch folder; no branch was switched.
- `Fixtures/schema-0015.sql`: `schema-0013.sql` plus the output of `dotnet ef migrations script Training TrainingStageSize` in the same export.
- Not reported as defects, by the readings of the Architect: the Chaser keeps the remembered place while it sees a hero without a way; in the retreat of GoRight the ways of enemies also go through the exit.

### Changed values in existing tests
By me:
| Test | Change | Reason |
|---|---|---|
| `SeriesReadyMapsTests.SavedReadyMapOfVersion1RunsAndADamagedOneFailsOnlyItsSeries` | 2 to 3 | This is **not a number of episodes** but the `format_version` written into `ready_maps`. The test needs a version that does not exist; 2 exists since this feature. The number of episodes is unchanged |
| `SeriesRequestKeyTests.CommitThatComesLateIsFoundAndIsNoLossOfTheDatabase` | 5 new columns in its raw `INSERT` | They are `NOT NULL` without a default. The assertions are unchanged |
| `ExploredCellsTests.ReadersOfALiveRunThatGoesOnGetTheUnionOfTheirStep` | the 4 readers get threads of their own | T-1. The assertions are unchanged |

By the implementers, looked through in the diff to `45d8f51`:
- unknown format versions 3 to 4 (recordings) and 2 to 3 (ready maps); saved recordings have version 3;
- one more migration in the counts of `MigrationRunnerTests`, `OldSeriesTests` and `LargerMapsTests`;
- new fields in answers, log messages, records and SQL.

All follow from requirements 7, 22, 23 and 28. One is slightly looser: `SeriesFiguresTests` and `SeriesResultsTests` now pick the loss *turn limit* instead of asserting that it is the only one. `CompareSeriesTests.CaughtIsAWayToLose` checks the whole list.

### Full test run
Commit `4880a88` plus uncommitted changes in `EnemiesTests.cs`, `ExploredCellsTests.cs`, `RecordingFilterTests.cs`, `CompareSeriesTests.cs`. No filter in any run.

| Run | Command | Result |
|---|---|---|
| 1 | `dotnet test --solution AiSandBox.slnx`, before the change of `ExploredCellsTests` | exit code 2; 2,773 passed, 3 failed, all `ReadersOfALiveRunThatGoesOnGetTheUnionOfTheirStep` |
| 2 | the same, final tests | exit code 2; 2,773 passed, 3 failed: `EndAndStartAtTheSameTimeLeaveNothingOfIt`, `SeriesRunsToCompletedWithEveryResultOnce (1)`, `StartsAtTheSameTimeCreateOne` |
| 3 | the same with `--max-parallel-test-modules 1`, final tests | **exit code 0**, 14 min 5 s |

| Project (run 3) | Passed | Failed | Skipped |
|---|---|---|---|
| Simulation.UnitTests | 1347 | 0 | 0 |
| UI.Web.UnitTests | 672 | 0 | 0 |
| Host.UnitTests | 450 | 0 | 0 |
| Decision.UnitTests | 69 | 0 | 0 |
| Integrations.AI.UnitTests | 47 | 0 | 0 |
| Statistics.UnitTests | 19 | 0 | 0 |
| IntegrationTests | 172 | 0 | 0 |
| Total | 2776 | 0 | 0 |

### Open findings from earlier rounds
None.

### New defects
**T-1, minor, in tests, not in production code and not from this feature: tests of `Simulation.UnitTests` run into their limit of 30 s when the test projects run at once.**
- Steps: `dotnet test --solution AiSandBox.slnx`, or start the six unit test projects at the same time.
- Expected: green. Actual: sometimes 3 or 4 timeouts, not always the same tests.
- Alone, `Simulation.UnitTests` was green 3 of 3 times. With all six unit test projects at once and the old `ExploredCellsTests`, 2 of 4 rounds were red here and 1 of 3 on the base commit, where that test is the same.
- Likely cause, not proven: these tests block or keep busy threads of the pool while they wait for work that needs one too. In `ExploredCellsTests` I gave the readers threads of their own; after that this test was green in 3 rounds under load and in runs 2 and 3. The other three tests are unchanged, so the problem as a whole is **not** fixed.
- Load: my new tests make `Host.UnitTests` about 35 s longer (about 1:26 on the base commit, 2:00 to 2:15 now), which may make it more frequent. During runs 2 and 3 another program of the user also took part of the processor (all together about 18% when I looked after run 2); it was not running during run 1.
- Until it is fixed: use `--max-parallel-test-modules 1` for the full run.

### Environment problems
None that blocks a criterion.

### For the Architect
- OC-1 (AC-22) and OC-4 (AC-20 and the pages of part (a) in a real browser).
- Decide on T-1: accept run 3, or have the remaining tests repaired first.

### Manual checks for the user
| Criterion | Steps | Expected |
|---|---|---|
| AC-25 | Run with 3 enemies, start, watch the episode, switch both areas off and on | The two areas, their overlap and the actors can be told apart; it is clear whether the hero is seen |

## OC-4, part (a) (Architect, 2026-12-26)
Host in Release from a clone of `01aa885` with a throwaway PostgreSQL, headless Edge 1700 x 950. Result: **pass**, no errors in the console of the browser, two minor defects.

| Looked at | Seen |
|---|---|
| *Run*, form | with 0 enemies two lines; with 3 the line *Enemies* with distance, speed, radius and brain, in line with its title |
| *Run*, GoRight and Random against 3 Chasers, 20 x 14 | the red area under the blue one, the mix and the grey can be told apart; enemies are red squares with numbers; blocks stay readable in all tints |
| End of a lost episode | *Caught by enemy 2 after 13 turns, 39 steps of the hero, 111 of all actors*; the square of the enemy is seen behind the hero |
| Jump into the middle of a turn, one step back | position, areas, *Seen by an enemy* and trail are those of the shown step |
| Journal, *Only the hero* | only the steps of the hero with their own numbers, also while a step of an enemy is shown |
| *Show enemy vision* off | only the red area goes |
| *Start series* | one line per row at 1700 px, the line *Enemies* below it; 50 enemies with 10,000 turns: *At most 970* at *Turns* |
| Recording of 150 x 100 with 50 enemies, 29,109 steps | a jump to step 20,000 works; enemies and areas are readable |
| Executions, statistics | *GoRight against 3 x Chaser*; 200 episodes, 31.5% won; the note on the steps of the hero |

- **TD-2, minor:** no space before *Seen by an enemy* (`column-gap-4` is no class of MudBlazor).
- **TD-3, minor:** at 1700 px *Show explored* goes to a second line, so the map is one line lower than without enemies.

## OC-1, AC-22 (Architect, 2026-12-26)
Quiet computer, Host in Release, throwaway PostgreSQL; recording 150 x 100 with 50 enemies, 29,109 steps. After one warm-up 10 times the last 100 steps, each time after another recording was read: 89 to **171 ms**, 1.46 MB per answer (limit 1 second). **Pass.**

For information, playing 300 steps at 5 per second in headless Edge: without enemies 60.0 s (as in 0015), with 50 enemies 64.1 s; the player stops for up to 1.7 s when it reads the next page (TD-4, minor).

## Pass (b)

Result: **no defect found in production code**. Every criterion of part (b) with the method `test` passes, as far as it does not need the joint modes. The plain full run `dotnet test --solution AiSandBox.slnx` is green three times in a row, so TD-1 (T-1 of pass (a)) is repaired.

Scope: TT-6, TT-7, TT-8, OC-3 for part (b), TD-1. Product code of commit `6cb9ceb` (`96dd6e3` changes only `state.md`). Nothing is committed; no production code was changed.

### Coverage
\* new or extended in this pass; the others are those of the implementers, which I read against the spec.

| Criterion | Method | Tests or check | Result |
|---|---|---|---|
| AC-3, trainings | test | `EnemyTrainingRulesTests`, `EnemyTrainingStagesTests`\* (every limit accepted, 48 and 50 enemies with 1,000 turns, distance and width), `TrainingsApiTests`, `ModelsOfBothSidesTests.ModelOfTheOtherSideOrWithAnotherRadiusIsRefusedEverywhere`\* | pass |
| AC-10, enemies with a model | test | `TrainedModelEpisodeTests.EpisodesWithAModelOfTheEnemiesAreTheSameAgainAlsoInParallel`\* (hero random, GoRight and with a model; twice and with 8 threads), `TrainedModelTests.ModelsOfBothSidesPlayInOneSession` (own memory) | pass |
| AC-11 | test | `ModelInputWithEnemiesTests` (numbers by hand), `TrainingBySpecTests`\* (every input of 4 trainings against a second program), `TrainingOverGrpcTests.ModelOfTheEnemiesGetsTheSameInputInATrainingAndInALiveRun`\*, `OnnxModelEvaluatorTests` (examples of version 1 unchanged) | pass |
| AC-12 | test | `OnnxModelEvaluatorTests.NumbersAreThoseOfTheTrainer`\* (now also version 2, 256 examples of the real trainer: 9 numbers and best action), `ModelsOfBothSidesTests`\*, `TrainedModelEpisodeTests`, `TrainingSidesMigrationTests`\* (mark *does not see enemies*) | pass |
| AC-13 | test | `EnemyTrainingRulesTests` (sums, unequal numbers), `EnemyTrainingRunTests`, `TrainingBySpecTests`\* (every reward of every decision, also for episodes in which no enemy decided) | pass |
| AC-14 | test | `TrainingBySpecTests`\*, `EnemyTrainingRunTests`, `GrpcTrainerTests` (missing, extra and unknown actions) | pass for `Hero` and `Enemies` |
| AC-15 | test, trainer | `ml/tests/test_sides.py`\*, `test_rollout.py`, `test_stages.py` | pass; open: `BothInTurns` |
| AC-16 | test | `EnemyTrainingRulesTests`, `EnemyTrainingStagesTests.ThresholdIsReachedFrom30Percent`\* (29.9 / 30 / 30.1%), `EnemyTrainingRunTests.ThresholdThatIsReachedEarlyDoesNotEndTheStage`\*, `EnemiesThatNeverActLeaveNoModelAndTheQueueGoesOn` | pass; open: joint training |
| AC-17, one side | test | `ModelsOfBothSidesTests`\*, `EnemyTrainingRunTests`, `GrpcTrainerTests.ModelsOfOtherSidesAreAFailureAndEndTheCall` | pass; open: the save of a pair |
| AC-19, trainings | test | `TrainingSidesMigrationTests`\*, one-off below | pass |
| AC-21, New training | test | `TrainingWithEnemiesPageTests`, `TrainingsApiTests` (every setting arrives in the command), `TrainingBySpecTests`\* (request, saved training and messages of the trainer) | pass |
| AC-24 | one-off | OC-3, below | pass for part (b) |
| AC-26 | test | `EnemyTrainingStagesTests`\* (the proposal written a second time from the spec for both modes; start without a list; distance 50 on 150x100), `EnemyTrainingRulesTests`, `TrainingWithEnemiesPageTests`, `TrainingsApiTests` | pass for `Hero` and `Enemies` |
| AC-23 | one-off | OC-2 | later pass |
| AC-25 | manual | steps in pass (a) | for the user |

### What the new tests do
- **`TrainingBySpecTests`**: four trainings over HTTP, PostgreSQL and gRPC (hero against 3 Chasers and 3 random enemies, 3 enemies against GoRight, 1 enemy against a random hero). `TrainingBySpec` is a second program of world, inputs, rewards and stage ends from the spec; it compares every message. The scripted trainer gives each game its own actions, so an action given to another actor shows at once.
- **`ModelsOfBothSidesTests`**: models that always take one action, so it is seen which side plays which. A training with two models is made by SQL, because no mode makes one yet. Names of all users of a model, deletion against starts in both orders, lock order by id, 36 races of cancel and start (exactly one success each), lost and damaged opponent, failure in the second stage.
- **`TrainingSidesMigrationTests`**: 7 trainings in all states and series, presets and results that use their models. Values of all rows, no defaults left, everything readable; the waiting training is played, the stopped series resumed.
- **`test_sides.py`**: advantages, returns, values and probabilities by an own calculation from weights and messages. One message of several enemies that passes 8,192; both sides at once over three stages with unequal input sizes; both with enough in one message; 256 and 255 at the end; a side that does not learn keeps its weights bit by bit.

**Do the tests notice faults?** Deliberate faults in a scratch copy, all noticed. Trainer (5): no value for pending decisions, ends ignored, `>` for `>=`, enemies before the hero, model of the wrong side. Product (5): actions shifted by one actor, bonus for every enemy, freshness one too high, enemies looking for the wrong kind of opponent, stage end one episode late.

### One-off checks
**OC-3**, on the final tests: `dotnet build AiSandBox.slnx --no-incremental`: 0 warnings, 0 errors. `pwsh -NoProfile -File engineering/check-references.ps1`: exit code 0. `dotnet ef migrations has-pending-model-changes --project src/AiSandBox.Migrations` for `SimulationDbContext` and `StatisticsDbContext`: no changes. (The last two ran before the test for AC-10 was added; the build was repeated after it.)

**Migration `TrainingSides`, Up / Down / Up**, in a PostgreSQL 18 container of my own (removed), with the rows of `TrainingSidesMigrationTests`: the old columns of all rows are the same after each step, and the schema after `Down` and after the second `Up` is that of before. `Down` with new trainings works but loses data, as it must: a training in which the enemies learned is deleted, one of the hero against enemies becomes one without them, and a series that used the model of the enemies keeps the brain `TrainedModel` without a model.

**Stored examples of version 2**: made in the image by `make_model_examples.py /out --input-version 2 --radius 3`; the model is byte for byte the stored `model-v2-r3.onnx`, so only `model-v2-r3.json` is new.

### TD-1: cause and repair
- **Cause, measured:** starvation of the thread pool in the tests, not in the product. MSTest runs one test per processor (24) on threads of the pool, whose minimum is also 24; many of these tests only calculate. Other threads are added slowly, so everything a test waits for stood in the queue.
- **Repair:** `ThreadPoolMinThreads` 256 in `AiSandBox.Simulation.UnitTests.csproj`. After that only two long calculations (3 to 5 s alone) still reached the limit under fourfold load; they have `[DoNotParallelize]` now (`ManyStartsAtTheSameTimeRunOneAfterAnotherInTheirOrder`, `ProgressIsSavedAfterEveryRolloutAndTheModelWithTheResult`). No limit and no assertion was changed.

| Load | Before | After |
|---|---|---|
| `Simulation.UnitTests` four times at once, 2 rounds | 0 of 8 runs green, 4 to 9 failures each; longest wait of a queued work item 52.6 s | 8 of 8 green; 0.7 s |
| All six unit test projects at once | 2 of 2 rounds green; 4.7 s | 3 of 3 green; 0.5 s |

The failures did not come up in the two rounds of the second row before the repair, so there the waiting time is the proof, not the colour.

### Changed existing tests
| Test | Change | Reason |
|---|---|---|
| `TrainedModelTests.EndedSeriesAreReadAsBeforeAfterTheDeletion` | the expected `modelDeleted: true` only next to the name of the hero's model | It was **red on the committed state** (171 of 172 integration tests green). A defect of the test: it replaced every `modelDeleted`, and since part (b) the enemies have one too, rightly `false` |
| `OnnxModelEvaluatorTests`, `ModelFiles`, `ScriptedModel` | version 2 | extended, nothing removed |
| the two tests and the project file of TD-1 | above | assertions unchanged |

### Full test run
On the final code and tests, uncommitted on `96dd6e3`. Command: `dotnet test --solution AiSandBox.slnx`.

| Project | Passed | Failed | Skipped |
|---|---|---|---|
| Simulation.UnitTests | 1442 | 0 | 0 |
| UI.Web.UnitTests | 700 | 0 | 0 |
| Host.UnitTests | 500 | 0 | 0 |
| Decision.UnitTests | 92 | 0 | 0 |
| Integrations.AI.UnitTests | 62 | 0 | 0 |
| Statistics.UnitTests | 20 | 0 | 0 |
| IntegrationTests | 196 | 0 | 0 |
| Total | 3012 | 0 | 0 |

**Exit code 0**, 15 min 29 s.

The two runs before it, on nearly the same tests (the last additions to AC-11 and AC-10 were missing): exit code 0 both times, 3,008 and 3,009 passed.

Trainer, image `aisandbox-trainer:0014` built with `docker build -f ml/Dockerfile`: `docker run --rm aisandbox-trainer:0014 python -m unittest discover -s tests`: **exit code 0**, 29 tests, 83 s.

Changed or new test files: `ml/tests/test_sides.py`; `tests/Shared/ScriptedModel.cs`, `tests/Shared/Fixtures/model-v2-r3.json`; in `AiSandBox.IntegrationTests` `TrainingBySpec.cs`, `TrainingBySpecTests.cs`, `RecordedBrains.cs`, `ModelsOfBothSidesTests.cs`, `TrainingSidesMigrationTests.cs`, `Fixtures/schema-0014-enemies.sql`, `TrainedModelTests.cs`, `TrainingOverGrpcTests.cs` and the project file; in `AiSandBox.Integrations.AI.UnitTests` `ModelFiles.cs`, `OnnxModelEvaluatorTests.cs`, `TrainedModelEpisodeTests.cs`; in `AiSandBox.Simulation.UnitTests` `EnemyTrainingStagesTests.cs`, `EnemyTrainingRunTests.cs`, `TrainingQueueTests.cs`, `TrainingRunTests.cs` and the project file.

### Open findings from earlier rounds
TD-1: fixed. TD-2 and TD-3: fixed (seen by the Architect in OC-4 for part (b), `state.md`). TD-4 stays (`minor-left`).

### New defects
None in production code. In tests: `EndedSeriesAreReadAsBeforeAfterTheDeletion`, minor, fixed above.

### Open for (c) and (d)
- (c) `BothInTurns`: AC-14 (who is asked), AC-15 (change of sides after 2 learnings, also over a stage; the waiting side bit by bit; dropped pending decisions), AC-16 (*finished*), AC-26 (proposal of the mode), its fields in the form (AC-21).
- (d) `BothAtOnce`: the same through Host. In the trainer it is tested here.
- Both: AC-17 for a pair: saved together, one missing, twice or damaged keeps the pair before; and a side that has never learned cannot be chosen. `EachSidePlaysItsOwnModelOfOneTraining` should then get its pair from a real training instead of SQL.
- AC-23 (OC-2) with the control task.

### Environment problems
None.

### For the Architect
OC-2 when it is due. The image tag `aisandbox-trainer:0014` was rebuilt and now contains `test_sides.py`; the image of Compose was not touched.

### Manual checks for the user
Nothing new; AC-25 as in pass (a).

## Pass (c)

Result: **no defect found**, neither in production code nor in the existing tests. Every criterion passes as far as it belongs to `BothInTurns`. The plain full run `dotnet test --solution AiSandBox.slnx` is green (3,073 tests, exit code 0), and so are the 34 tests of `ml/`.

Scope: the part of TT-9 for `BothInTurns`, OC-3. Product code of commit `370ac51`; nothing is committed, no production code was changed.

### Coverage
\* new or extended in this pass; the others are those of the implementers, which I read against the spec.

| Criterion | Method | Tests or check | Result |
|---|---|---|---|
| AC-3, the mode | test | `TrainingsApiTests` (0 and 101 learnings per phase; values without a meaning; no enemies; a stage without enemies), `EnemyTrainingRulesTests` (limits, turns x speed of both sides) | pass |
| AC-11, AC-13 for both sides | test | `TrainingBySpecTests.BothLearnInTurns`\* (every input and every reward of both sides, unequal rewards, speeds and radii) | pass |
| AC-14 | test | `TrainingBySpecTests.BothLearnInTurns`\*, `EnemyTrainingRunTests.BothSidesInTurnsAreAskedAllTheTimeAndTheirModelsAreSavedTogether`; Host with the real trainer, below | pass |
| AC-15 | test, trainer | `test_sides.py`: `test_sides_in_turns_over_three_stages_learn_only_from_what_the_spec_keeps`\*, `test_sides_in_turns_learn_only_from_what_they_decide_in_their_own_phase`, `test_side_that_waits_keeps_weights_and_optimizer_and_the_phase_goes_on_over_a_stage`, `test_last_learning_of_a_stage_is_only_for_the_side_whose_turn_it_is`; `test_service.py` | pass |
| AC-16 | test | `EnemyTrainingRulesTests.TrainingOfBothSidesPlaysAllStagesAndMarksThemFinished`, `TrainingOverGrpcTests.ModelsOfBothSidesInTurnsAreThoseOfOneStage` (read again after a restart), `BothLearnInTurns`\* | pass |
| AC-17 | test | `ModelsOfBothSidesTests`\* (below), `ModelsOfBothSidesInTurnsAreThoseOfOneStage` (missing, twice, damaged), `EnemyTrainingRunTests.DamagedModelOfOneSideKeepsThePairOfTheStageBefore` | pass |
| AC-19 | test, one-off | `TrainingPhasesMigrationTests`\*, `Down` and `Up` below | pass |
| AC-21 | test | `TrainingWithEnemiesPageTests.EveryValueOfBothSidesInTurnsIsSentAsItStandsInTheForm`, `TrainingsApiTests.EverySettingOfBothSidesInTurnsArrivesInTheCommand`, `BothLearnInTurns`\* (request, saved training, message to the trainer) | pass; in the browser: for the Architect (OC-4) |
| AC-26 | test | `EnemyTrainingStagesTests` (the proposal written a second time from the spec), `TrainingsApiTests` (proposal and start without a list) | pass |
| AC-24 | one-off | OC-3, below | pass for part (c) |
| AC-23 | one-off | OC-2 | later pass |
| AC-25 | manual | steps in pass (a) | for the user |

### What you asked to look at
| Question | Shown by |
|---|---|
| Which decisions are kept | `Turns` in `test_sides.py` and `PhasesBySpec` in the integration tests are two calculations of their own: a decision has the number of the phase in which it was made and counts only when it is completed in the same one. Both kinds of dropped decisions occur in the tests (made while waiting; pending at a change) |
| Count over the end of a stage, learning at the end | 3 stages with 1, 2 and 3 learnings per phase, last learning from 2 and from 256 decisions. With 2 and 3 the test fails when no phase goes on over the end of a stage |
| Weights | weights and optimizer of both sides are compared bit by bit at every message: they change exactly when the side learns |
| The pair, together or not at all | missing, twice, damaged (hero, enemies), and refused by the database for one of the two sides (`PairIsSavedAsAWholeOrNotAtAll`\*): the pair of the stage before stays, the stage is not finished |
| A side that has not learned yet | `SideThatHasNeverLearnedCannotBeChosen`\*: no row, not in the list, 400 at `enemies.modelId` in live run, series, preset and training; the hero can be used. Also when the first model of the enemies is damaged in stage 2: the hero of stage 1 stays alone |
| One use of one model | `PairIsInUseWhileOneOfItsModelsIs`\*: each side alone in a preset, a series, a running or a waiting training keeps both models. 12 more races of cancel and start with a series that uses both |
| `Hero` and `Enemies` with the new check of every model | `SideThatLearnsAloneAndHasNotYetHasNoModel`\*: with right models as before; a damaged one fails the training also before the first learning, as D-18 says. The tests of pass (b) for these modes are green |
| Old answers of the API | Host of `07cd643` and Host of now on the same data (4 trainings, 2 series, presets, models, statistics, options): apart from times and trace ids, which I left out, the only differences are the new field `learningsPerPhase` (null), and in the options the new mode and the limits of this field |

`EachSidePlaysItsOwnModelOfOneTraining` gets its pair from a training now, no longer from SQL.

### One-off checks
**OC-3**, on the final tests: `dotnet build AiSandBox.slnx --no-incremental`: 0 warnings, 0 errors. `pwsh -NoProfile -File engineering/check-references.ps1`: exit code 0. `dotnet ef migrations has-pending-model-changes --project src/AiSandBox.Migrations` for `SimulationDbContext` and `StatisticsDbContext`: no changes.

**Migration `TrainingPhases`, Up / Down / Up**, in a PostgreSQL 18 container of my own (removed), with the rows of `TrainingPhasesMigrationTests`:
- The rows of the 6 tables are the same after each step. The schema after `Down` is that of before, after the second `Up` that of the first.
- With a joint training: `Down` deletes it with its stages and its pair, and nothing else. The Host of before then reads everything that used the pair: two series, a preset and a waiting training show the model as deleted, but without its name, because it was not saved with them. The same after another `Up`. No defect: `Down` loses this training on purpose.

**Host and the real trainer together** (open in `implement-7.md`), as a throwaway test in a scratch copy: a container of my own from `aisandbox-trainer:0014` (removed), its Python files the same as in the repository. All messages went through the test, which compared them with `TrainingBySpec`, and the learnings of every answer with `PhasesBySpec`. Stages of 150, 600 and 100 episodes, radii 3 and 2.

| Learnings per phase | Decisions of the learnings, by stage | Result |
|---|---|---|
| 1 | hero 5,386 / enemies 8,197, hero 8,192, enemies 8,192, hero 8,192, enemies 2,130 / hero 1,293 | pass |
| 2 | hero 5,386 / hero 8,194, enemies 8,193, enemies 8,194, hero 8,192, hero 2,002 / enemies 3,586 | pass |

A first try with 1,100 episodes ran into the limit of 60 s of the test helper, not into an error; so the second stage has 600. Both models of each training were chosen by the same id and played a series of 20 episodes without a failure. This does not replace OC-2.

**Do the tests notice faults?** 11 deliberate faults in a scratch copy, all noticed.
- Trainer (4): pending decisions kept over a change; decisions made while waiting kept; change one learning late; learning at the end of a stage not counted.
- Host (7): model without learning saved; model without learning not checked; radius of the hero for both sides; model of the other side saved; 0 sent instead of the learnings per phase; stage *not reached* instead of *finished*; the model stage of the enemies follows the learnings of the hero.

### Changed existing tests
| Test or helper | Change | Reason |
|---|---|---|
| `EachSidePlaysItsOwnModelOfOneTraining` | pair from a training | your task; assertions unchanged |
| `OfACancelAndAStartAtTheSameTimeOneSucceeds` | one more case | extended |
| `TrainingBySpec`, `TrainingBySpecTests` | sides instead of one side; a threshold can be null; the check that all three outcomes occur is only for stage 2 (it was for every stage with enemies after the first) | the old cases have two stages, so nothing changes for them; the third stage is new and too short for it |
| `ScriptedCall` | a model per side, the script can count the learnings | additions, the default is as before |

### Full test run
On the final tests, uncommitted on `370ac51`. Command: `dotnet test --solution AiSandBox.slnx`.

| Project | Passed | Failed | Skipped |
|---|---|---|---|
| Simulation.UnitTests | 1470 | 0 | 0 |
| UI.Web.UnitTests | 708 | 0 | 0 |
| Host.UnitTests | 513 | 0 | 0 |
| Decision.UnitTests | 92 | 0 | 0 |
| Integrations.AI.UnitTests | 62 | 0 | 0 |
| Statistics.UnitTests | 20 | 0 | 0 |
| IntegrationTests | 208 | 0 | 0 |
| Total | 3073 | 0 | 0 |

**Exit code 0**, 12 min 56 s.

Trainer: `docker run --rm -v <repository>/ml/tests:/app/tests:ro aisandbox-trainer:0014 python -m unittest discover -s tests`: **exit code 0**, 34 tests, 109 s. I did not rebuild the image: its trainer is that of the repository, the changed `test_sides.py` was mounted.

Changed or new test files: `ml/tests/test_sides.py`; `tests/Shared/ScriptedCall.cs`; in `AiSandBox.IntegrationTests` `TrainingBySpec.cs`, `TrainingBySpecTests.cs`, `PhasesBySpec.cs` (new), `ModelsOfBothSidesTests.cs`, `TrainingPhasesMigrationTests.cs` (new), `Fixtures/schema-0014-sides.sql` (new); in `AiSandBox.Simulation.UnitTests` `EnemyTrainingRunTests.cs`.

### Open findings from earlier rounds
TD-1 stays fixed (all projects at once, green). TD-4 stays (`minor-left`).

### New defects
None.

### Open for (d)
- `BothAtOnce` through Host: AC-3 (accepted; learnings per phase refused), AC-14, AC-16 (*finished*), AC-17 (save of the pair), AC-21 and AC-26. `TrainingBySpec` can already play both sides; it needs the learnings of this mode (each side from its own 8,192) beside `PhasesBySpec`.
- AC-15 for `BothAtOnce` is tested in the trainer since pass (b).
- `Down` of the migrations with `learns = 4`: the one of `TrainingPhases` deletes only 3.
- AC-23 (OC-2) with the control task.

### Environment problems
None.

### For the Architect
The pages of part (c) in the browser (list in `implement-7.md`), and OC-2 when it is due.

### Manual checks for the user
Nothing new; AC-25 as in pass (a).

## Pass (d)

Result: **no defect found in production code**. Every criterion with the method `test` passes, AC-23 and AC-24 pass. One thing is for the Architect to decide: the control task of the plan did **not** reach its expected "nearly always" with 20,000 episodes (75% and 73%). The cause is the number of episodes in the plan, not the chain (TD-5 below).

Scope: `BothAtOnce` (TT-9), OC-2, OC-3, `Down` of `TrainingPhases`. Product code of commit `37c9266`; nothing is committed, no production code was changed.

### Coverage
\* new or extended in this pass; the others are those of the implementers, which I read against the spec.

| Criterion | Method | Tests or check | Result |
|---|---|---|---|
| AC-3, the mode | test | `TrainingsApiTests` (no enemies, learnings per phase, brains, model, threshold, radii, a stage without enemies), `EnemyTrainingRulesTests.SettingThatDoesNotFitIsRefused`, `EnemyTrainingStagesTests.SumOfTheStepsIsLimited` (48 and 50 enemies) | pass |
| AC-11, AC-13 for this mode | test | `TrainingBySpecTests.BothLearnAtOnce`\* (every input and reward of both sides, unequal rewards, speeds and radii) | pass |
| AC-14 | test | `BothLearnAtOnce`\*, `TrainingOverGrpcTests.ModelsOfBothSidesAreThoseOfOneStage`\* (an action missing, both joint modes), `EnemyTrainingRunTests.BothSidesAreAskedAllTheTimeAndTheirModelsAreSavedTogether` | pass |
| AC-15 | test, trainer | `test_sides.py` (at once: own decisions, both in one message, own rhythm with a pending decision, rests of 256 and 255), `test_service.py` | pass |
| AC-16 | test | `EnemyTrainingRulesTests.TrainingOfBothSidesPlaysAllStagesAndMarksThemFinished`, `ModelsOfBothSidesAreThoseOfOneStage`\* (read again after a restart), `BothLearnAtOnce`\* | pass |
| AC-17 | test | `ModelsOfBothSidesTests`\*, `ModelsOfBothSidesAreThoseOfOneStage`\* (missing, twice, damaged), `EnemyTrainingRunTests.DamagedModelOfOneSideKeepsThePairOfTheStageBefore` | pass |
| AC-21 | test | `TrainingWithEnemiesPageTests.EveryValueOfBothSidesIsSentAsItStandsInTheForm`, `TrainingsApiTests.EverySettingOfBothSidesArrivesInTheCommand`, `BothLearnAtOnce`\* (request, saved training, message to the trainer) | pass; in the browser: for the Architect (OC-4) |
| AC-26 | test | `EnemyTrainingStagesTests.EveryProposalFollowsTheSpec`, `TrainingsApiTests` (proposal and start without a list) | pass |
| AC-19 | one-off | `Down` and `Up`, below | pass |
| AC-23 | one-off | OC-2, below | pass |
| AC-24 | one-off | OC-3, below | pass |

### What the new tests do
- **`BothLearnAtOnce`**: three stages with 3 enemies. `LearningsBySpec` (before: `PhasesBySpec`) now also knows this mode: a count per side, everything completed counts. The test itself checks that its cases occur: both learn from their rest in one message (stage 1: 4,027 and 6,328 decisions), each side learns without the other (stage 2), and a side with fewer than 256 at the end does not learn (hero in stage 3; enemies with 306 do).
- **Both joint modes** now run in `ModelsOfBothSidesAreThoseOfOneStage`, `EachSidePlaysItsOwnModelOfOneTraining`, `PairIsInUseWhileOneOfItsModelsIs`, `SideThatHasNeverLearnedCannotBeChosen`, `PairIsSavedAsAWholeOrNotAtAll`, and by turns in the 12 races of cancel and start.

**Do the tests notice faults?** 12 deliberate faults in a scratch copy, 11 noticed at once, 1 after I had sharpened the test.
- Host (7): in turns instead of at once; end of a stage one episode late; learnings of the hero for both sides; model without learning saved; radius of the hero for both; *not reached* instead of *finished*; a missing action filled up with *stay*.
- The last one was not noticed at first: the check "Host sends nothing more" stood inside the script of the trainer, where its failure only ended the call, which looks like the expected failure of the training. The test now asserts it itself. This was also so for *missing*, *twice* and *damaged* since part (c), where other assertions notice the fault.
- Trainer (5): only one side learns per message; both learn when one has enough; enemies do not learn at the end; learning from one decision too late; pending decisions get another value after a learning.

### OC-2 (AC-23)
Real trainer: a container of my own from `aisandbox-trainer:0014` (removed; its Python files are those of the repository, compared), Host and PostgreSQL of a throwaway test in a scratch copy.

**Control task.** 2x1, no blocks, hero with speed 1, radius 3, 1 turn; rewards: exit 1, steps -0.5. On all 20 maps that I looked at the hero stands in (0, 0) and the exit in (1, 0); of the nine actions exactly **1** (*right*) leads there. So a random hero has 11.1%. The scratch copy allows maps from 2x1 (`TrainingLimits`); nothing else is changed.

| | Seed 1 | Seed 2 |
|---|---|---|
| Random, 9,000 episodes | 11.2% | 11.4% |
| Training with 20,000 episodes (32,768 played, whole rollouts): learnings | 2 | 2 |
| Exits in its last 1,000 episodes, played by the model after 1 learning | 38.7% | 38.4% |
| Finished model, 9,000 new episodes | **74.7%** | **73.2%** |

"Nearly always" is **not** reached, so I looked for the fault:
- **The chain is right.** The same task with the library alone (its own `learn` and environments, nothing of `ml/trainer` or Host, the input written by hand from the spec) gives for the seeds 1 and 2 the same 38.7% and 38.4%, and probabilities of the right action of 74.0% and 73.5%; over 8 seeds 72% to 76%. An error in rewards, actions, inputs or the model file would show as a difference.
- **The number in the plan is wrong for this product.** Without enemies one learning takes 16,384 decisions, so 20,000 episodes of one decision are only 2 learnings (`state.md` already notes that "2,048 per learning" was wrong). The library needs more than that.
- For information, one run with 100,000 episodes (7 learnings, 34 s): 99.9% in the last 1,000 episodes, 8,999 of 9,000 with the finished model.

**Four trainings**, 10x10, one enemy, all other settings the defaults, one stage. The number of episodes was raised from 100 in steps of 20 until each learning side had learned twice.

| Mode | Episodes | Learnings | Time | Live runs with the models |
|---|---|---|---|---|
| `Hero` | 240 | hero 2 | 4 s | hero against Chaser |
| `Enemies` | 1,140 | enemies 2 | 5 s | enemies against GoRight |
| `BothInTurns`, 1 per phase | 200 | hero 2, enemies 2, so three changes of the sides | 28 s | each alone, both together |
| `BothAtOnce` | 100 | hero 2, enemies 2 | 16 s | each alone, both together |

All models are in the list and usable; all 8 live runs ended as *Completed* without a failure. **Pass.**

### Other one-off checks
**OC-3**, on the final tests: `dotnet build AiSandBox.slnx --no-incremental`: 0 warnings, 0 errors. `pwsh -NoProfile -File engineering/check-references.ps1`: exit code 0. `dotnet ef migrations has-pending-model-changes --project src/AiSandBox.Migrations` for `SimulationDbContext` and `StatisticsDbContext`: no changes. (The last two ran before the last change of `TrainingOverGrpcTests.cs`, the build was repeated after it.)

**`Down` of `TrainingPhases` with `learns` 3 and 4**, SQL made by `dotnet ef migrations script`, in a PostgreSQL 18 container of my own (removed); one training per joint mode with 2 stages and a pair, and 2 waiting trainings, 4 series and 2 presets that use them:
- `Down` deletes exactly the 2 joint trainings, their 4 stages and 4 models. All rows from before stay unchanged, also trainings that wait with a deleted opponent. The schema is that of before `Up`.
- `Up` runs again: the schema is that of the first `Up`, the rows stay.

### Changed existing tests
| Test or helper | Change | Reason |
|---|---|---|
| `PhasesBySpec` | renamed to `LearningsBySpec`, both joint modes | the calculation for turns is the same, `BothLearnInTurns` is unchanged and green |
| `ModelsOfBothSidesInTurnsAreThoseOfOneStage` | renamed to `ModelsOfBothSidesAreThoseOfOneStage`, mode as a parameter, case *action*, assertion outside of the script | above |
| `ModelsOfBothSidesTests` | mode as a parameter in 4 tests, alternating in the races of a pair | assertions unchanged |

### Full test run of the feature
On the final tests, uncommitted on `37c9266`. Command: `dotnet test --solution AiSandBox.slnx`.

| Project | Passed | Failed | Skipped |
|---|---|---|---|
| Simulation.UnitTests | 1488 | 0 | 0 |
| UI.Web.UnitTests | 713 | 0 | 0 |
| Host.UnitTests | 522 | 0 | 0 |
| Decision.UnitTests | 92 | 0 | 0 |
| Integrations.AI.UnitTests | 62 | 0 | 0 |
| Statistics.UnitTests | 20 | 0 | 0 |
| IntegrationTests | 221 | 0 | 0 |
| Total | 3118 | 0 | 0 |

**Exit code 0**, 11 min 21 s.

Trainer: `docker run --rm aisandbox-trainer:0014 python -m unittest discover -s tests`: **exit code 0**, 36 tests, 120 s. The tests in the image are those of the repository (compared); I changed none in `ml/`.

Changed test files, all in `tests/AiSandBox.IntegrationTests`: `LearningsBySpec.cs` (new, instead of `PhasesBySpec.cs`), `TrainingBySpecTests.cs`, `TrainingOverGrpcTests.cs`, `ModelsOfBothSidesTests.cs`.

### Open findings from earlier rounds
TD-1 stays fixed (all projects at once). TD-4 stays (`minor-left`).

### New defects
None in production code.

**TD-5, minor, in the plan (OC-2), not in code:** the control task expects "nearly always" after about 20,000 episodes. Steps, expected and actual: above. Proposal: change the number in the plan to about 100,000, or accept the comparison with the library. Whether the check counts as passed is for the Architect to decide; AC-23 itself does not depend on it.

### Environment problems
None.

### For the Architect
- TD-5.
- OC-4 for part (d): the pages with `BothAtOnce` in the browser (list in `implement-8.md`).

### Manual checks for the user
Nothing new; AC-25 as in pass (a).

Scratch copies and logs of this pass: `C:/Users/Serhii/AppData/Local/Temp/claude/s/622774440087/scratchpad/test-d`. My containers are removed.

## Whole feature
Test round 1, passes (a) to (d). *Test* means that the tests are green in the full run of pass (d).

| Criterion | Method | Result | Main tests or check |
|---|---|---|---|
| AC-1 | test | pass | `EpisodesWithoutEnemiesTests`, `EnemyPlacingTests`, `GeneratedMapHashesTests` |
| AC-2 | test | pass | `EnemyMapsAndSightTests.PlacesOfTheEnemiesAreRightOnEverySize` |
| AC-3 | test | pass | `EnemiesApiTests`, `EpisodeSetupTests`, `TrainingsApiTests`, `EnemyTrainingRulesTests`, `EnemyTrainingStagesTests`, `ModelsOfBothSidesTests` |
| AC-4 | test | pass | `EnemyEpisodeTests.HeroMakesAllItsStepsThenEveryEnemyAllOfItsOwn` |
| AC-5 | test | pass | `EnemyEpisodeTests` |
| AC-6 | test | pass | `EnemyEpisodeTests`, `EnemyMapsAndSightTests`, `EnemiesTests`, `EnemiesApiTests`, `EnemyPagesTests` |
| AC-7 | test | pass | `EnemyMapsAndSightTests.EnemiesSeeAndAreSeenAsInThePictures`, `EnemyEpisodeTests` |
| AC-8 | test | pass | `ChaserTests`, `BrainsByTheSpecTests` |
| AC-9 | test | pass | `GoRightCasesTests`, `GoRightWithEnemiesTests`, `BrainsByTheSpecTests` |
| AC-10 | test | pass | `EnemyBrainsTests`, `ChaserTests`, `TrainedModelEpisodeTests` |
| AC-11 | test | pass | `ModelInputWithEnemiesTests`, `TrainingBySpecTests`, `TrainingOverGrpcTests`, `OnnxModelEvaluatorTests` |
| AC-12 | test | pass | `TrainedModelEpisodeTests`, `ModelsOfBothSidesTests`, `TrainingSidesMigrationTests` |
| AC-13 | test | pass | `EnemyTrainingRulesTests`, `EnemyTrainingRunTests`, `TrainingBySpecTests` |
| AC-14 | test | pass, all four modes | `TrainingBySpecTests`, `EnemyTrainingRunTests`, `GrpcTrainerTests`, `TrainingOverGrpcTests` |
| AC-15 | test, trainer | pass | `ml/tests/test_sides.py`, `test_rollout.py`, `test_stages.py`, `test_service.py` |
| AC-16 | test | pass | `EnemyTrainingRulesTests`, `EnemyTrainingStagesTests`, `EnemyTrainingRunTests`, `TrainingOverGrpcTests` |
| AC-17 | test | pass | `ModelsOfBothSidesTests`, `TrainingOverGrpcTests.ModelsOfBothSidesAreThoseOfOneStage`, `EnemyTrainingRunTests` |
| AC-18 | test | pass | `EnemiesTests`, `EnemySeriesTests`, `RecordingFormatTests`, `SavedFormatTests`, `RecordingFilterTests`, `EpisodeSetupTests`, `CompareSeriesTests` |
| AC-19 | test, one-off | pass | `EnemiesMigrationTests`, `TrainingSidesMigrationTests`, `TrainingPhasesMigrationTests`; `Up` and `Down` of the three migrations on data |
| AC-20 | test | pass | `EnemyPagesTests`, `EnemyViewTests`, `MapViewTests`, `TrailTests`, `HeroJournalTests`, `JournalTextsTests` |
| AC-21 | test | pass | `EnemyFieldsTests`, `ModelChoiceTests`, `TrainingWithEnemiesPageTests`, `EnemiesTests` |
| AC-22 | one-off (Architect) | pass | OC-1: slowest answer 171 ms |
| AC-23 | one-off | pass | OC-2, pass (d); its control task: TD-5 |
| AC-24 | one-off | pass | OC-3, pass (d) |
| AC-25 | manual | for the user | steps in pass (a) |
| AC-26 | test | pass | `EnemyTrainingStagesTests`, `EnemyTrainingRulesTests`, `TrainingWithEnemiesPageTests`, `TrainingsApiTests` |
