# Implementation report 1: 0015-larger-maps

## Done
- **T-1** (D-1, D-2). `EpisodeLimits.MaxWidth` 150; `ModelInput.SizeUnit` 100, version 1 unchanged. No other place in Simulation, Decision or the UI used 100 as a unit or buffer size. The limit of a ready map follows (15,000 objects).
- **T-2** (D-3 to D-6, D-15). `TrainingStageSettings(Width, Height, Episodes, MaxTurns)`; new `ProposedStages`; the validator checks the common settings first, then the stages (number, rows, turns x speed); largest stage in `Training`; lines of the log with number, width and height.
- **T-3** (D-9). Migration `20261225172327_TrainingStageSize`.
- **T-4** (D-5, D-7, D-8). DTOs, validators, options, `GET /api/trainings/proposed-stages`.
- **T-5** (D-10). `MIN_INPUT` 0 and `MAX_INPUT` 1.5 in `ml/trainer/games.py`, one new test.
- **T-6** (D-11 to D-14). Form *New training*.
- **T-7** (D-15). `TrainingTexts.GetStage` (`2. 50x10`) and `GetSize` (`50x10`), used on the page of a training, in the list and in the error; *Largest map* is gone from the settings.

New files: `ProposedStages.cs` (Simulation), `ProposedStageDto.cs`, `ProposedStagesQueryDto.cs` (Api.Dtos), `ProposedStagesQueryDtoValidator.cs` (Host), the migration, `ProposedStagesTests.cs`.

## Checks
- Build without errors or warnings, reference checker green.
- All unit test projects pass: 2,364 tests. After that run only the margins of the row *Propose stages* and line endings changed; build and the tests of the form were repeated.
- Integration tests, only the classes of trainings, models, restart, ready maps and the migration runner: 43 of 45 passed. The two others expected 7 migrations; now 8, and the class passes (6 tests). The rest was not run.
- `ml/tests` in an image with its own tag: 20 passed.
- Migration in a PostgreSQL container of its own, with trainings of 10 and 3 stages inserted by SQL: up, down and up again. Only `side` and `largest_map` changed, compared row by row; no default stays on the new columns. Inserted were only waiting and running ones, without models: AC-8 is still open for the tester.
- *New training* was looked at in headless Edge at 1700 px, only as it opens. Clicks are covered by bUnit only. The margins were corrected after the picture and not looked at again.
- Image and container are removed. The Compose database and the image `aisandbox-trainer` were not touched.

## Deviations from the plan
- D-4: the validator of Host does not use `ProposedStages`. Turns that Host fills in always fit the limit, so only given turns are checked against the speed.
- D-9: `side` is renamed to `width` instead of copied and dropped; `height` is filled by SQL. The result is the same.
- D-14: the page shows its loading text until options and first stages are both there, instead of a form with a locked empty table. *Start* is disabled meanwhile; the options are not read again when only the stages failed.

## Choices the plan left open
- All wrong stages are named in one answer. With the pattern of the other lists (`Cascade(Stop)` on `RuleForEach`) only the first one would be.
- During a proposal the whole form is locked, not only the table, its button and *Start*.
- A failed proposal is shown as an alert at the fields, not as a notification. Like every read it is first tried again after 1, 2 and 4 seconds when the server is not available.
- The page has two `MudForm`s, because the size for the proposal stands between them and must not belong to either. `StartAsync` and every change check both.
- Labels: `Width of stage 2`, `Height of ...`, `Episodes of ...`, `Turns of ...`; icon buttons `Add below stage 2`, `Remove stage 2`; fields of the proposal `Width`, `Height`.
- Summary of a running training: "Running: the model learns in stage 2. 20x20 now. The training has 3 stages."
- A failure before the first stage has its own line in the log, "before the first stage". The line about an accepted training lists its stages as `1. 10x10 (10000 episodes, 200 turns)`.

## Existing tests with changed expectations
- Width above the limit is 151 instead of 101, and 15,001 objects instead of 10,001, where the old values are valid now.
- `StartTrainingPageTests`: the tests of the largest map and of hidden stages (spec 0010, AC-10) are replaced, because there are no hidden stages any more.
- `TrainingRulesTests`, `TrainingsApiTests`, `OptionsApiTests`: the new contracts.

## For the tester
- `FakeApi.ProposedStages` answers with the stages of 30x30 by default and records `propose 50x10 3`.
- The new tests of the implementer cover parts of AC-5, AC-6, AC-9 and AC-13. There is no new test for the lines of the log (AC-10).

## For the architect
- No blockers, no open questions. No rule file in `.claude/rules/` was found to be wrong.
