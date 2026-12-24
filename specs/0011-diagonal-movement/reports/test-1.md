# Test report 0011-diagonal-movement, round 1

Commit `c0bc1d1` plus uncommitted changes under `tests/`. All acceptance criteria with the method `test` pass. No new defects, no open findings from earlier rounds, no environment problems.

## Coverage
Test classes: D = Decision.UnitTests, S = Simulation.UnitTests, H = Host.UnitTests, W = UI.Web.UnitTests, I = IntegrationTests (real PostgreSQL). **Bold** = new or extended in this round.

| AC | Method | Tests or check | Result |
|---|---|---|---|
| AC-1 | test | **S `EpisodeRulesTests.ActionInFreeAreaChangesThePosition`** (nine actions; a move uses one step of the turn, a stay ends it) | pass |
| AC-2 | test | **S `EpisodeRulesTests.MoveIntoBlockOrEdgeLeavesTheActorAndUsesAStep`** (each diagonal: block, both edges, corner) | pass |
| AC-3 | test | **S `EpisodeRulesTests.DiagonalMoveDoesNotLookAtTheCellsBesideIt`** (four directions, each with none, each one and both cells taken) | pass |
| AC-4 | test | **S `EpisodeRulesTests.DiagonalMoveIntoTheExitEndsTheEpisodeAtOnce`** (first step blocked by the edge, and by a block) | pass |
| AC-5 | test | D `DecisionServiceTests.RandomBrainChoosesEveryActionWithEqualProbability`; H `EpisodeTests.EpisodeOfAnOldSeedHasNotChanged` (see Checks 1) | pass |
| AC-6 | test | S `MapGenerationTests`: `StoredMapsAreGeneratedAgain`, `BlockThatLeavesOnlyADiagonalWayIsSkipped`, `ActorIsInFirstColumnAndExitInLastWithPathBetween` (independent search with four directions; six sizes with 100 seeds and one with 5, three shares each) (see Checks 2) | pass |
| AC-7 | test | **S `ShortestPathTests.ResultHasTheKnownShortestPath`** (two more maps: only a diagonal way through a wall of corners; diagonal way of 4 where the straight one is 6), `GeneratedMapHasTheShortestPathOfAnIndependentSearch` (eight directions) | pass |
| AC-8 | test | S `EpisodeSetupTests` (episode); **I `DiagonalMovementTests.ReadyMapWithOnlyADiagonalWayIsAcceptedAndOneWithoutAWayIsNot`** (series) | pass |
| AC-9 | test | **S `SeriesRecordingTests.EveryActionIsSavedInVersion2AndReadAgain`**, S `RecordingFormatTests`, `SavedFormatTests`; **I `DiagonalMovementTests.RecordingWithEveryActionIsSavedInVersion2AndAnsweredWithTheNames`** (second episode without a diagonal step, also version 2), **`SeriesRecordingsTests.SavedRecordingOfVersion1IsAnsweredAndADamagedOneIsAnError`** (`up-left` in version 1, versions 0 and 3) | pass |
| AC-10 | test | **H `LiveRunsApiTests.EveryActionHasItsNameInTheSteps`** (live run); **I `DiagonalMovementTests.RecordingWithEveryActionIsSavedInVersion2AndAnsweredWithTheNames`** (recording and its steps for viewing) | pass |
| AC-11 | test | **W `TrailDrawingTests`** (17 cases; line, arrow, mark, a blocked step followed by moves), **W `JournalTextsTests.DiagonalStepHasItsName`** (see Checks 3) | pass |
| AC-12 | one-off | OC-1: series of 10,000 episodes, seed 11, defaults; expected no failed episode, success rate 60% to 66% | for the Architect (`state.md` already has his result: 0 failed, 63.84%) |
| AC-13 | manual | see Manual checks | for the user |
| AC-14 | test | **S `SeriesRecordingChoiceTests.PathOfTheFilterIsTheOneWithDiagonals`**; **I `DiagonalMovementTests.ShortestPathWithDiagonalsIsUsedByTheFiguresTheFilterAndTheNextSeries`** | pass |
| AC-15 | test | **I `OldSeriesTests.EarlierSeriesAreDeletedAndPresetsStay`** (see Notes), **I `MigrationRunnerTests`** (5 migrations) | pass |

