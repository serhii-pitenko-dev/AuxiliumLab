# Test report 1

All criteria that the tester checks are met. No defect found in production code. AC-30 is checked by the Architect, AC-32 by the user.

## Coverage
"new" = written or extended in this round; the other tests are those of the implementers, read against the wording of the spec.

| Criterion | Method | Tests or check | Result |
|---|---|---|---|
| AC-1 | test | `TypedEnemiesTests.TypedNumberStaysAndTheOthersFollow`, `TrainingWithEnemiesPageTests.NumberOfAStageIsTypedAndSetBack` | pass |
| AC-2 | test | `TypedEnemiesTests` (row, mark off, held back answer, proposal of the user, failed proposal), `TrainingWithEnemiesPageTests` | pass |
| AC-3 | test | `SmallMapsTests.TypedNumberIsPlayedInItsStageAndKnownAfterARestart` (new) | pass |
| AC-4 | test | `EnemyRoomTests.NumberOfAStageHasLimits`, `StageWithoutEnemiesHasNoNumber`, `NumberOfAStageReplacesTheRuleEverywhere`; `TrainingsApiTests` | pass |
| AC-5 | test | `EnemyRoomTests` (`NumberOfAStageReplacesTheRuleEverywhere`, `ProposalLeavesOutStagesWithoutRoom`), `TypedEnemiesTests.TurnsAreLimitedByTheNumberThatCounts`, `TrainingsApiTests` | pass |
| AC-6 | test | `TypedEnemiesTests.CopyHasTheSameTypedNumbersAndTheSmallStages`, `StartSimilarTrainingTests`, `PlayedTrainingsTests`, `TrainingNameCases`, `EnemyRoomTests.NameTellsThatAStageHasANumberOfItsOwn` | pass |
| AC-7 | test | `StageEnemiesMigrationTests` (new) | pass |
| AC-8 | test, OC-1 | `SmallMapsTests`: `SmallestMapIsTrainedOnAndItsModelPlaysInARun` (scripted trainer, first states 2x1), `SizesOfAStageHaveTheLimitsOfEveryMap` (new); `EnemyRoomOnMapsTests.ProposalsAreThoseOfBefore` (new, 9 stored proposals of the base commit); `TrainingRulesTests`, `TrainingsApiTests.WrongSizeOrSpeedGetsNoProposal`, `TypedEnemiesTests`; real trainer: OC-1 | pass |
| AC-9 | test | `EnemyRoomTests.LimitIsThatOfTheSpecAndOneMoreIsRefused`, `TypedEnemiesTests.StageShowsItsRoom`, `EnemyFieldsTests.RoomOnTheMapIsShownAndMoreEnemiesAreAnError` | pass |
| AC-10 | test | `EnemyRoomOnMapsTests` (new): `FormulaIsTheLeastThatThePlacementFinds` (against the placement code, called by reflection), `MapsWithBlocksAndEnemiesAreThoseOfBefore` (5 stored maps of the base commit) | pass |
| AC-11 | test | `EnemyRoomTests`, `EnemyFieldsTests`; `SmallMapsTests` (new, over HTTP: Run, series, preset, stage; nothing saved after a refusal) | pass |
| AC-12 | test | `EnemyRoomTests.ChecksHaveTheOrderOfTheSpec`, `TypedEnemiesTests.DistanceNumberAndTurnsGiveOneErrorInThisOrder`, `SmallMapsTests.RefusalNamesWhatIsWrongAndTheLargestValueIsPossible` (new) | pass |
| AC-13 | test | `StageEnemiesMigrationTests`, `SmallMapsTests.ReadyMapWithMoreEnemiesThanTheFormulaAllowsIsPlayed` (new) | pass |
| AC-14 | test | `FewerEnemiesTests` (new: counted from the messages to the trainer, more than 1,000 games, games broken off, enemies that do not learn, typed number, 0 with enough room), `SmallMapsTests.GamesWithFewerEnemiesAreKnownAfterARestart` (new), `EnemyRoomTests`, `TrainingPageTests.GamesWithFewerEnemiesAndTypedNumbersAreShown` | pass |
| AC-15 | test | `WallPenaltyTests.HitsOfTheHeroAreAddedToTheirOwnDecisions`; price 0: stored hashes in `TrainingBySpecTests` | pass |
| AC-16 | test | `WallPenaltyTests`; `TrainingBySpecTests.PricesOfAHitReachTheDecisionsOfTheRightSide` (new) | pass |
| AC-17 | test | `WallPenaltyTests.HitInTheLastStepIsPaidOnce`, `OnlyWallsHaveAPriceAndOnlyForTheActorThatHitsThem` | pass |
| AC-18 | test | Host: `TrainingBySpecTests.PricesOfAHitReachTheDecisionsOfTheRightSide` and `HighestPriceReachesAHeroThatLearnsAlone` (new, exact floats over gRPC). Python: `test_rollout.py`, `test_every_reward_is_in_the_buffer_as_it_was_sent` (new) | pass |
| AC-19 | test | `WallPenaltyTests` (limits), `TrainingStorageTests.PricesOfAHitAreKept`, `TrainingsApiTests`, `StartSimilarTrainingTests`, `StageEnemiesMigrationTests` (new) | pass |
| AC-20 | test | `TrainingFormTests`, `StartTrainingPageTests.PriceOfAHitShowsItsHighestCostOrItsError` | pass |
| AC-21 | test | `MoveProbabilitiesTests`, `RecordedProbabilitiesTests.LiveRunHasThemAndItsSavedSeriesTheSame`, `MoveProbabilitiesStorageTests.LiveSavedAndReloadedNumbersAreEqualAndStayWithoutTheModel` (new) | pass |
| AC-22 | test | `TrainedModelEpisodeTests.EpisodesAreTheSameWithProbabilities` (extended: stored hashes of the base commit), `MoveProbabilitiesStorageTests.BodiesAreThoseOfBeforeAndWithTheSettingOnlyTheNumbersAreMore` (new), `MoveProbabilitiesTests.ActionIsDrawnFromTheExactNumbers` | pass |
| AC-23 | test | `MoveProbabilitiesTests.HalfAPercentIsRoundedUp`, `MoveSharesTests` | pass |
| AC-24 | test | `UnevenSpeedsTests.JournalOfEveryActorIsExactlyItsSteps` (new: speeds 1 and 10, 11 enemies, gap of 110 steps checked), `ActorJournalTests`, `HeroJournalTests`, `EnemyPagesTests`, `ChosenActorPagesTests` | pass |
| AC-25 | test | `UnevenSpeedsTests.PanelHasTheFirstLaterMoveWithAtMostOneRead` (new), `BothSourcesPagesTests.MoveOfARunThatGoesOnIsShownWhenItIsPlayed` (new: completed, stopped, failed), `NextMoveTests` | pass |
| AC-26 | test | `BothSourcesPagesTests` (new: both sources, both directions, old recording opened twice, next move without data), `MoveProbabilitiesStorageTests` (new: API; unknown actor and block 400) | pass |
| AC-27 | test | `MoveProbabilitiesStorageTests`, `StageEnemiesMigrationTests` (new), `LiveRunTests` | pass |
| AC-28 | test | `RecordingFormatTests`, `SavedFormatTests`, `MoveProbabilitiesStorageTests.DamagedNumbersAreAnErrorInTheViewAndAtAStart` (new, 9 damages) | pass |
| AC-29 | test | `RecordedProbabilitiesTests`: `TheirBytesCountForTheWaitingRecordings`, `EpisodesWaitDuringAHeldSaveOnlyWithThem` (new) | pass |
| AC-30 | one-off | OC-2 | for the Architect |
| AC-31 | one-off | OC-3, see below | pass |
| AC-32 | manual | see below | for the user |
| AC-33 | test | `NextMoveTests.LateAnswersChangeNothing`, `ActorJournalTests` (late answers), `BothSourcesPagesTests.LateAnswersOfAnotherRecordingChangeNothing` (new: answers and errors) | pass |

