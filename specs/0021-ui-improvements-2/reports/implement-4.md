# Implementation 4: T-7, T-8

T-7 and T-8 are done. Nothing is committed. The list of presets and the layout were not looked at in a real browser.

## Changed
- **Name**: `Training.cs` and `TrainingForm.cs` make `PPO [who] WxH b r s [e]`, with the speed of the learning side. In the form the state (automatic, typed, kept) is stored, never compared from the text. `TrainingForm.cs` and `TrainingStageFields.cs`: every real change of a setting or a stage goes through one method that drops a typed name. `StartTrainingPage.razor`: checkbox *Keep my name*, three hints.
- **Threshold**: `TrainingSettings.cs` has the default 55 and the public constant `ThresholdPercentWithoutEnemies` = 80; the options have `thresholdPercentWithoutEnemies` (`TrainingOptionsDto.cs`, `OptionsController.cs`), and the form reads it. The form remembers whether the threshold is the user's.
- **Presets**: new `PresetField.razor` (field, popover) and `PresetLines.razor` (choose and delete per line, focus); `EpisodeSettingsFields.razor`, `PresetList.cs`, `app.css`; `BusyIconButton.razor` can take the focus; `LimitedNumberField.razor` reports typing.
- **Tests**: `tests/Shared/TrainingNameCases.cs` (7 cases), used by `EnemyTrainingRulesTests` and `TrainingFormTests`; new `PresetFieldTests`; new tests for the name, *Keep my name* and the threshold.

Changed expectations of existing tests: the names have `s...`; the default threshold is 55. Tests of the old rule "a typed name stays" (spec 0010) were replaced by those of requirement 7. The fixture of a saved training in `TrainingsApiTests` now sets 80 itself.

## Run
At most 2 test processes at once.

| What | Result |
|---|---|
| Build of the solution, `check-references.ps1` | no warnings, no violations |
| `Simulation.UnitTests` | 1512 passed |
| `Host.UnitTests` | 528 passed |
| `UI.Web.UnitTests` | 900 passed |
| `TrainingStorageTests`, `PresetStorageTests` | 13 passed |

In an earlier run `SeriesRecordingBufferTests.RequestDuringThePauseEndsTheRun("shutdown", 4)` failed once: the results of 4 threads were saved in another order than the test expects. It passed in the next run, and this change does not touch that code. It looks like a test that depends on timing; I did not examine it further.

**Not checked:**
- Real browser: position of the popover, focus after closing it, Tab inside it, the gap before *Brain*, lines and rows of spec 0010 (AC-11, OC-6). bUnit shows only that the right button is asked to take the focus after a deletion, a *no* and a refusal.
- `TrainingOverGrpcTests` and the heavy project were not run.

## Deviations and choices
- MudBlazor has no list with two buttons per line. The parts are those of its own menu and picker (source of 9.17.0): `MudPopover`, `MudOverlay`, `MudFocusTrap`, and the key interceptor so that the keys do not scroll the page. The overlay is modal; otherwise a click in the question before a deletion would close the list.
- In the list Tab moves between the buttons and Escape closes it. The arrow keys open the list but do not move in it.
- After a deletion the focus is on the name in the next line, not on its *Delete*, so that a second *Enter* does not ask to delete another preset.
- While one preset is being deleted, no other can be, in all rows of Start series.
- The browser reports no change when the same text is typed again. So typing itself marks the name and the threshold as the user's.
- Stages that follow a setting by themselves do not replace a name that was typed meanwhile. *Propose stages* does when it changes the stages.
- *Width* and *Height* of the proposal and *Episodes per stage* do not change the name by themselves, only when the stages change.
- The gap before *Brain* is made from the place of the removed button (by calculation about 30 px instead of 4), so the line should not get wider.
- The case of 39 characters needs the ways of part B; the longest name now has 35.

## Open questions
None.
