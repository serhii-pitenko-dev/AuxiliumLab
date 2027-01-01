# Test report 1

No defect found in production code. All criteria with the method `test` and OC-1 pass. AC-26 (OC-2) is for the Architect, AC-28 for the user. No open findings from earlier rounds. Code under test: 51976ec; the new and changed tests are not committed.

## Coverage
"New" is from this round; the others are from the implementers and were checked against the criterion. IT = `tests/AiSandBox.IntegrationTests` (real Host by HTTP, PostgreSQL, trainer in memory unless said otherwise).

| Criterion | Method | Tests or check | Result |
|---|---|---|---|
| AC-1 | test | New `TrainingRequestTests`: 10 filled forms, switch never on, and a filled table switched off; the requests are compared with `Fixtures/training-requests-0023.txt`, recorded in a clone of 4e9eab5. `TrainingVariantsTests.SwitchedOffTheTableCountsForNothing`, `RowsThatDoNotFitGoWhenTheSwitchGoesOnAgain` | pass |
| AC-2 | test | `TrainingVariantsTests.NumberOfVariantsAddsAndRemovesAtTheEnd`, `TrainingVariantsPageTests` (`RemovedRowGivesTheFieldBack`, `WrongNumberOfVariantsHindersTheStart`), `ExperimentsApiTests.WrongRequestsNameTheirFields`, `LargestExperimentIsAcceptedAndARepeatedOneIs200` | pass |
| AC-3 | test | New `TrainingVariantsTests.ChangeOfWhoLearnsRemovesExactlyWhatDoesNotFit` (5), `ChangeOfTheEnemiesRemovesExactlyWhatDoesNotFit` (4), against a list written from requirement 4. `SettingsAreOfferedWhereTheyHaveAMeaning` | pass |
| AC-4 | test | New IT `ExperimentStartTests.EverySettingIsSavedInItsVariantAndNothingElse`: all columns and stages against an ordinary training with the common settings. `ExperimentRulesTests`, `WholeNumberHasTheLimitsOfItsField` | pass |
| AC-5 | test | New IT `VariantsWithModelsHaveTheirRadius` (both sides, with and without a row for the radius). `CellOfAModelShowsItsRadiusAndIsLocked`, `VariantWithAModelHasTheRadiusOfTheModel`, `CommonRadiusComesBackWhenTheBrainVaries` | pass |
| AC-6 | test | `TrainingVariantsTests.CalculatedValuesAreThoseOfEveryVariant`, `HighestCostOfHitsKnowsAPriceOfZero`, `TypedNumbersMakeTheValueOfTheEnemiesUseless`; new `ValueOfTheEnemiesWithoutEffectHindersTheStart` | pass, with the accepted order of the ranges |
| AC-7 | test | New `StageThatIsWrongForOneVariantHindersTheStart` (4), `TypedNumberTakesThePlaceOfOneThatIsTooHigh`. `ExperimentRulesTests.StagesAreCheckedForEveryVariant`. New IT `RefusedOrFailedStartSavesNothing` | pass |
| AC-8 | test | `EqualValuesAreWarnings`, `EqualVariantsAreAccepted`, `NumbersAndRowsAreChecked` | pass |
| AC-9 | test | New IT `AllVariantsHaveOneSeed`; new `TrainingOverGrpcTests.VariantsGiveTheTrainerWhatTheirOrdinaryTrainingsGiveIt` (equal maps, also in stage 2 after dropped episodes) | pass |
| AC-10 | test | `TrainingVariantsTests.SizeFollowsTheStagesAndTheNumber` | pass |
| AC-11 | test | New IT `VariantsStandTogetherInTheQueue` (10 rounds of 5 starts at once), `RefusedOrFailedStartSavesNothing` (third not valid, names, trainer off, save failing at the third), `OmittedTurnsAreThoseOfTheFirstVariant`, `VariantsWithModelsHaveTheirRadius` (deleted model and one of the other side: 400 at `settings[0].brains[2]`). `ExperimentsApiTests` | pass |
| AC-12 | test | New IT `StartsWithOneKeyAtTheSameTimeMakeOneExperiment` (10 x 8), `RepeatedStartThatFindsTheTrainerOffGetsTheExperiment`, `KeyFindsItsExperimentUntilThatIsDeleted`, `StartWithALostAnswerIsFoundByItsKey`, `SaveThatIsCommittedLateIsSeenByTheNextStart` (6). `CommandSenderTests`, `DoubleClickSendsOneStart`, `UnknownResultLocksTheFormUntilTheSameStartSucceeds` | pass |
| AC-13 | test | `NameHasItsLimits`, `AutomaticNameLeavesOutWhatVaries`, `NameIsThatOfHost`, `NameOfAnExperimentIsShorter`; new IT `RefusedOrFailedStartSavesNothing`, `NameOfAVariantThatIsTakenAtTheLastMomentIsRefused` | pass |
| AC-14 | test | New `TrainingOverGrpcTests.VariantsGiveTheTrainerWhatTheirOrdinaryTrainingsGiveIt`, `VariantsWithMoreEnemiesHaveTheMapsOfTheirOrdinaryTrainings` (scripted gRPC trainer) | pass |
| AC-15 | test | New IT `QueueGoesOnAfterAVariantThatFails`, `RestartFailsTheRunningVariantAndTheNextOneRuns`, `ExperimentsWithEqualPlacesKeepTheirOrders` | pass |
| AC-16 | test | New IT `ExperimentDeletionTests`: `StopKeepsWhatHasEndedAndTheNextOneRuns`, `VariantThatHasEndedByItselfIsKeptByTheStop` (4), `HostThatGoesDownBetweenTheStepsLeavesNothingThatRuns` (2), `LateMessageOfTheTrainerSavesNothing` (2), `StopWithoutAnEndedVariantDeletesTheExperiment` (2), `ExperimentThatIsGoneBeforeTheSecondStepIsDone` (2). Dialogs: `ExperimentPageTests` | pass |
| AC-17 | test | New IT `DeleteRemovesEverythingInEveryState`, `ModelsInUseRefuseTheWholeDeletion`, `OfAPresetAndADeletionAtTheSameMomentOneSucceeds` (both orders), `OfAStartAndADeletionAtTheSameTimeOneSucceeds` (3 x 12 rounds), `DeletionThatIsCommittedLateIsSeenByTheNextCommand` | pass |
| AC-18 | test | New IT `ExperimentGoesWithItsLastTrainingsAtTheSameTime` (16 rounds, also running and waiting ones), `DeletedTrainingsAreAGapAndTheLastOneTakesTheExperiment`, `OthersKeepTheLastNamesOfDeletedVariants` | pass |
| AC-19 | test | New IT `ListAndPageShowTheSameStateInEveryCase` (the 7 cases), `ListIsInPagesWithAStableOrder`. `ExperimentsPageTests` | pass |
| AC-20 | test | `ExperimentTableTests`, `ExperimentPageTests` (order, best), `ExperimentQueryTests.SharesAreExactEnoughToBeCompared` | pass |
| AC-21 | test | `ExperimentTableTests`: `OnlySettingsOfTheGameAreDifferentConditions`, `ValueOfTheEnemiesCountsOnlyWithAnotherNumber`, `RadiusOfAModelCountsAndStandsAtTheBrain` | pass |
| AC-22 | test | `ExperimentQueryTests` (420 s, 360 s, early end, no time), `TimeLeftIsRounded` | pass |
| AC-23 | test | `ChartsOfExperimentTests`, `ExperimentPageTests.ShowCharts...` | pass |
| AC-24 | test | `StartSimilarExperimentTests`. Also once in a clone, not permanent: the form filled from a saved experiment of the real Host and sent to it by the real `ApiClient`; 3 cases (enemies learn against two models with a gap; hero with 5 settings; both in turns with 3). Every setting of every variant was equal | pass |
| AC-25 | test | New IT `ExperimentsMigrationTests`, new fixture `schema-0023.sql`: real migration runner, 1 migration; all rows of trainings, stages, points and models equal before and after; the waiting training runs, the old key gives its training | pass |
| AC-26 | one-off (OC-2) | see below | for the Architect |
| AC-27 | one-off (OC-1) | see below | pass |
| AC-28 | manual | see below | for the user |
| AC-29 | test | `ExperimentPageTests`; new IT `PageAndListAreOfOneMoment`, `QueueGoesOnAfterAVariantThatFails` (never two running in one answer) | pass |