Stored values of before come from a scratch clone of the base commit; `schema-0021.sql` was generated there with `dotnet ef migrations script`.

## Run of the affected tests
- Base commit `61cff9ba86ca3a7b0d70699b95e0db0bbfe1b915`, commit `89f2c86` with the uncommitted test files below.
- Changed: `ml/tests/test_rollout.py`; `TrainingBySpec.cs`, `TrainingBySpecTests.cs` (heavy); `TrainedModelEpisodeTests.cs`; `RecordedProbabilitiesTests.cs`.
- New: `Fixtures/schema-0021.sql`, `MoveProbabilitiesStorageTests.cs`, `SmallMapsTests.cs`, `StageEnemiesMigrationTests.cs` (integration); `EnemyRoomOnMapsTests.cs`, `FewerEnemiesTests.cs` (Simulation); `BothSourcesPagesTests.cs`, `Player/UnevenSpeedsTests.cs` (UI).
- Command: `pwsh -NoProfile -File engineering/full-tests.ps1 affected 61cff9ba86ca3a7b0d70699b95e0db0bbfe1b915 -Classes TrainingBySpecTests,PresetStorageTests,SeriesRequestKeyTests,TrainingStorageTests,TrainingOverGrpcTests,SeriesRecordingsTests,RecordingViewingTests,ModelsOfBothSidesTests,LiveRunTests,OldSeriesTests,CollisionsMigrationTests,EnemiesMigrationTests,EnemyWaysMigrationTests,LargerMapsTests,TrainingPhasesMigrationTests,TrainingPointsMigrationTests,TrainingSidesMigrationTests,MigrationRunnerTests,DatabaseTemplateTests,SmallMapsTests,StageEnemiesMigrationTests,MoveProbabilitiesStorageTests,DiagonalMovementTests,EnemiesTests,VisionTests`
- The script ignored the classes and ran all eight projects completely, "because ml/tests/test_rollout.py belongs to no project". It does not count as the full run: the script still asks for `full-tests.ps1 run` before a merge.
- Exit code 0:

