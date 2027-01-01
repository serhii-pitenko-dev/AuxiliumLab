# Implement 9: T-17, T-18, T-19

All three tasks are done. Nothing is committed.

## Done
- **T-17**: every label and explanation stands once, in `SettingTexts`; the words for modes, brains and ways stand once, in `NameTexts`. Forms, lists, charts and the learning parameters of a training use them. `SettingHelp` shows the tooltip with the mouse and with the focus of the keyboard. Screen readers get the explanation as the description of the field. A locked field gets the focus on an overlay, so its tooltip can be reached too. An unknown learning parameter has no tooltip.
- **T-18**: New training has its labels to the left of the values, in rows as in the drawing. The table of the stages keeps its layout.
- **T-19**: glossary (setting of the enemies with its four ways, blocked step, walked into an enemy, in each other's way), `overview.md`, and the exception for `EnemyAmount` and `EnemyWay` in `shared-kernel.md` and `frontend.md`. No edit was denied. No other rule names the number of enemies.

## Files
In `D:\Development\AiProjects\AuxiliumLab`:
- `src\AiSandBox.UI.Web\Features\EpisodeForms\`: new `SettingText.cs`, `SettingTexts.cs`, `NameTexts.cs`, `FieldLayout.cs`, `SettingHelp.razor`, `SettingName.razor`, `SwitchField.razor`; `CompactField.razor` renamed to `FieldPlace.razor` (the rename is staged); changed `BrainField`, `EnemyWayField`, `EnemyValueField`, `EpisodeSettingsFields`, `LimitedNumberField`, `PresetField`, `SeedField` (razor), `EnemyAmounts.cs`, `SideBrains.cs`.
- Other files of `src\AiSandBox.UI.Web\`: `Features\Sandbox\Player\PaceFields.razor`, `PlayerControls.razor`; `Features\Sandbox\Run\RunPage.razor`; `Features\Series\SeriesTexts.cs`; `Features\Series\Start\BatchRowCard.razor`, `BatchSettings.razor`, `PathField.razor`; `Features\Statistics\Charts\Runs\BrainPair.cs`; `Features\Training\TrainingTexts.cs`, `Details\TrainingPage.razor`, `Start\RewardField.razor`, `Start\StartTrainingPage.razor`; `Shell\LabeledValues.razor`; `wwwroot\css\app.css`.
- `src\AiSandBox.Api.Dtos\TrainingOptionsDto.cs`, `src\AiSandBox.Host\Controllers\OptionsController.cs`.
- `docs\architecture\glossary.md`, `docs\architecture\overview.md`, `.claude\rules\shared-kernel.md`, `.claude\rules\frontend.md`.
- Tests: new `tests\AiSandBox.UI.Web.UnitTests\Features\EpisodeForms\SettingTextsTests.cs`; adapted 9 test classes, `PageParts.cs`, `TestData.cs`, `UiTestContext.cs` there, and `tests\AiSandBox.Host.UnitTests\OptionsApiTests.cs`.

## Runs
| Run | Result |
|---|---|
| `AiSandBox.UI.Web.UnitTests` | 991 of 991 passed |
| `AiSandBox.Host.UnitTests` | 553 of 553 passed |
| `dotnet build` of the solution | 0 warnings, 0 errors |
| `engineering/check-references.ps1` | exit code 0 |

- `state.md` says since today that no test run may start until the user says so, for the affected tests and the measurements. I read this only after my runs; they were the two projects that the task named. I started none after it.
- One test process at a time. `full-tests.ps1` and the integration tests were not run. `LeavingAsksWhileTheStartIsNotConfirmed` did not fail.
- The first run after the change had 64 failures in UI.Web. The causes were in the tests: they expected the old names, the old `title` attribute, or found fields by the old label. I changed those expectations. Two of the Host tests compare the whole answer of `/api/options` and got the new field.

## Seen in headless Edge (fake API, no Host)
- **New training, 1700 px**, all four modes, with a scrollbar: the settings are one row, the settings of the enemies a second one, each group of rewards one row, the line above the stages one row. No label is cut or overlaps. The name `PPO enemies 150x100 b50 r10 s10 e49.99%` fits. A seed of 20 characters is cut in the field; its tooltip is given the whole number.
- **New training, 1000 px**: the rows wrap, and the page does not scroll sideways.
- **Errors in New training** (six at once): no field moved.
- **Start series, 1700 px**, row with its own seed and Record episodes on: all fields of the row are on one line, the enemies on the second. With errors no field moved; only the input of the value of the enemies got 8 px narrower, because the number next to it changed.
- **Run**: two lines and the line of the enemies.
- **Tooltips**: on Run (also with the pace locked), Start series and New training, every setting showed exactly one tooltip with the mouse (18, 18, 25 and 24 places) and with Tab (18, 18, 25 and 36). None covered its own field or left the window. With the list of Brain open there was none.
- **Page of a training**: tooltips on the known learning parameters, none on an unknown one.

After this check of the tooltips I changed one thing: the text for screen readers is now `hidden` instead of only invisible, so that the head of a column is not read with its whole explanation. The later pictures and all tests are with that change, the full check of the tooltips is not. No real screen reader was used.

## Deviations
1. New field `latestEpisodes` in `/api/options` (1,000, from `TrainingLimits`): the text of the threshold needs the number, and it may not be typed a second time.
2. `FieldPlace` with a layout *Row* instead of a separate `RowField`: hint, error and tooltip are the same for all layouts.
3. *Actor speed* is now *Hero speed* on the pages of series and trainings too, and *Blocks %* is *Blocks, %*.
4. *After two stages*, *1.5 times* and *0.99, about 37%* are typed in the texts: there is no option for them.

## Open questions
1. The checkbox shows *Keep*, but the error of an empty name says *switch off Keep my name*, which is its full label (tooltip and screen readers). Is that fine?
2. The focus of the keyboard on one field and the mouse on another can show two tooltips at once. I left it so.
3. In Start series the two switches begin about 12 px further right than the fields. I did not compare this with the version before.
