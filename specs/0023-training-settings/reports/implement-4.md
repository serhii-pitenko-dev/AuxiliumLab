# Implement 4: T-10, T-11, T-12

Done: T-10, T-11, T-12 (part D on the server). Nothing is committed.

## Tests

- `full-tests.ps1 affected 61cff9ba -Classes SeriesRecordingsTests,RecordingViewingTests,ModelsOfBothSidesTests,LiveRunTests,DatabaseTemplateTests,MigrationRunnerTests,EnemiesMigrationTests,EnemyWaysMigrationTests,LargerMapsTests,OldSeriesTests,TrainingPhasesMigrationTests,TrainingPointsMigrationTests,TrainingSidesMigrationTests,CollisionsMigrationTests,DiagonalMovementTests,EnemiesTests,VisionTests,SelectedRowsTests,SeriesFiguresTests,SeriesRequestTests,SeriesReadyMapsTests`: exit 0. Passed: Simulation 1684, Host 576, UI 1174, Decision 104, Statistics 23, Integrations.AI 75, integration 147; none failed or skipped. It was the second run: in the first one `SavedRecordingOfVersion1IsAnsweredAndADamagedOneIsAnError` failed, because it still expected the old answer and took version 4 for unknown. Only this test changed between the two runs.
- `check-references.ps1`: exit 0, its table is unchanged. No new package.
- No existing fixture file or pinned hash was changed. New fixture: `tests/Shared/Fixtures/recording-v4.json`.
- No migration was run on the local database.

**Not proven by my tests, left for the tester**
- AC-21 and AC-27 on the real database: a series with a real model and the setting on, resumed, and its model deleted. My integration checks save and read the setting, and cover old rows.
- AC-22 against the stored episodes of before the feature with the setting on. I compare with and without the setting, on the same code; the existing pinned episodes run with it off.
- AC-28 when a series starts from a damaged recording of version 4. I test only the reading.
- AC-29: the second half, that new episodes wait during a held back save. I test that the save starts earlier.
- AC-31 (sizes, memory).

## What was done

**T-10, the numbers and the setting**
- `MoveProbabilities` (nine bytes) goes `ActionDraw.ToPercents` -> `ActorDecision` -> `EpisodeStep`. It is calculated after the draw, from the exact numbers; a half is rounded up. The draw itself is unchanged. Without the setting, or for another brain: null.
- Who asks: a live run always; a series with the setting, only for an episode that has a place for a recording; a training never. A saved live run gets the setting.
- Migration `20270101140913_MoveProbabilities`: `series.recording_with_probabilities`, nullable, then one `UPDATE`: false where `recording_maximum` is there.
- The 16 MB rule needed no change: it adds up the lengths of the serialized recordings.

**T-11, recording and viewing**
- Recording format 4, ready maps stay at 2. Versions 1 to 3 are read with types of their own that do not know the member, so they ignore it whatever it holds.
- `ViewedEpisode` keeps the numbers of the steps per actor, under the same lock as the steps. `ViewedState.Actors` comes from the brains of the live run or series, so it does not depend on the model still being there.

**T-12, API**
- `actor=hero` or `actor=<id>`, `probabilities` in both step DTOs, `actors` in every map answer (`ViewedActorDto`), `recording.withProbabilities` both ways (omitted: false; in answers always true or false).
- Nothing in `src/AiSandBox.UI.Web` was changed.

## Worth knowing

- **Two error codes at the field `actor`**, both 400: text that cannot be an id (`0`, `-1`, `enemy`) is `ValidationFailed` from Host. An id that is no actor of the episode, or that of a block, is `InvalidEpisodeSetup` from Simulation, which alone knows the actors.
- A live run that has no map yet answers an empty page for any id, because the actors are not known yet.
- Each step in memory is some bytes larger also with the setting off, because the nine bytes stand in the step itself. Nothing more is allocated, calculated or saved.
- The UI does not know the new setting before T-15. Until then *Start similar* of a series with it starts one without it.

## Third-party facts

