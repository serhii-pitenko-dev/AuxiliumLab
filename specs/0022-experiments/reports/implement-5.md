# 0022 implement-5: T-9 and T-10

Done: T-9 (variants in the form) and T-10 (sending of an experiment). Nothing is committed. No blockers. Three readings of the spec need a look (below, 1 to 3).

## Checks
| Check | Result |
|---|---|
| `full-tests.ps1 affected 4e9eab5... -Classes TrainingStorageTests` | exit code 0: Simulation 1810, UI 1359, Host 638, Decision 104, Integrations.AI 75, Statistics 23, integration 16 |
| UI unit tests again after the last edit (only line breaks in `StartTrainingPage.razor` and a test) | 1359 passed |
| `engineering/check-references.ps1` | exit code 0, table not changed |

81 new test cases: `TrainingVariantsTests` (form) and `TrainingVariantsPageTests` (page).

**One existing test file was edited**: `SettingsOfPagesTests`, the list of all settings on New training has *Several variants* too. The switch is always on the page, so the list had to grow. The other tests of the form are unedited and green.

## What was done
- **Page**: an own section after the rewards: switch, number of variants, *Add setting* (a `MudMenu`), table, remarks, warnings, size. With the switch off only the switch is there.
- **Common field of a varying setting**: a disabled field *varies* takes its place (`CommonField.razor`), so a wrong common value cannot hinder the start. The same for a radius when every variant has a model.
- **Cells** are the fields of the page in a new layout, `FieldLayout.Cell`: no visible label; the name for screen readers is "<setting>, variant n"; limits are in the tooltip, for screen readers and once at the setting; an error stands in words under the value.
- **One table per setting** (`VaryingField`): limits, decimals, where the value is and its path in a request. Common fields and cells use it.
- **Calculated values and checks**: one `TrainingConditions` per variant, then lowest and highest, or the error with its variants.
- **Sending**: `StartAsync` and `TryAgainAsync` send either kind of start and return `StartedRun`. Then the page goes to `Routes.GetExperiment(id)`.
- **Refusals** stand at the cell, stage or common field by the paths of `implement-2.md`. What has no field is listed in the alert above.

## Readings of the spec to confirm
1. **Value of the enemies varies, common value 0 or empty.** The row can be added only with a common value above 0. Common value set to 0 while the switch is off: the row goes when it is switched on (AC-1). An emptied common value is "not known": rows stay, as Host does for the possible settings. Host is looser in one point: it accepts a row of the enemies whatever the common value was, because that value is omitted. Nothing that the form sends is refused for this.
2. **Order of a range.** Always lowest to highest (requirement 5), so the games of AC-6 are shown as *2 to 5*, not *5 to 2*. Costs go by their size: *-0.5 to -1*.
3. **One unknown value makes the range unknown.** When a variant has an empty or refused value, the stage shows the sign for "none" and not the range of the others.

## Other choices
- The switch and every change of the table count as a change of a setting: a typed name is replaced, unless *Keep my name* is on.
- A calculated number of enemies that differs stands in the field of the stage as a placeholder (*3 to 9*), so that typing still sets one number for all.
- The reward at half way is a range too.
- The refusal of a cell holds while the cell is as it was sent; for the value of the enemies also only with the same maps.

## Deviations from the plan
- `VariantTable.razor` is called `VariantFields.razor`: a component and the class `VariantTable` cannot have one name in one namespace.
- More files than named, see below. `SeedField.razor` needed no change, it takes its text as a parameter.

## For T-11
- The page already goes to `/experiments/{id}` after a start; until T-11 that page does not exist.
- `VariantTexts.GetNames` and `SettingTexts.GetVaryingLabel` give the texts for variants and settings.

## For T-13 (*Start similar*)
There is no method yet that fills rows from an experiment. Proposed order:
1. `FillWith(training of the first variant)`. It gives the common values, and the value of the first variant for a row that is removed later.
2. When the brain varies and the first variant has a model: set the own radius from the first variant with a simple brain, otherwise it stays the default.
3. Switch on, set the number, then add the rows with cells made from the trainings. `SetVariantCount` and `AddVarying` work for this, but they give the common value to all cells; a fill method on `VariantTable` is simpler, and it must also set `wayOfEnemies`, or the row of the enemies goes at the next change.
4. Afterwards set `asked` again as `FillWith` does, because proposals follow variant 1.
- A deleted model becomes `BrainChoice(null)` in its cell and is an error only there. The remark of `FillWith` names only the model of the first variant.
- A variant that was deleted: the remaining ones are numbered from 1 again in the form, and with fewer than 2 left the number is below the limit. That case needs a decision if the spec does not have it.

## What the tests do not prove yet
- **Nothing was looked at in a browser**: scrolling of 10 variants inside the table, the fixed first column, narrow windows, keyboard in the menu and the table (OC-2).
- **No real Host**: the answers and error paths are those of `FakeApi`, written by `implement-2.md`.
- The request with the switch off is compared with that of the same form before the table was filled, not with the base commit (TT-1).
- The speed of typing with 10 variants and many rows was not measured.
- That an empty seed is one random seed for all variants is the work of Host and is not tested here.

## Files
- `src/AiSandBox.UI.Web/Features/Training/Start/`, new: `CommonField.razor`, `VariantCell.razor`, `VariantFields.razor`, `ExperimentPaths.cs`, `RewardLimits.cs`, `StartedRun.cs`, `ValueRange.cs`, `VariantTable.cs`, `VariantTexts.cs`, `VaryingField.cs`, `VaryingRow.cs`. Changed: `TrainingForm.cs`, `TrainingConditions.cs`, `StartTrainingPage.razor`, `StageEnemiesField.razor`, `RewardField.razor`.
- `src/AiSandBox.UI.Web/Features/Training/TrainingTexts.cs`; `Features/EpisodeForms/`: `EnemyValueField.razor`, `FieldLayout.cs`, `FieldPlace.razor`, `SettingTexts.cs`; `wwwroot/css/app.css`.
- `tests/AiSandBox.UI.Web.UnitTests/Features/`, new: `Training/TrainingVariantsTests.cs`, `Training/TrainingVariantsPageTests.cs`. Changed: `EpisodeForms/SettingsOfPagesTests.cs`.
