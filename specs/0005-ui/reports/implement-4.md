# Implement 4: T-7 and T-8

Both tasks are done. Nothing of T-9 or later, nothing committed.

## How T-10 uses the form of the episode settings
It is in `src/AiSandBox.UI.Web/Features/EpisodeForms/`.

| Class | What the Run page does with it |
|---|---|
| `EpisodeFormPage` | `@inherits EpisodeFormPage` (a `PollingComponent`). Reads options and presets; gives `Options` (null until read), `Presets` and `ReadPresetsAgain`. A page with an `OnInitialized` of its own calls `base.OnInitialized()`. |
| `StartForms(options)` | To override. Called when the options are there and after every read of the presets: `form ??= new EpisodeForm(options)`, then `form.StartWith(preset)` when `Presets.Default` is not null. `StartWith` leaves a form alone that the user has changed. It does not know what was already sent. |
| `EpisodeForm` | State of one form: `Settings` (the six values), `Preset`, `Refusal`. |
| `EpisodeSettingsFields` | `<EpisodeSettingsFields @ref="fields" Form="form" Presets="Presets" PresetsChanged="ReadPresetsAgain" Disabled="..." />`. Has the presets with their commands and dialogs. |
| `fields.ValidateAsync()` | Before sending: false when a field is wrong; the errors are shown. |
| `form.Refusal` | Null before a start. After a 400: `new Refusal(startLiveRunDto, exception)`; the errors then appear under the fields for as long as they have the refused values. |

The seed is not part of the form. Take `MudNumericField T="long?"` as in `BatchRowCard.razor`; it needs a `MudForm` around it, because a text that is no number is an error only there.

## What was built
- **Start series:** `SeriesBatch` and `BatchRow` hold the states of D-21, `RecordingFields` the recording; `BatchSettings.razor` and `BatchRowCard.razor` draw them.
- **Series figures:** `FiguresTable` decides whose figures are read, `Comparison` reads the comparison and finds the series that are gone, `FigureTexts` rounds and says why a figure is missing.
- `PollingComponent.Poll` has a second form for a read of several calls: the series are shown before their figures are there.

## Files
- New: `Features/EpisodeForms/`, `Features/Series/Start/` (all but the page), `Features/Statistics/` (all but the page), `Api/{EpisodeOutcomes,Refusal}.cs`, `Shell/LabeledValues.razor`
- Changed: `StartSeriesPage.razor`, `SeriesFiguresPage.razor`, `Shell/{Format,LimitTexts,PollingComponent}.cs`, `_Imports.razor`
- Changed code of T-6, only to share it: `SeriesTexts.cs`, `SeriesCard.razor`, `SeriesCardLines.cs`
- Tests: `StartSeriesPageTests`, `RecordingFieldsTests`, `SeriesFiguresPageTests`, `FigureTextsTests`; `FakeApi`, `TestData`, `FormatTests`

## Checks
| Check | Result |
|---|---|
| `dotnet build AiSandBox.slnx --no-incremental` | 0 warnings, 0 errors; later only tests changed, built again without warnings |
| `check-references.ps1` | no violations |
| Unit tests | 968 passed (916 before): Simulation 549, Decision 5, Statistics 11, Host 261, UI.Web 142 |
| UI.Web tests, repeated | 38 runs in a row passed |

- **A test was unstable at first** (`LeavingAsksWhileARowIsNotConfirmed`, about one run in seven, later more often). bUnit goes on with a held navigation in another thread; from the source, a component of MudBlazor throws there. I did not catch that exception itself. The test now reads the result of the navigation, and the 38 runs came after that. In the browser leaving works.
- **Integration tests were not run:** no backend code changed.

**In a headless Edge**, with my own Host and a throwaway PostgreSQL, all removed. Seen to work:
- Start series: two rows with one seed, a wrong field that stops the sending, save, choose and delete a preset.
- Database away: the form says so after about a second; a start is refused with *Nothing changed*.
- Host away: four tries with 1, 2 and 4 s between them, the locked row, the question before leaving (*Back* and *Leave*) and before a reload, *Try again* after Host was back.
- Figures: two pages, ticks over both, the panel, a comparison of 9 series, a cancelled series taken out and named. While one series ran, only its figures were read.

## Deviations from the plan and choices
1. **`Features/EpisodeForms/` instead of `Features/Shared/`**: the analyzer refuses `Shared` as a namespace (CA1716).
2. **Ticks are own check boxes**, not the selection of `MudTable`: with `Items` it forgets the rows that are not on the shown page (seen in its source). It keeps them only with `ServerData`, which does not fit the poller.
3. **An empty field** of the six settings or of the episodes is an error. Host would silently take its default.
4. **The preset shows *Own settings*** as soon as a field differs from it, so that it can be chosen again.
5. **Late presets** fill a row only when it still has the defaults and was not refused.
6. **A comma in a path limit is an error.** In the English format `1,5` would have become 15.
7. **Rounding:** an exact half goes up. The number format alone made 2.2 of 2.25. This also holds for the speed in Executions.
8. **When the user leaves while it sends**, the start that is under way is finished; the rows after it are not sent. The question says so.
9. ***Clear selection*** in Series figures is an addition: ticks can be on pages that are not shown.

## Please look at
- Start series with three or four rows: is it too long? Every row is a card with all hints.
- The names *Path / shortest from* and *to*, and *Row 1*.
- Series figures while a series runs: does the table stay calm?
- The comparison with 10 series in a normal window.
- A not confirmed start: the row says that *Try again* is safe, the red message at the bottom says *Check before you try again* (the common text of the table of codes). Tell me if the start should have a text of its own.

## Open question
- Requirement 14 can be read in two ways when *Run* is pressed while a row is not confirmed. I followed "another *Run* sends only the rows that are neither started nor waiting for a confirmation": it skips that row and sends the ones after it. Only the *Run* in which a row becomes not confirmed stops there. If it should always stop at such a row, it is a small change in `SeriesBatch.RunAsync`.