| Project | Passed | Failed | Skipped |
|---|---|---|---|
| Statistics.UnitTests | 23 | 0 | 0 |
| Decision.UnitTests | 104 | 0 | 0 |
| Integrations.AI.UnitTests | 75 | 0 | 0 |
| Simulation.UnitTests | 1,703 | 0 | 0 |
| UI.Web.UnitTests | 1,219 | 0 | 0 |
| Host.UnitTests | 576 | 0 | 0 |
| IntegrationTests | 298 | 0 | 0 |
| Heavy.IntegrationTests | 26 | 0 | 0 |
| Sum | 4,024 | 0 | 0 |

- Python, in an image built from `ml/Dockerfile` with the changed tests: `unittest discover -s tests`, 44 tests, OK.
- Repeated three times, always green: the new and changed classes of the Simulation, UI, Integrations.AI and integration projects (25, 14, 12 and 33 tests). The heavy ones ran once alone and once in the run above.

## One-off checks
Host published in Release from a scratch clone of `89f2c86`, own PostgreSQL 18 and own container of the image `aisandbox-trainer`, on other ports. All removed afterwards.

**OC-1 (AC-8): pass.** `POST /api/trainings` with `{"seed":11,"stages":[{"width":2,"height":1,"episodes":20000}]}`:
- Completed after 22 s, 21,706 episodes, 4 learnings, model usable, exit found in 100%.
- Run on 2x1 with this model: completed, exit reached in 1 step; its first state is 2x1 with hero and exit, and the step has nine probabilities.
- The first states that go to the trainer were not read here; `SmallMapsTests` checks them with the scripted trainer.

**OC-3 (AC-31): pass, no target.** A model of hero and enemies from a joint training (20x20, 1,500 episodes). Then two series of 100 episodes, 50x50, 15 enemies, seed 77, 12 threads, `recording.maximum` 100, each in a newly started Host, one run each:

| | Without | With |
|---|---|---|
| Recordings | 100 | 100 |
| Steps | 289,005 | 289,005 |
| Lists of probabilities | 0 | 289,005 |
| Bytes in the database, as stored (`pg_column_size` of the bodies) | 4,159,427 | 9,358,915 (2.25 times) |
| Bytes of the JSON as text | 34,160,896 | 48,157,826 (1.41 times) |
| Peak working set of Host | 444,067,840 | 481,509,376 (+8%) |

- Same moves: the MD5 over all steps of all recordings without `probabilities` is equal (`7f5e7edb6cbc47cc69f87065a2fc5632`); both have 14 won and 86 lost.
- A newly started Host already has 140 MB.

## Open findings from earlier rounds
None, this is the first round.

## New defects
None.

## Changed expectations in existing tests
The risk of the plan, tests of Host without a database: the rows `/api/series` and `/api/presets` of `EnemyWaysApiTests.TooManyEnemiesAreRefusedWithTheLargestValue` were removed by the implementers, because this refusal now comes after the lookup of the request key and needs the database. It is proven in `EnemyRoomTests` and, over HTTP, in `SmallMapsTests`. `EnemiesApiTests` uses larger maps or the distance 1, so that its enemies have room.

## Environment problems
None.

## Manual checks for the user
AC-32:
1. Open *New training*, choose a mode in which both sides learn, and read the labels of the two kinds of penalty. Expected: it is clear which one is for the steps and which one for a hit into a wall.
2. Start a *Run* with enemies, choose an enemy, and read its journal and the panel. Expected: both are clear.

## OC-2 (Architect, browser, AC-30)
Host of 89f2c86 from a scratch clone, scratch database and trainer in containers of its own. A training of both sides (12x12 and 14x12 with a typed number), then live runs with its models and two recorded series.

| Check | Observed | Result |
|---|---|---|
| Choice by dropdown, keyboard, click | same result: dropdown, ring, panel and journal change together; keyboard: Enter opens, End and Enter choose *All*, Home the hero | pass |
| Empty cell, cell of the catch | nothing changes; the enemy is chosen | pass |
| Ring | right at steps 0, 13, 66, 322 (14x12) and 0, 3,000 (150x100, 30 enemies), also outside the vision of the hero | pass |
| Nine numbers, mark of the action | readable, also with coordinates of three digits | pass |
| Other values | recording with a hero without model: the right reason; next move 57 steps later found | pass |
| Light and dark | the UI has only the light theme (`MainLayout.razor`), so there is no dark one to check | light: pass |
| New run begins with the hero | seen after a new page; within one page in the next round | open |
| Forms and page of parts A to C | typed number, same number, emptying, reset by keyboard, highest cost, checkbox of the series, *typed* and *Fewer enemies* on the page | pass, see TD below |

Defects:
- Player, `.player-side`: the wrapper `.mud-select` of the dropdown grows (`flex: 1 1 auto` in the column), so about 330 px of 814 stay empty between dropdown and panel and the journal has only 326 px. Major: the journal loses half of its height.
- New training, number of a stage: after a reset by the button, or emptying and Tab, the focus is lost (`body`) and the field of stage 1 stays painted as focused. Minor.
