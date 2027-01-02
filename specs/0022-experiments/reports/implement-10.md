# 0022 implement-10: RV-1

Done: RV-1, with the suggested fix. Nothing is committed. No blockers.

## Changed
- `src/AiSandBox.UI.Web/Features/Training/Start/TrainingForm.cs`
  - `Conditions` has enemies while their value varies, whatever the common value is. Fields, marks, threshold and its default, typed numbers, name, proposals and `ToDto` all ask there, so they are right with it.
  - `RemoveRowsThatDoNotFit` is the one place that still judges by the common value: 0 takes the rows away, an empty one does not (AC-1, AC-3).
- Tests in `TrainingVariantsTests.cs` and `TrainingVariantsPageTests.cs`, 12 new cases. All failed before the fix.

## The same mistake elsewhere
Read: every use of a common value in `TrainingForm`, `TrainingConditions`, `VariantTable`, `VaryingField`, `TrainingStageFields`, the page, `StageEnemiesField`, `VariantFields`, `VariantCell`, `CommonField`.

- Also wrong through the same cause, now fixed and tested: the error *No effect* when every stage has a typed number, the error for marks (*At least one stage must have enemies*), a new threshold row or a kept threshold (55 instead of 30), the settings in *Add setting*.
- One more case: *Enemies* learn, common value 0, value and distance vary, then *Hero* is chosen: both rows disappeared because of the 0 that does not count. Now they stay. `SetMode` did not have to change for it, because "this training needs enemies" is now true while their value varies.
- Brain, radius, speed, distance, block share and rewards: no finding. They are read per variant, or the common one is left out of the request.

## To know
With the value of the enemies in the table, a change of who learns now sets an empty or 0 common value to 1 for *Hero* too; until now only for the other modes. It is seen only after the row is removed: the field then has 1 instead of being empty. Strictly, requirement 3 says "its value from before".

With the switch off nothing changes: `Varies` is false there, so the conditions and the rule for the rows are those of before.

## Checks
- `full-tests.ps1 affected 9fbb378 -Classes TrainingStorageTests`: exit code 0. UI unit tests 1446, Host unit tests 638, `TrainingStorageTests` 10; none failed or skipped.
- `check-references.ps1`: exit code 0.
- Not checked in a browser: the steps are tested on the rendered page with bUnit only.