Two checks that new tests find what they are for, in a scratch clone:
- `ExperimentNameTakenException` taken out of the retry: `SaveThatIsCommittedLateIsSeenByTheNextStart("key", "Late", true, 200)` fails (409 instead of 200).
- The page read without its snapshot: `PageAndListAreOfOneMoment` fails (no variants instead of three). The list was not mutated; its counts come from one statement, so this test would hardly show a missing snapshot there.

`ExperimentStartTests` and `ExperimentDeletionTests` ran three times in a row: 48 of 48 passed each time. Afterwards only the snapshot test was changed (the list was added); it ran once alone and once in the affected run. In the rounds of start against deletion both orders occurred (the start was first in 3, 3 and 4 of 12, measured in one run).

## Run of the affected tests
- Base 4e9eab5b9b16a85c4fc12c99db505371aaceb264, commit 51976ecb53eedbb2847c6a44109a8fadf9d26c62 plus the uncommitted test files below.
- `pwsh -NoProfile -File engineering/full-tests.ps1 affected 4e9eab5b9b16a85c4fc12c99db505371aaceb264 -Classes ExperimentStartTests,ExperimentsMigrationTests,ExperimentDeletionTests,TrainingStorageTests,TrainingOverGrpcTests,TrainingPointsStorageTests,SelectedRowsTests,ModelsOfBothSidesTests,PresetStorageTests,TrainedModelTests,MigrationRunnerTests`
- Exit code 0. No test was changed after it.

