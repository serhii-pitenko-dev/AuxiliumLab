# Test round 1, slice 3: part D and *Last*

Tested: commit `f76e338` plus the uncommitted test files listed below. No production code changed. Parts T, A, B and C are in `test-1a.md` and `test-1b.md`.

**Result: every [test] criterion of TT-7 to TT-9 passes. No defect found, so there is no TD-4.** The full run was not started. AC-41 and AC-52 are open for the Architect, AC-13, 26, 43 and 54 for the user. One sentence of AC-53 and requirement 42 can be read in two ways, see *For the Architect*.

## Coverage
*New* marks tests of this slice; the others existed and passed in the affected run.

| Criterion | Method | Tests | Result |
|---|---|---|---|
| AC-12 | test | `LearningPaceTests`; `TrainingTimeLeftTests`, new there `BothSidesLearningInOneAnswerCountOnce` and `EnemiesThatLearnAloneAndAnEarlyEnd` | pass |
| AC-17 | test | `PointRecorderTests` (5 of 100 by hand); `TrainingBySpecTests`, whose points now have independently calculated collisions | pass |
| AC-18 | test | `EnemyTrainingRulesTests`; `TrainingBySpecTests`, extended in the same way for the latest 1,000 episodes | pass |
| AC-19 to 21 | test | `EpisodeRulesTests`, `EnemyEpisodeTests`; new `TrainedModelTests.CollisionsOfScriptedEpisodesAreThoseCountedByHand` (2 of 3, 1 of 3, 1 of 6, real Host) | pass |
| AC-22 | test | `SeriesFiguresTests`, `FigureTextsTests`; new `CollisionsOnAllPagesTests` (table, panel, comparison, chart of runs, page of a training) | pass |
| AC-23 | test | new `CollisionsMigrationTests`; `SeriesFiguresTests`, `TrainingPointsMigrationTests`; new `CollisionsOnAllPagesTests.OldStageHasADashAndTheReason` | pass |
| AC-24 | test | `ChartsChoiceTests.CollisionsHaveALineOrAReason` | pass |
| AC-25 | test | stored reference episodes, files unchanged since `24bf1a2`; second part: see below | pass |
| AC-40 | test | new `SettingsOfPagesTests` (New training in 4 modes, Run, Start series); `SettingTextsTests` | pass |
| AC-42 | test | new `TrainingPageTests.LearningParametersHaveTheirTextsAndAnUnknownOneHasNone` | pass |
| AC-44 | test | new `NamesOfPagesTests`; `ModelChoiceTests`, `SettingTextsTests`, `ChartsRunsTests` | pass |
| AC-53 | test | new `SettingsOfPagesTests` (ranges, errors, reason of a locked field, names) | pass |
| AC-41, AC-52 | one-off (OC-6) | browser | for the Architect |
| AC-13, 26, 43, 54 | manual | | for the user |

## The places that were not checked before
- **AC-25, second part.** I took a hash of everything that Host sends to the scripted trainer (who decides, inputs, rewards, ends), in a scratch clone at `24bf1a2`. The current code gives the same hash in all 9 trainings: 8 with enemies in every mode, and one without enemies. The hashes are now stored in `TrainingBySpecTests` and `TrainingOverGrpcTests`.
- **AC-17 and AC-18.** `PointsBySpec` no longer leaves the collisions out. They are calculated a second time from the text of the spec and are equal in every point and stage of the 8 trainings, also where nobody who learns has decided. One of the 8 is new: a hero with radius 1, which walks into enemies that it does not see.
- **AC-12.** Both sides learn in the same answer (message 2,048) and it counts once: after two answers, so four learnings of a side, it is still not known; after the third the numbers are those by hand. Whole runs with enemies are played to their end, with *finishing*, the change of the stage, an early end with a stage that waits for ever, and a queued training.
- **Requirement 9.** Only the calculation and the states are tested. There are no new tests of the wording or the place.
- **Texts of requirement 34 (one-off).** A script compared all 63 rows of the tables with `SettingTexts.cs`. All are the same word for word; the 1,000 of the threshold comes from the options. Distance (diagonal is 1), threshold and -1 agree with the code.

## The three open questions of implement-9
1. *Keep* and *switch off Keep my name*: no defect, requirement 7 prescribes this error and requirement 42 the short label.
2. Two tooltips when the focus is on one field and the mouse on another: no defect, requirement 33 opens the tooltip for both, and *never two* is about the one of the browser on the same field.
3. Switches of Start series about 12 px further right: no defect, the spec says nothing about it.

## Do the tests notice errors
One error at a time in the production code of a scratch clone. All five were noticed:

| Error | Failed |
|---|---|
| Two sides in one answer count twice | `BothSidesLearningInOneAnswerCountOnce` |
| Next stage missing in the waiting episodes | all 3 tests of `TrainingTimeLeftTests` |
| Old steps of enemies in the share of a series | `CollisionsMigrationTests` |
| An enemy that is not seen counts | `CollisionsOfScriptedEpisodesAreThoseCountedByHand` |
| Collisions of episodes before the latest 1,000 stay | `TrainingBySpecTests.HeroLearns`, both cases |

No errors were planted for the UI tests or for the hashes of AC-25.

The tests of the time left passed 5 of 5 times while the heavy tests ran at the same time.

