# 0022 implement-4: T-8

Done: T-8, the split of the form New training, without variant code. Nothing is committed. No blockers; one question for T-9 (below, 1).

## Checks
| Check | Result |
|---|---|
| `full-tests.ps1 affected 4e9eab5... -Classes TrainingStorageTests` | exit code 0 on the first run: Simulation 1810, UI 1278, Host 638, Decision 104, Integrations.AI 75, Statistics 23, integration 16 (with `MigrationRunnerTests`, added by the script) |
| `engineering/check-references.ps1` | exit code 0, table not changed |
| Existing test files | none edited |
| New tests of today's behavior (29 cases) | green on the code before the split and after it |
| Comparison of old and new form (temporary, deleted) | identical, see below |

**Comparison**: one temporary test made 1,500 forms (a third of them by *Start similar*) with 30 random changes each, on a copy of the commit b42033f and on the split code. After every change it wrote the properties of the form, its errors, the values of every stage, and every sent start and proposal query. Both files were equal byte for byte (78 MB). It did not cover the page, models that arrive in the middle of a form, or proposals answered late; for these there are the existing tests. After it only a comment changed in `src`.

Not looked at in a browser. Nothing was measured.

## What moved where
| Class | Has |
|---|---|
| `TrainingValues` (new, immutable record) | the values of all settings of requirement 4 as they stand in the fields; own radius and radius of the model per side; own threshold or none; `GetDefaults(options)` |
| `TrainingConditions` (new, changes nothing) | made from options, mode, way of the enemies, one `TrainingValues` and the stages: what has a meaning, threshold and radius that count, limits of the radii, all calculated values of a stage, room, highest cost of hits (as numbers), reward at half way, all local checks, query of a proposal and whether it is valid |
| `TrainingStageFields` | the fields of a row and its cells; its calculated values ask the conditions of the form |
| `TrainingForm` | changes by the user, name, version, stages, proposals, sending, refusals of Host. `Conditions` is the training that it has now |

Every check has one source: the form asks `Conditions` first and adds the refusal of Host. For another set of values: `new TrainingConditions(options, mode, way, values, stages)`.

Not moved: the ranges of the ordinary whole numbers (blocks, speeds, distance, threshold, learnings) are checked by `LimitedNumberField` with the limits that the page gives it, as before. The checks of a brain were already free of the form (`SideBrains`).

## Tests
- `TrainingFormRulesTests`, before the split: refused rewards and prices hide what is calculated from them; a refused number of enemies holds only for its maps; empty and wrong values; limits of turns per side; values of both sides; which stage the errors of distance and value name; every setting that a proposal follows, and its whole query; remark of a refused proposal; limits and radii of both sides, unknown model; defaults after *Start similar* against a model; equal decimals; emptied threshold.
  One assertion in it was wrong in its first form and was corrected after the split. The corrected file was then run on the old code too.
- `TrainingConditionsTests`, after the split: two sets of values over the same stages, other than those of the form, with numbers of AC-6 and AC-7.

## For T-9 and T-10
1. **Radius after a model, question.** The plan says the value from before a model is kept in the cell "as in the form of today". The form of today does not do that: when a simple brain is chosen again, the radius of the model stays. Requirement 4 and AC-5 want the earlier value in a cell. I would follow the spec in the cells and leave the common field as it is (requirement 1: unchanged while the switch is off). Please confirm.
2. **Common values decide what is shown.** `HasEnemies` is false for an empty value or 0. If the rows followed variant 1, emptying its cell of the enemies would remove all rows of the enemies while the user types. So meaning and rows have to come from the common values, and a cell of 0 or empty is only an error.
3. **Refusals and ranges.** A value that Host refused counts as wrong: reward at half way, penalty per step and highest cost disappear until it is changed. This is in the form, for the common field. T-10 needs the same per cell.
4. **Reward at half way** is missing in the list of requirement 5, but depends on rewards that can vary. I would show it as lowest and highest, like the others.
5. **Limits of a cell.** They stand in the markup of the page today. The cells need them by setting. I would make one table of setting, limits and decimals in T-9 that the common fields use too, instead of a second list.
6. **Distance and turns** are checked for values within their limits; the range comes first, in the field. Whoever asks `TrainingConditions` directly for a variant has to keep this order.
7. **`NameOfHost`** is still in the form. T-9 has to split it into parts for the name without the varying ones.

## Files
- `src/AiSandBox.UI.Web/Features/Training/Start/`, new: `TrainingValues.cs`, `TrainingConditions.cs`. Changed: `TrainingForm.cs` (1,076 to 975 lines), `TrainingStageFields.cs`.
- `tests/AiSandBox.UI.Web.UnitTests/Features/Training/`, new: `TrainingFormRulesTests.cs`, `TrainingConditionsTests.cs`.
