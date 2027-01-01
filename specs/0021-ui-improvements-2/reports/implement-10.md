# Implement 10: T-20, T-21, T-22 (TD-4)

All three tasks are done. Nothing is committed. `state.md` is not changed (TD-4 is still *open* there).

## Done
- **T-20, average time per episode**: calculated in one place (`EpisodeTime.GetSeconds`) from the ticks of the running time, for stage, training and series; null without an ended episode. No migration. Shown in the column *Time per episode*, in the settings of a training and in *Series figures* (`0.0123 s with 12 threads`), each with the tooltip of requirement 43.
- **T-21, time left**: column *Time left* per stage. The time of the training is in the heading: `Time left for the whole training: roughly 1 h 25 min.` In the last stage the heading and the column have the same number. The grey line is gone; it had no css. The tooltip is at the head of the column and at the time in the heading (`SettingName`, `SettingHelp`), with mouse and keyboard.
- **T-22, TD-4**: a tooltip of a setting is at most 26rem wide and wraps.

## TD-4, cause
Verified in the script of MudBlazor 9.17.0 that the project uses: when it places a popover it sets `max-width: none` inline on that element. So neither a class nor the parameter `Style` of the tooltip can limit it. The width is now on our own element inside `TooltipContent`, without `!important`.

## Files
- Simulation: new `Application/Queries/EpisodeTime.cs`; `SavedSeries.cs`, `SavedTraining.cs`, `LearningPace.cs`, contracts `TimeLeft`, `SeriesProgress`, `TrainingProgress`, `TrainingStageProgress`.
- Api.Dtos: `SeriesDto`, `TimeLeftDto`, `TrainingDto`, `TrainingStageDto`. Host: `SeriesMapping.cs`, `TrainingMapping.cs`.
- UI.Web: new `Features/Statistics/EpisodeTimeTexts.cs`; `FiguresPanel.razor`, `StageProgress.razor`, `TrainingPage.razor`, `TimeLeftText.cs`, `TrainingTexts.cs`, `SettingHelp.razor`, `Format.cs`, `app.css`.
- Tests: new `SavedTrainingTests.cs`; new cases in `SavedSeriesTests`, `FormatTests`, `TimeLeftTextTests`, `SeriesFiguresPageTests`, `TrainingPageTests`; adapted `LearningPaceTests`, `TrainingTimeLeftTests`, `TrainingsApiTests`, `ResultsApiTests`, `TestResults.cs`, `TestData.cs`.

## Runs
| Run | Result |
|---|---|
| `AiSandBox.Simulation.UnitTests` | 1602 of 1602 passed |
| `AiSandBox.Host.UnitTests` | 553 of 553 passed |
| `AiSandBox.Statistics.UnitTests` | 23 of 23 passed |
| `AiSandBox.UI.Web.UnitTests` | 1106 of 1106 passed (first run: 2 failed, both expectations of tests) |
| `dotnet build`, `check-references.ps1` | 0 warnings, 0 errors; exit code 0 |

After the first three only UI.Web and its tests were changed. Integration tests and `full-tests.ps1` (also `affected`) were not run, as the task says; the integration test projects compile.

## Seen in headless Edge
Fake data for the training and the series, everything else from an own Host without a database; all stopped again.
- **Page of a training with enemies, 5 stages, 1700 px**: nothing is cut, neither the page nor the table scrolls sideways. At 1280 px the page does not scroll, but the table does inside its frame (1354 of 1220 px).
- **Tooltips there**: at the time in the heading and both heads of the columns, with mouse and Tab, 432 px wide, not over their text.
- **New training**: with Tab without enemies at 1700 and 1000 px (50 stops each), and with the mouse with enemies at 1700 px (20 fields, among them *Min distance to hero at start*): one tooltip, at most 432 px, never over its field or outside the window.
- **Series figures**: value and tooltip as in the spec.

## Deviations
1. New field `usedThreads` in `SeriesDto` (from the column that exists). `threads` falls back to the requested number, which would be wrong for a series that was resumed and has not run again: its last number of threads is not kept, so only the time is shown.
2. The two new cells do not wrap. Otherwise the unit stood alone in a second line at 1700 px. This is the reason for most of the width at 1280 px.

## Decisions on open wording
- Three significant digits keep their zeros: `1.50 s`, `0.00100 s`. 59.95 s and more is `1 min 0 s`. From 1 minute on parts of a second are cut, as in the running time.
- A time below 1 minute is `less than a minute` for the running stage and `roughly less than a minute` for the others, as before.
- When the training is not running, the tooltip of the column says *Shown only while the training is running.*

## Open questions
1. **Resumed series with failed episodes.** *Resume* sets the number of failed episodes to 0 (they are played again), but their time stays in the running time. Requirement 43 wants the episodes of all runs; those are not saved, so the average is a bit too high for such a series. Correcting it needs a new column. Accept it?
2. The tooltips of the figures (`FigureName`, for example *Walked into an enemy*) are plain MudBlazor tooltips without a limit of the width. They are not part of TD-4 and not changed. Should they get the same limit?