- System.Text.Json (documented, [nullable annotations](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/nullable-annotations)): a missing member is no error, an explicit null for a non-nullable one is; not enforced for generic members. So `Probabilities` is an optional, non-nullable `int[]`, and there are two record types instead of one generic one. Verified by `RecordingFormatTests`.
- EF Core (documented, [complex types](https://learn.microsoft.com/ef/core/modeling/complex-types)): an optional group needs a required property to be told from null. An open report ([efcore#40094](https://github.com/dotnet/efcore/issues/40094)) says the whole group comes back null when one required column is null. So every recording row has to get false. Verified on old rows with the real migration runner and Host (`OldSeriesTests`): recording settings with *off* in the one that records, none in the other. I did not try a row with a null there.

## New tests

- `MoveProbabilitiesTests` (Decision): nine different numbers in another order at every decision; same actions with and without; a draw that would choose another action with the rounded numbers; rounding; other brains have none.
- `RecordedProbabilitiesTests` (Simulation): who asks; the saved JSON with and without; live run and its saved series step by step; the bytes of AC-29.
- `RecordingFormatTests`, `SavedFormatTests`: written form, 13 damaged forms, versions 1 to 3 with the member, the file of version 4.
- `EnemyViewTests`: list of the actors, steps of each one, an actor that never moves, unknown ids and a block, reading while steps are added.
- `TrainedModelEpisodeTests.EpisodesAreTheSameWithProbabilities`: a real ONNX model for the hero, the enemies and both, several episodes at once.
- `EnemiesApiTests`, `SeriesMapsApiTests`, `ResultsApiTests`: the API.

## Existing tests that were adapted

| Test | Change | Reason |
|---|---|---|
| `ViewedEpisodeTests`, `EnemyViewTests`, `ExploredCellsTests`, `EnemyMapsAndSightTests` | brains in the constructor; `Actor` instead of `OnlyHero` | new parameters, replaced member |
| `InMemorySeriesStore`, `RecordingKeeperTests`, `VisionApiTests`, `ResultsApiTests` | brains in the recording | new parameters |
| `SeriesBrain` (test helper) | can give probabilities | new tests |
| `SeriesRecordingTests` | version 4, also in the name of a test | new format version |
| `RecordingFormatTests` | unknown version is 5 instead of 4; version 4 added to the read ones and to those a ready map does not have | new format version |
| `EpisodeStateTests.SessionGetsActorsBrainsSeedRadiusAndSpeedButNotTheMap` | `WithProbabilities` in the expected setup | new member |
| `LiveRunTests` (Simulation and integration) | a saved live run has the setting on | requirement 20 |
| `EnemiesApiTests.RangeOfStepsThatIsNotValidIsRejected` | `actor=1` replaced by `0`, `-1`, `1.5` and a number that is too large | an id is valid now |
| `ResultsApiTests` | `probabilities`, `actors`, `withProbabilities` in the expected JSON; the hero has a model | new members |
| `SeriesMapsApiTests` | the setting is sent and passed on; a wrong value is refused | new setting |
| `TrainedModelEpisodeTests` | its listener keeps the steps instead of only the actions | new test |
| `TestEpisode`, `LongWayEpisode`, `RingEpisode`, `MapViewTests`, `TrailDrawingTests` (UI) | `EnemyView` and `Actors` in `ViewedMapDto` | required parameters |
| `DiagonalMovementTests`, `EnemiesTests`, `VisionTests` | version 4 | new format version |
| `SeriesRecordingsTests.SavedRecordingOfVersion1IsAnsweredAndADamagedOneIsAnError` | unknown version is 5; steps in the answer have `probabilities` null | new version and member |
| `SeriesRecordingsTests.EveryLimitOfTheFilterIsSavedAndNothingOutsideIs` | one filter with the setting; omitted is answered as false | new setting |
| `DatabaseTemplateTests`, `MigrationRunnerTests`, `OldSeriesTests`, `EnemiesMigrationTests`, `EnemyWaysMigrationTests`, `LargerMapsTests`, `TrainingPhasesMigrationTests`, `TrainingPointsMigrationTests`, `TrainingSidesMigrationTests` | number of migrations + 1 | new migration |
| `SavedRows`, `OldSeriesTests`, `EnemiesMigrationTests`, `TrainingPhasesMigrationTests`, `TrainingPointsMigrationTests`, `TrainingSidesMigrationTests` | inserted series have the column; it is left out of the comparison of old rows | new column |
| `OldSeriesTests` | also checks the setting of old rows, in the database and in the answer | proof of the migration |

## Deviations and decisions

- `StepRange.Hero` is the id 0 and stands for the hero. Host does not know the real id of the hero, and real ids start at 1. So `StepRange` has the one member `Actor`, as the plan says.
- `EnemyView` in `ViewedMapDto` lost its default value, because the new required `Actors` comes after it.
- I changed and extended integration tests, although they belong to the tester: needed for the new version and column, and as proof of the migration.

## Files

- New: `Contracts/MoveProbabilities.cs`, `Contracts/EpisodeActor.cs` (Simulation), `ViewedActorDto.cs` (Api.Dtos), the migration with its designer file, `MoveProbabilitiesTests.cs`, `RecordedProbabilitiesTests.cs`, `recording-v4.json`.
- Changed, Simulation: `ActorDecision`, `DecisionSetup`, `EpisodeSetup`, `EpisodeStep`, `RecordingSettings`, `StepRange`, `ViewedStep`, `ViewedState`, `Recording`, `EpisodeRunner`, `Episode`, `SeriesRun`, `LiveRunKeeper`, `SaveLiveRunHandler`, `RecordingKeeper`, `GetRecordingHandler`, `IGetRecordingReader`, `SeriesReader`, `SeriesMapping`, `RecordingFormat`, `ViewedEpisode`; only comments in `IGetLiveRunSteps`, `IGetRecordingSteps`, `InvalidEpisodeSetupException`.
- Changed, other projects: `DecisionService`, `TrainedModelDecisionMaker`, `ActionDraw` (Decision); `ViewedStepDto`, `RecordedStepDto`, `ViewedMapDto`, `RecordingSettingsDto`, `StepRangeDto` (Api.Dtos); `StepMapping`, `RecordingMapping`, `StepRangeDtoValidator` (Host); the model snapshot (Migrations).

## Open questions

- None.
