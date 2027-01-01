# 0022 implement-6: T-11, T-12 and T-13

Done: T-11 (page of an experiment), T-12 (charts with several trainings), T-13 (*Start similar* of an experiment). Nothing is committed. No blockers. Two readings of the spec need a look (below).

## Checks
| Check | Result |
|---|---|
| `full-tests.ps1 affected 4e9eab5... -Classes TrainingStorageTests` | exit code 0: Simulation 1810, UI 1413, Host 638, Decision 104, Integrations.AI 75, Statistics 23, integration 16 |
| All UI unit tests again after the last change of the code | 1415 passed |
| `engineering/check-references.ps1` | exit code 0, table not changed |

The affected run was **before** the last edits: one line in `ExperimentPage.razor` (see "A defect found"), one more test method with two cases, and line breaks in tests. After them only the UI tests and the reference check were run again; the other projects do not use the UI.

56 new test cases in four classes: `ExperimentTableTests` (21), `ExperimentPageTests` (24), `ChartsOfExperimentTests` (4), `StartSimilarExperimentTests` (7). **No existing test was edited.**

## What was done
### T-11, page of an experiment
- Everything comes from one answer. State, counts, time left and `gameSettings` are taken from it. Sorting, best and remarks are in `ExperimentTable` and `ExperimentTexts`, without a page.
- **Order**: the chosen column and direction stay when a read brings new data, and go back to the start for another experiment.
- **Best**: exact shares as doubles are enough, no counts are needed in `TrainingStageDto` (the plan asked to check this). Different fractions with up to 1,000 episodes differ by at least 1/1,000,000, and equal fractions give equal doubles. Shown in bold with the word *(best)*.
- **Different conditions**: the saved values of the remaining variants are compared; for the enemies their number in every stage, for a side with varying brains also the radius.
- **Stop and delete**: the buttons stay locked until the page has read what is there after the command. This is kept per experiment, so a command of one does not lock or move the page of another.
- After a *Stop* that leaves nothing the page says that no variant had ended, without an error.

### T-12, charts
- `training` can stand in the address several times, up to the 10 of the page, in that order. The number of the variant comes from the saved number: *Trial v2, variant 10, id 21*. Only the name is shortened in the legend, never the number.

### T-13, Start similar
- `TrainingForm.FillWith(ExperimentDto)` fills from the first remaining variant, then the table. No proposal is asked for, so the stages with typed numbers stay, and the row of the enemies stays at the next change.
- A deleted model leaves only its cell empty, with a remark such as *Variant 1: The model Scout of the hero is deleted. Choose another brain.*

## A defect found while testing
After the question of *Stop* or *Delete* the buttons still looked enabled until the command had ended. A second click already sent nothing. They are now redrawn at once, and a test covers it.

## Readings of the spec to confirm
1. **Steps to the exit sort like the success**: completed variants first, by finished stages, the others at the end in both directions. Requirement 18 says this only for the success, but steps of different stages cannot be compared either.
2. **First click on a header**: success and stages begin with the largest value, all other columns with the smallest. A second click reverses. In the reversed order of the success the variants with fewer stages come first.

## Other choices
- Two different models count as different conditions also with the same name and radius: the brain of the opponent is a setting of the game.
- When brains vary, *Common settings* shows the radius as *7 cells, without a model*, and leaves it out when all remaining variants have a model. The radius of a model stands under its brain in the table.
- In the common stages a number that varies is a range (*3 to 9*).
- A variant without points is not passed to *Show charts*.

## Deviations
- **No `MudTable` sorting.** The documented way is `MudTableSortLabel` in `MudTable` (official example *TableSortingExample*, read for 9.17.0). Its source renders a `span` with only a click handler: no focus, no keys, no `aria-sort`. It also sorts by one key and reverses it, so rows cannot stay at the end in both directions. Instead: `MudSimpleTable`, as on other pages, with real buttons in the headers (`SortHeader.razor`) and the order in `ExperimentTable`.
- No own dialogs: the existing `ConfirmDialog` with texts from `ExperimentTexts`.
- `Routes.cs`, `ChartTexts.cs` and `LineTooltip.cs` needed no change.
- More files than named in the plan, see below. `VaryingField.cs` and `VariantTable.cs` of T-9 got small additions.

## What the tests do not prove yet
- **Nothing was looked at in a browser** (OC-2): scrolling of the table in itself, its fixed first column, narrow windows, the look of the sort buttons. The tests show that the headers are buttons with `aria-sort`, not real key presses.
- **No real Host**: all answers are made by the tests. That the time left is 420 s and 360 s is calculated in Simulation; here only its rounding is tested.
- AC-16 and AC-17 are tested only for what the page shows and sends. AC-24 compares the sent request with the experiment; no second experiment was started from it.
- AC-24 "also after the table was sorted": not tested in one go. The link has only the id, and the form reads the experiment itself.
- A model that Host refuses only at the start was not tested for a form filled from an experiment.

## Files
New in `src/AiSandBox.UI.Web/`: `Api/ExperimentStates.cs`; `Features/Training/SavedSettings.cs`; `Features/Training/Experiments/`: `ExperimentPage.razor`, `ExperimentTable.cs`, `ExperimentColumn.cs`, `SortHeader.razor`, `CommonStages.razor`.

Changed there: `Features/Training/Experiments/ExperimentTexts.cs`; `Features/Training/Details/TimeLeftText.cs`; `Features/Training/Start/`: `StartTrainingPage.razor`, `TrainingForm.cs`, `VariantTable.cs`, `VaryingField.cs`; `Features/EpisodeForms/`: `FormSource.cs`, `FilledFormPage.cs`; `Features/Statistics/Charts/`: `ChartsPage.razor`, `ChartsView.razor`, `Trainings/ShownTraining.cs`, `Trainings/TrainingSet.cs`, `Trainings/ChartLine.cs`, `Trainings/TrainingCharts.razor`; `wwwroot/css/app.css`.

New in `tests/AiSandBox.UI.Web.UnitTests/Features/`: `Training/ExperimentData.cs`, `Training/ExperimentTableTests.cs`, `Training/ExperimentPageTests.cs`, `Training/StartSimilarExperimentTests.cs`, `Statistics/Charts/ChartsOfExperimentTests.cs`.