## Checks behind the stored references
1. **AC-5.** The lines of the initial state, the seed and the settings in `EpisodeTests` are the same as in `87729ae`. The 44 steps were replayed with a script of my own against the rules of the spec: every position and result fits, 16 turns, 19 blocked, end on the exit.
2. **AC-6 (TT-3).** The commit has the map file and the engine change together, so its history proves nothing. I exported `87729ae` to a scratch folder (engine without diagonal moves) and ran the new `MapGenerationTests` with the committed `generated-maps.txt` there: 17 of 17 pass. So the stored maps are those of the old engine.
3. **AC-11.** `TrailDrawingTests` on the UI of `87729ae` in the same scratch copy: the 8 cases of straight moves pass, the 9 with diagonal moves fail. So straight moves are drawn as before, and the tests notice the difference.

## Full test run
Commit `c0bc1d1` plus the test files below. One build of `AiSandBox.slnx` (0 warnings, 0 errors), then `dotnet test --no-build --project tests/<project>` for each project without a filter: the unit test projects at the same time, the integration tests alone after them. No file under `src/` or `tests/` was changed after the build.

| Project | Passed | Failed | Skipped | Exit code |
|---|---|---|---|---|
| AiSandBox.Decision.UnitTests | 5 | 0 | 0 | 0 |
| AiSandBox.Host.UnitTests | 290 | 0 | 0 | 0 |
| AiSandBox.Simulation.UnitTests | 613 | 0 | 0 | 0 |
| AiSandBox.Statistics.UnitTests | 14 | 0 | 0 | 0 |
| AiSandBox.UI.Web.UnitTests | 368 | 0 | 0 | 0 |
| AiSandBox.IntegrationTests | 119 | 0 | 0 | 0 |

Unit tests: 1,290 (baseline 1,225, after the implementer 1,245).

Changed test files:
- New: `tests/Shared/EveryMove.cs` (a hand-written episode with a stay and each of the eight moves moved and blocked, used by three projects), `IntegrationTests/DiagonalMovementTests.cs`, `IntegrationTests/Fixtures/schema-0005.sql`, `UI.Web.UnitTests/.../TrailDrawingTests.cs`.
- Changed: in Host `LiveRunsApiTests`; in Simulation `EpisodeRulesTests`, `SeriesRecordingChoiceTests`, `SeriesRecordingTests`, `ShortestPathTests`, `ViewedEpisodeTests`; in UI `JournalTextsTests`, `TestEpisode`; in Integration `MigrationRunnerTests`, `OldSeriesTests`, `RecordingViewingTests`, `ScriptedBrain`, `SeriesReadyMapsTests`, `SeriesRecordingsTests`, `SeriesResultsTests`; three project files (link to `EveryMove.cs`).

## Notes
- Before my changes 7 of 115 integration tests failed. Each had an old rule in the test, not a defect: number of migrations (2), old series survive (2), version 2 of a recording is unknown (1), shortest path 5 of the ready map fixture, now 3 (1), action name as the lower case of the enum member (1).
- `OldSeriesTests`: by D-8 the two tests about surviving series are replaced by one test with three rows (databases of 0007, 0008 and 0005). Series in the four states of AC-15 are in every row. Recordings and a ready map are in the rows 0008 and 0005, a preset of the user only in 0005, because the older schemas have no such tables. The second run of the runner comes after a new series was played, which stays.
- The random walks of `TestEpisode`, `RecordingViewingTests` and `ViewedEpisodeTests` now use all nine actions.

## Open findings from earlier rounds
None (first round).

## New defects
None.

## Environment problems
None.

## Manual checks for the user
| AC | Steps | Expected |
|---|---|---|
| AC-13 | Sandbox -> Run, start a live run with the default settings, play it slowly for some turns, step back and forward over diagonal and blocked steps | trail, arrow and red marks are easy to understand |