## Run of the affected tests
- Base `0fb5935`, HEAD `f76e338` with the test files below, uncommitted.
- `pwsh -NoProfile -File engineering/full-tests.ps1 affected 0fb5935 -Classes CollisionsMigrationTests,SeriesFiguresTests,TrainingPointsStorageTests,TrainedModelTests,TrainingOverGrpcTests,TrainingBySpecTests`
- **Exit code 0.** Since this base only tests have changed, so the script chose four projects.

| Project | Passed | Failed | Skipped |
|---|---|---|---|
| Simulation.UnitTests | 1,597 | 0 | 0 |
| UI.Web.UnitTests | 1,083 | 0 | 0 |
| IntegrationTests (5 classes) | 56 | 0 | 0 |
| Heavy.IntegrationTests (1 class) | 8 | 0 | 0 |
| **Together** | **2,744** | **0** | **0** |

Test files, all under `tests/`:
- New: `AiSandBox.IntegrationTests/CollisionsMigrationTests.cs`, `Shared/Integration/MessagesHash.cs`, `AiSandBox.UI.Web.UnitTests/Features/EpisodeForms/{NamesOfPagesTests,SettingsOfPagesTests}.cs`, `AiSandBox.UI.Web.UnitTests/Features/Statistics/Charts/CollisionsOnAllPagesTests.cs`.
- Changed: `AiSandBox.Heavy.IntegrationTests/{PointsBySpec,TrainingBySpec,TrainingBySpecTests}.cs`, `AiSandBox.IntegrationTests/{TrainedModelTests,TrainingOverGrpcTests}.cs`, `AiSandBox.Simulation.UnitTests/TrainingTimeLeftTests.cs`, `AiSandBox.UI.Web.UnitTests/Features/Training/TrainingPageTests.cs`.

## Open findings of earlier rounds
TD-1, TD-2, TD-3: fixed.

## New findings
None.

## Environment problems
None. The tests used only their own containers.

## For the Architect
- **A question about the spec, not a defect.** In the table of the stages of New training the range is always shown under the field, as before the feature. Requirement 42 says that this table keeps its layout; AC-53 says that in New training a range is shown only with the focus. I followed requirement 42, and the test asks for the focus only outside the table. If AC-53 is meant for the table too, it is a defect.
- **OC-6, AC-41 and AC-52:** Host of the branch on a scratch database, browser at 1700 x 950 and 1000 px.
  - AC-41: rest the mouse on fields and go through them with Tab, also locked ones. Expected: exactly one tooltip, not over the field or its open list, gone afterwards, none of the browser. Look also at questions 2 and 3 above. `implement-9.md` says that its full check of the tooltips was before the last change (`hidden`).
  - AC-52: New training in all four modes with enemies and for *Hero* also without, with the longest automatic name and the largest values. Expected: every row of requirement 42 is one line at 1700 px, nothing overlaps or is cut without a tooltip; at 1000 px every field can be reached and no label is parted from its field.
- The files of feature 0023 and the other changed files outside `tests/` were not touched. Nothing is committed.

## Manual checks for the user
| Criterion | Steps | Expected |
|---|---|---|
| AC-13 | page of a running training | the time left is clear (the rest is in `test-1b.md`) |
| AC-26 | *Series figures*, charts of runs and trainings, page of a training with enemies | the three figures are clear |
| AC-43 | read the tooltips in New training, Run, Start series | every setting is clear, above all the distance at the start and the vision radius |
| AC-54 | set up a training with and without enemies | the form is compact and clear |

## OC-6, browser check of the Architect (2026-12-31)
Host of commit 4fede78 on a scratch database (container removed afterwards), Chromium, 1700 x 950 and 1000 x 950 px.

| AC | Observed | Result |
|---|---|---|
| AC-11 | *Save as preset* is at *Preset*, a clear gap before *Brain*; the list of presets has choose and delete per line; Escape gives the focus back to *Preset*. Run: two lines, and one for the enemies. Start series: a row is one line, and one for the enemies, also with its own seed and *Record episodes*. Four rows were shown only with enemies, which needs scrolling (1,226 px); that four rows without enemies fit is calculated from the height of one row, not seen | pass |
| AC-35 | layout as above; the number is in the value field (`= 3`) in Run and Start series, in the column *Enemies* of the stages in New training | pass |
| AC-41 | with the keyboard exactly one tooltip in 18 places of Run, 40 of New training, 24 of Start series (first row), none over its field or outside the window, none left open; the two locked pace fields also with Tab. With the mouse tried in three places, one of them locked. An open list has no tooltip. No tooltip of the browser on a setting | pass, with TD-4 |
| AC-52 | New training, four modes with enemies: every row on one line, no overlap; cut is only the seed of 19 digits, whole in the tooltip. *Hero* without enemies seen with the default values. 1000 px (*Both at once*): rows wrap, every label stays with its field. The longest possible name (39 characters) was not tried here, see `implement-9.md` | pass |

**TD-4, minor:** a tooltip with a long text is as wide as the window (seen: *Min distance to hero at start*, New training, 1700 px) and hides the whole row above. `app.css` wants 26rem for `.setting-tooltip`, but MudBlazor writes `max-width: none` as an inline style, which wins.

Remark: with the focus on one field and the mouse on another two tooltips are open and can overlap. The spec asks for both.
