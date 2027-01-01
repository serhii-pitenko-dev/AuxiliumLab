# Implement 2: T-4, T-5, T-6

Done: T-4, T-5, T-6 (parts A and B in the UI). Nothing is committed.

## Tests

- `full-tests.ps1 affected 61cff9ba -Classes TrainingStorageTests`: exit 0. Passed: Simulation 1641, Host 565, UI 1171, Decision 92, Statistics 23, Integrations.AI 72, integration 42; none failed or skipped.
- `check-references.ps1`: exit 0, its table is unchanged. No new package.
- I chose one integration class: this group changes nothing outside the UI and the tests. The classes of T-1 to T-3 were not run again.
- **Not checked in a real browser.** The new field was only tested with bUnit. Worth a look: the width of the column, and typing the same number, emptying and the reset button with the keyboard.

## What was done

**T-4, typed number**
- `TrainingStageFields.TypedEnemyCount` (null: follows); `EnemyCount` is the number that counts. Copied with *Add below*, kept but not checked, sent or named while the stage is without enemies.
- New `Features/Training/Start/StageEnemiesField.razor`: the field, only for a stage with enemies. A typed number has the word *typed* and a button that sets it back; emptying does the same. Typing the number that stands there already counts as typed.
- `TrainingForm`: a version number drops an outdated automatic answer, also an error; the form then asks again if the rows still need it. The name gets `m`. The proposal gets the block share.
- `ApiClient` sends `blockSharePercent` in the query of the proposal; before it was left out silently. Without enemies the form sends none, as with speed and distance.

**T-5, room**
- New `Features/EpisodeForms/EnemyRoom.cs`: limit, hint and error for one map. The number comes only from `EnemyAmount.GetLimit`.
- *at most N* or *no enemy fits*: for every stage with enemies in New training, and at the value in Run and Start series, always visible. It follows size, distance and block share.
- Errors in the order of Host: distance, number, turns, one at a time. The error of the rule names the stage with the smallest possible value and ignores stages with a typed number.
- Refusals with the code `InvalidEpisodeSetup` stand at the right field in New training, Run, Start series and preset. They are found by their path, so the code did not matter. What changed: such an error now also goes away when distance, block share or a stage changes.
- The size for a new proposal shows at least 10 per side after *Start similar*.

**T-6, page and copies**
- Page of a training: `10 (typed)` in the table of the settings; new column *Fewer enemies* in the table of the stages, only in a training with enemies: `12 of 4,000 games`, `0 of 4,000 games`, `no games yet`, or `—` with the reason (no enemies, or not recorded).
- *Start similar* keeps typed numbers typed. *Run* and *Start series* from such a stage get *Fixed number*.
- `FilledFormPage.cs` and `app.css` needed no change.

## New tests

- `TypedEnemiesTests` (form without a page): AC-1, AC-2, AC-5 (turns), AC-6, AC-8 (copy), AC-9 (11 of the 12 rows; 2x10 with distance 3 is not possible in a training), AC-12, dropped answers and errors, proposals, refusal of a typed number.
- `TrainingWithEnemiesPageTests`: `NumberOfAStageIsTypedAndSetBack`, `TextThatIsNoNumberStaysWithItsErrorUntilItIsSetBack`, `RefusalOfSimulationStandsAtItsField`.
- `EnemyFieldsTests`: `RoomOnTheMapIsShownAndMoreEnemiesAreAnError`, `RefusedNumberStandsAtItsFieldUntilTheRoomChanges`, `RefusedNumberOfAPresetStandsAtItsField`.
- `PlayedTrainingsTests.TypedNumberOfAStageBecomesAFixedNumber`, `TrainingPageTests.GamesWithFewerEnemiesAndTypedNumbersAreShown`.
- `Shared/TrainingNameCases`: two cases with `m`, used by Simulation and the form.

## Existing tests that were adapted

| Test | Change | Reason |
|---|---|---|
| `EnemyTrainingRulesTests` (Simulation), `TrainingFormTests.NameIsThatOfHost` | take the typed numbers of the shared cases | new cases with `m` |
| `TrainingWithEnemiesPageTests.NumberOfEveryStageFollowsTheSettings`, `StartSimilarTrainingTests.OldTrainingWithoutEnemiesKeepsItsThresholdAndItsStages` | read the number from the field | the column is a field now |
| `TrainingWithEnemiesPageTests.RowsAreCheckedAgainstTheEnemies` | error of the turns is checked before the distance is wrong; new text of the distance | one error at a time, requirement 6 |
| `SettingsOfPagesTests` | *Enemies of stage #* in the list of settings | new field |
| `EnemyFieldsTests.SumOfTheStepsIsAnErrorOfTheTurns` | distance 1 | 50 enemies do not fit on 10x10 at distance 5 |
| `TrainingPageTests` (two tests), `CollisionsOnAllPagesTests.OldStageHasADashAndTheReason` | one cell more; 4 dashes instead of 3 | new column |
| `TrainingPageTests`, joint training | the stage has `GamesWithFewerEnemies = 0` | shows that 0 is not a dash |
| `ApiClientTests`, test of the proposal query | `blockSharePercent` | new value of the query |
| `TestData.Refused` | optional code | refusals of Simulation |

## Deviations and decisions

- **Two new files** that the plan does not name: `EnemyRoom.cs` and `StageEnemiesField.razor`. `EnemyAmounts.GetErrorOfNumber` moved into the first.
- **Workaround in `StageEnemiesField`**: MudBlazor 9.17 keeps an emptied numeric field empty when its `Value` is the same before and after. `MudNumericField` has no `SetTextAsync` (the text field of the name uses it), and `ForceRender` takes the text from the emptied value. So the field gets the empty value for one render and then the calculated one.
- In the table of the stages the error of a typed number is short (*At most 44 are possible.*), because it stands in its row. Run, Start series and the rule have the long one.
- The typed mark is in the table of the settings, not repeated in the table of the progress.

## Open questions

- None that block.
- Length of the name: by my calculation, not by a test, a rule of 49.99% with only typed stages on 150x100 gives a default name of 40 characters. The 50 characters of the limit would be exceeded only with an id of nine digits.
