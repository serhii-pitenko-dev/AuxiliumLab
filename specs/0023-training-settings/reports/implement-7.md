# Implement 7: TD-1, TD-2

Done: TD-1 and TD-2. Nothing is committed. No deviations, no open blockers.

## What was done
**TD-1**, `src/AiSandBox.UI.Web/Features/Sandbox/Player/ActorField.razor`: `OuterClass="flex-grow-0"` instead of `Class`.
- `OuterClass` is the documented parameter of `MudSelect` for its outer `div` (source of MudBlazor 9.17.0); `Class` goes to the input control inside. The stylesheet of MudBlazor gives `.mud-select` the `flex-grow: 1`.
- The other pages keep a `MudSelect` small by a `div` with a width around it. Here the class is enough, without one more element.

**TD-2**, `src/AiSandBox.UI.Web/Features/Training/Start/StageEnemiesField.razor`, with `FocusAsync` of `MudNumericField`, no JavaScript:
- The button gives the focus to the field of its stage before it goes.
- Emptying and Tab: the button stays until the browser has moved the focus to it, then the field gets the focus back (`focusin` on a new `div` around the field) and the button goes. The next Tab goes on.
- The focus is taken only when it goes to the button. After Shift+Tab or a click on another field it stays where the user put it.
- The `div` is needed because attributes of `MudNumericField` reach only its `input`, not the button.

## Tests
- New bUnit test `FieldHasTheFocusAfterItsNumberIsSetBack` (button; emptied) in `TrainingWithEnemiesPageTests.cs`. It raises `focusin` itself: bUnit has no real focus, so the order of the events is only checked in the browser. TD-1 is CSS and has no test.
- UI unit tests: 1221 passed. `full-tests.ps1 affected 01b50982e48bbcdf68a9280d15ab5bf1ace1515c -Classes LiveRunTests`: exit 0.

## Checked in the browser
Headless Chrome, 1700x950, a published build of this state. The data came from the running Host on port 5090 through a proxy that passes only GET, so nothing was started or changed there. The player was that of a recording (series 2, episode 1), which has the same side as Run; Run itself was not opened.

| TD-1 | Dropdown | Journal |
|---|---|---|
| With the class on the outer element | 53 px (field 45 px and its margin) | 703 px |
| Class removed in the same page | 405 px | 352 px |

| TD-2, number of stage 2 | Focus afterwards |
|---|---|
| Button by Enter, Space or mouse | field of stage 2 |
| Emptied, Tab | field of stage 2; next Tab: *Add below stage 2* |
| Emptied, Shift+Tab | *Stage 2 with enemies* |
| Emptied, click on the field of stage 3 | field of stage 3 |
| Emptied, Enter | field of stage 2 |
| Emptied, mouse on the button | field of stage 2 |

In every case the calculated number was back, the button was gone, and no field without the focus matched `:focus-within`.

## Seen, not changed
A text that is no number (put in as by pasting, "abc" over the calculated 3): after leaving the field the error *Not a valid number* is shown, but the text is gone and the field is empty. The comment in `StageEnemiesField.razor` says that the text stays. The number is not accepted, so nothing wrong is sent. The cause is not examined; I did not compare with the state before this fix, but the code of this path is unchanged.
