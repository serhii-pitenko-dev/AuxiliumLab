# Implementation 7: T-12, T-13, leftover of T-11

All three are done. Nothing is committed.

## Changed
- **Leftover (requirement 23)**: when Host refuses a proposal because of the number of enemies, its reason also stands in the hint of *Enemies: the value*. It is no error, so valid stages can be started. It goes away when a setting changes that the proposal depends on, or when a proposal succeeds (`TrainingForm.ProposalRemark`, `EnemyValueField`).
- **`RequestedThreads`**: `SeriesDto`, `SeriesProgress`, `SavedSeries`, `SeriesMapping`. The column existed already, no migration.
- **Addresses** (`Routes.cs`): `?like=<id>`, `?training=<id>&stage=<n>`. `model` and `side` are removed.
- **Reading the source**: new `FilledFormPage` (base of the three forms), `FormSource`, `SourceRemark.razor`, `EpisodeValues` in `EpisodeForms/`.
  - The form appears only when its source is read, so a late answer cannot replace a value of the user.
  - The start waits for the trained models too.
  - *Not found*, an id that is no number, a missing stage and a series on a ready map give a message and the defaults. Any other failure gives a message and *Try again*, without defaults.
- **Start similar**: page of a training, rows of Trainings, rows of both lists of Executions. On a ready map it is disabled with the reason (`ReasonButton.razor`, now also behind `ShowChartButton`).
- **Run and Start series from a training**: one button each for the last finished stage, and both in the row of every finished stage, in a new column *Play its map*. A training that learned nothing says why there is no *Run*.
- **Deleted or missing model**: the field is empty and marked, and a text names the model.
- Copied values outside the limits of today show their errors at once, also threads and recording.
- **Tests**: new `FilledFormsTests`, `StartSimilarTrainingTests`; more in `TrainingPageTests`, `TrainingsPageTests`, `ExecutionsPageTests`, `SavedSeriesTests`; `SeriesRequestTests` also checks `RequestedThreads`.

Changed expectations of existing tests:
- `TrainingPageTests`: one *Run* instead of one per side, new addresses, one more column.
- `ExecutionsPageTests`: the buttons of the commands are compared without *Start similar*.
- Three tests in `ModelChoiceTests` for `?model=` are removed with the parameter; `FilledFormsTests` replaces them.

## Run
| What | Result |
|---|---|
| Build of the solution, `check-references.ps1` | no warnings, no violations |
| `UI.Web.UnitTests` | 959 passed |
| `Host.UnitTests` | 553 passed |
| `Simulation.UnitTests` | 1557 passed |
| `Statistics.UnitTests` (creates `SeriesProgress`) | 22 passed |
| `SeriesRequestTests`, `OldSeriesTests` | 11 passed |

- One test process at a time. After the runs of Host, Simulation and Statistics only UI code and a UI test were changed (small tidying, one `@key`); the UI tests and the integration classes ran after that.
- `LeavingAsksWhileTheStartIsNotConfirmed(True)` passed in every run. `SeriesRecordingBufferTests` was not run.
- The first runs of the UI tests failed only at the changed expectations above.

**Not checked:** the running program with Host and a browser, and the layout: the new column in the stages, the wider rows of Trainings and Executions, the line above the forms. AC-15 "same first map" was not run: the test shows only that seed and settings are sent unchanged; `LiveRunTests` (TT-6) has to prove it.

## Deviations and choices
- `?training=<id>` without a stage gives the message and the defaults, not the last finished stage. The buttons always give the stage.
- If only the address changes to one without a source (menu *Run* while the filled form is open), the form stays as it is. Another source fills it again.
- A model that Host does not mark as deleted but that is not in the list keeps its name in the field, with the error, as for presets.
- *Start similar* for a training: *Episodes per stage* shows the default, as the spec says. Typing exactly this number changes no stage; another number does.
- Default rows of Start series are now checked when they appear, because copied ones have to be. They have no errors.

## Open questions
None.
