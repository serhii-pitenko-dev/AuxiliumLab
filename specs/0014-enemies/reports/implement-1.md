# Implementation 1: T-1 and T-2 (part (a), engine and brains)

## State
- `dotnet build AiSandBox.slnx`: 0 warnings, 0 errors. `engineering/check-references.ps1`: no violations. `dotnet ef migrations has-pending-model-changes` for Simulation: no changes.
- Unit tests: 2,508 passed in 6 projects (baseline 2,428). See "Timeouts under load" below. Integration tests were not run, as agreed.
- 0 enemies: the 4,000 map hashes of spec 0015 and the 26 cases of spec 0012 pass unchanged. In addition a one-off comparison with the code of the base commit (temporary test, removed): 1,440 whole episodes (Random and GoRight, radius -1, 0, 1, 5, three map sizes, 60 seeds) have the same maps, steps and results. The stored episodes that only the integration tests read are not checked yet.

## T-1 Simulation Contracts, Domain
- Contracts, new: `ActorSide`, `EnemySettings` (speed 2, radius 5, `Chaser`), `SideBrains` (the one table of brains per side). Changed: `GridObjectKind.Enemy` = 4, `EpisodeOutcome.Caught` = 3, `BrainKind.Chaser` = 4, `VisibleObject.Id`, `EpisodeResult.AllSteps` and `CaughtBy`, `MapSettings.EnemyCount` and `EnemyDistance`, `Enemies` in `EpisodeSetup`, `SeriesSettings`, `PresetSettings`, `LiveRunSettings`, `EpisodeLimits`; `ActorSetup` has side, speed, radius and model, `DecisionSetup` only seed and actors.
- `World`: all actors, one function `CanEnter`. The enemy in a cell is kept per cell, so being caught and a blocked enemy are each one look into an array; without enemies the array does not exist.
- `VisibleCells`: a snapshot of the cells of the actors; cells and objects are made at the first read.
- `Episode`: turn order, counting and end. `MapGenerator`: enemies after the blocks, one flood. `EnemyRules`: sum of steps, and what is saved with 0 enemies. `EpisodeSetupValidator`: limits, brains per side, sum, ready maps with enemies.
- `Series.Create` and `PresetList.Add` check and clean the enemies' settings (they are Domain).

## T-2 Decision, EpisodeRunner
- `DecisionService`: settings per actor; one decision maker per brain and model. New `ChaserDecisionMaker`, `ChaserActor`, `CellSet`, `Moves` (the order of the moves, once). `CellMemory`: other actors are never blocks; unknown as free, closed cells and an early end of the search as parameters. `GoRightActor`: without a visible enemy the old rules with nothing closed.
- `EpisodeRunner`: the loop is unchanged; the messages have the settings of the enemies, side and id of the acting actor, and all steps.
- Input version 1 needed no change; a test shows equal numbers with and without enemies.

## Tests
New: `EnemyEpisodeTests`, `EnemyPlacingTests`, `ChaserTests`, `GoRightWithEnemiesTests` (with `DrawnObservations`), `EnemyBrainsTests`. Extended: setup, presets, logging, two API tests (Chaser for the hero is 400). Adapted to the new contracts without weakening: tests that make an `ActorSetup` or read `DecisionSetup`. One exception, see place 6 below.

## Places that wait for a later task
1. `SavedPresetMapping`, `SeriesMapping`: `Ignore` for `EnemyCount`, `EnemyDistance`, `Enemies` (T-3).
2. `LiveRunKeeper.Start` and the constructor of `SeriesRun` do not pass `settings.Enemies` to `EpisodeSetup`: with enemies on the map these would play with the defaults (T-3). `LiveRunKeeper` also has to use `EnemyRules.ToSaved`; `SaveLiveRunHandler` has to copy `Enemies`.
3. `AllSteps` and `CaughtBy` are not saved and not in the live run (T-3).
4. `ViewedEpisode` and `ExploredCells` still treat every step as one of the hero (T-3).
5. `RecordingFormat` does not know `enemy`; writing one throws. So `MapDtoValidator` refuses the kind `enemy` with 400 (T-3, T-5).
6. `RecordingFormatTests.EveryKindActionAndResultComesBack` leaves out `Enemy` until format 3 exists (T-3).
7. `FiguresCalculator` leaves out `Caught` (T-4).
8. `OptionsController` (list of outcomes) and `RecordingSettingsDtoValidator` leave out `Caught` (T-5).

No request can have enemies yet, so none of these can be reached from outside.

## Deviations from the plan
- D-4: `EpisodeSetup.Enemies` has the same type as the settings (`EnemySettings`), because in part (a) both would have equal members. Part (b) has to divide them, or put the loaded model next to it like `EpisodeSetup.Model`.
- The error of the sum of steps names `MaxTurns`; those of the enemies' settings `Enemies.Speed`, `Enemies.VisionRadius`, `Enemies.Brain`. Number and distance are `EnemyCount` and `EnemyDistance`, not `enemies.count`: Host must check them itself first (T-5).

## Questions for the architect
1. Chaser, rule 1 without a way: I read the spec so that the place is kept (it did see the hero there) and rule 2 forgets it later if there is still no way. The other reading forgets it at once. They differ only when the hero disappears right after and a way opens. No test fixes either.
2. Retreat of GoRight: the ways of the enemies are counted "through remembered free cells" word for word, so also over the exit, which an enemy cannot enter.

## Timeouts under load
Some concurrency tests of Simulation and page tests of the UI run into their time limits when all six projects run at the same time: in 2 of 6 such runs of this code (one of them next to a second full run). The base commit does the same: 3 of 4 runs failed, partly next to a full run of the new code, with largely the same tests (`ReadersOfALiveRunThatGoesOnGetTheUnionOfTheirStep`, `EndAndStartAtTheSameTimeLeaveNothingOfIt`, `SeriesRunsToCompletedWithEveryResultOnce`). Simulation alone passed 3 of 3. Not changed here.
