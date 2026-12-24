# Implementation 1: 0011-diagonal-movement

Tasks T-1 to T-5 of `plan.md`, in the order of the plan. Build green without warnings, project references OK, all five unit test projects green. Integration tests were not run (left to the tester). Nothing is committed.

## Done
- **T-1.** 60 maps in `tests/Shared/Fixtures/generated-maps.txt` (2x10, 10x2, 3x3, 4x4, 10x10, 30x30; shares 20 and 50; seeds 1, 2, 3, -1 and the largest `long`), one line per map with id, kind and position of every object. Written by the unchanged engine and green on it before the first change under `src/`.
  - `StoredMapsAreGeneratedAgain` compares them. `BlockThatLeavesOnlyADiagonalWayIsSkipped` asserts the property of the plan for 10x2 seed 1 and 2x10 seed 3 (share 50). The search over seeds 1 to 200 with share 50 found such maps only in the 2x10 and 10x2 grids.
  - SHA-1 of the file as it is in the working tree (CRLF): `bb144cd3be5d722033e3133100f9aa18648b3df0`, the same before and after the engine changes.
  - Cross-check: with `Movement.All` in `MapGenerator` 12 of the 17 tests of the class fail, among them both new ones. Restored afterwards.
- **T-2.** D-1 to D-4: `ActorAction`, `Movement` (`Straight`, `All`), `PathSearch` (moves from the caller), `MapGenerator` (`Straight`), `World` and `EpisodeSetupValidator` (`All`), `RecordingFormat` (version 2, one table of names per version), `RandomDecisionMaker`.
- **T-3.** Migration `20261224104705_DeleteEarlierSeries`: `DELETE FROM simulation.series;`, `Down` only has a comment. `has-pending-model-changes` reports none. It was not applied to any database.
- **T-4.** `RecordingMapping.ToName` is the explicit mapping of all nine actions, used by the recording and by the steps for viewing. An action without a name throws.
- **T-5.** `StepActions`, `MapGeometry.GetDirection`, `TrailDrawing` (last move normalized, mark across the corner), comment in `Trail`. Not looked at in a browser, and no new UI tests: the numbers of the drawing are TT-4.

## Existing unit tests changed, because the spec changes their rule
- `EpisodeTests` (Host): new stored reference for the same setup and seed; the lines of the initial state are the old ones. I replayed its 44 steps against the rules of the spec with a separate script, not only copied the output.
- `LiveRunsApiTests`: a move goes one cell in eight directions.
- `DecisionServiceTests`: 90,000 decisions, 10.5% to 11.7% for each action.
- `EpisodeFailureTests`: the unknown action is 10 now, because 6 is `UpLeft`.
- `EpisodeRunnerTests`, `EpisodeRulesTests`, `ShortestPathTests`: shortest paths with diagonals; the independent search has eight directions. Rows for diagonal moves and blocks added.
- `EpisodeSetupTests`: the map with only a diagonal way moved from the refused to the accepted ones; a wall that also closes the diagonals is refused.
- `RecordingFormatTests`, `SavedFormatTests`: versions 1 and 2, new fixture `recording-v2.json`. `recording-v1.json` is unchanged.

## Deviations from the plan
- The model snapshot did change, in one line: EF 11 keeps `LastMigrationId` there. The model itself is the same.
- Not in the file list of the plan: the doc comments of `RecordedStepDto` and `ViewedStepDto` (they named five actions, requirement 10), and `*.txt` fixtures in `AiSandBox.Simulation.UnitTests.csproj`.

## For the tester
- `MigrationRunnerTests` expects 4 Simulation migrations (lines 38 and 128); there are 5 now.
- `OldSeriesTests` expects that old series survive; by D-8 it becomes AC-15.
- The random walks of `TestEpisode`, `RecordingViewingTests` and `ViewedEpisodeTests` still use only the first five actions.

## Open questions or blockers
- None.