| Project | Passed | Failed | Skipped |
|---|---|---|---|
| Statistics.UnitTests | 23 | 0 | 0 |
| Decision.UnitTests | 104 | 0 | 0 |
| Integrations.AI.UnitTests | 75 | 0 | 0 |
| Simulation.UnitTests | 1810 | 0 | 0 |
| Host.UnitTests | 638 | 0 | 0 |
| UI.Web.UnitTests | 1432 | 0 | 0 |
| IntegrationTests (the 11 classes) | 164 | 0 | 0 |

Changed or new under `tests/`:
- `AiSandBox.IntegrationTests/`: new `ExperimentTrainer.cs`, `ExperimentStartTests.cs`, `ExperimentDeletionTests.cs`, `ExperimentsMigrationTests.cs`, `Fixtures/schema-0023.sql`; changed `TrainingOverGrpcTests.cs`.
- `AiSandBox.UI.Web.UnitTests/`: new `Features/Training/TrainingRequests.cs`, `Features/Training/TrainingRequestTests.cs`, `Fixtures/training-requests-0023.txt`; changed `Features/Training/TrainingVariantsTests.cs`, `Features/Training/TrainingVariantsPageTests.cs`, `AiSandBox.UI.Web.UnitTests.csproj` (copies the fixture).

## OC-1 (AC-27): pass
Host of 51976ec on a database container of its own, trainer `aisandbox-trainer` as it was (not restarted).
- Experiment 1, reward for the exit 1 and 5, one stage 10x10, 100 episodes: both *Completed*. The page shows 25.7 % and 42.0 % (best), equal to the saved stages (136 and 150 episodes). Saved points 20/68, 15/68 and 20/68, 43/82; Charts shows 29.4 to 22.1 % and 29.4 to 52.4 %.
- Experiment 2, block share 0 and 30 %, 20 turns: one saved point each (16/306 and 5/304); Charts shows one dot each, 5.2 % and 1.6 %. The page has the remark about different conditions.
- No warning or error in the log of Host.

## Open findings from earlier rounds
None, this is round 1.

## New defects
None.

Side note, not a finding of this feature: a *published* Host (`dotnet publish`) answered `/` and the addresses of pages with 404; run from a build in Development it serves them. Not checked at the base commit, cause not examined.

## Environment problems
None that blocks a criterion.

## For the Architect: OC-2 (AC-26)
Everything of mine is stopped: my Hosts, and my database container is removed. The same Host, with an empty database, in Git Bash:

```
S=C:/Users/Serhii/AppData/Local/Temp/claude/s/453316253947/scratchpad
bash $S/start-db.sh      # container auxlab-0022-oc1-db, 127.0.0.1:15470; wait a few seconds
bash $S/start-host.sh    # migrates, then Host in Development from the clone of 51976ec
```

Open http://localhost:5090. Afterwards end Host and run `docker rm -f auxlab-0022-oc1-db`. The random password is in `pw.txt` there, not in the repository; the connection string is set by an environment variable, which wins over the user secrets, so the database `aisandbox` is not used. The folder is temporary. The clone has the code of 51976ec; later fixes are not in it.

Steps of the plan: 10 variants with 5 settings, long names, narrow window, keyboard. Expected: as in AC-26; the UI has no dark theme, so check only that there are no colors of its own.

## Manual checks for the user
| Criterion | Steps | Expected |
|---|---|---|
| AC-28 | New training with *Several variants* on, 3 or 4 variants and two settings; then the page of the experiment | the form is not overloaded, the table is clear |

## OC-2 (Architect, browser, 2027-01-01)
Host of 51976ec on the scratch database with the real trainer, built-in browser, 1280x900 and 600x900, light theme (there is no dark one).

| Step | Observed | Result |
|---|---|---|
| Menu *Training*, *Experiments*, empty list, link *New training* | as expected | pass |
| Switch on, 10 variants, *Add setting* opened and used with Tab, Enter and arrows | focus goes into the menu, arrows move, Enter adds the row, focus returns to the button | pass |
| 5 settings, Tab from variant 1 to 10 | the table scrolls in itself (1632 in 1189 px), the first column stays, the tooltip names setting and variant; the page does not scroll sideways, also at 600 px | pass |
| Shift+Tab back from variant 10 to 2 | the focused cell (x 41 to 153) is completely under the fixed column (to x 233), here the one with the error | **fail, TD-1** |
| Hero speed 99 in variant 2, *Start* | *Must be 1 to 10.* under the cell, `aria-invalid`, nothing is sent | pass |
| Name with 46 characters, *Start 10 trainings* | the page of the experiment opens, 10 trainings in order | pass |
| Table of the page: sorted by keyboard (Enter, Space), 1280 and 600 px | focus is visible, `aria-sort` changes, queued and running ones stay at the end, *38.0% (best)* beside another 38.0%; the table scrolls in itself | pass |
| *Show charts*, *Start similar*, Trainings, Experiments | 8 variants with points, number of the variant in the legend; all 50 cells filled; links and state right | pass |
| Tooltips of seed and success | in the page with the texts of requirements 7 and 17 (`aria-describedby`) | pass |
| Looks | the text *One start seed for all variants* wraps away from the seed to the next line (TD-2); *0 of 10 ended Time left for...* runs together, a trace of 1 px left of the fixed column, *Add setting* stands lower than the field beside it (TD-3) | minor |
