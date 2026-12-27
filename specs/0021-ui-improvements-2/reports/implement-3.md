# Implementation 3: TD-1, T-5, T-6

TD-1, T-5 and T-6 are done. Nothing is committed.

## Changed
- **TD-1**, `engineering/full-tests.ps1`: with `-Classes`, changed and new test classes of the integration projects (also linked files) are added, and the reason is printed, for example `only GoRightTests, named by -Classes; X, not named, but changed`. A changed class without tests is no error; a named one still is.
- **T-5**: command `DeleteRecording`; queries `ListTrainingIds`, `ListSeriesIds`, `ListRecordingIds` (Simulation) and `ListFiguresIds` (Statistics); `ListedRowDto`; four `GET .../ids` and `DELETE /api/series/{id}/recordings/{episode}` in the four controllers; `ISeriesUnitOfWork.RemoveRecordingAsync`.
- **T-6**, `src/AiSandBox.UI.Web`: in `Shell/` `RowSelection` (ticks), `BulkDeletion` with `DeletionResult`, `DeletionTexts`, `DeletedKind` (deletion), `DeletionDialog`, `SelectionBar`, `RowTick`, `PageTick`; `Api/ListedRows.cs`, `ApiClient`; `TrainingsPage`, `ExecutionsPage` (two lists), `SeriesFiguresPage`, `RecordingsPage` and their table classes. `Paging` is public now, because it is a parameter of a component.
- **Tests**: new `Shell/DeleteSelectedTests` (10 cases); one test in `SeriesRecordingTests`, rows in `ResultsApiTests` and `ApiClientTests`; fakes. `TrainingsPageTests`, `ExecutionsPageTests` and `RecordingsPageTests` look one column further to the right; no other check changed.

## Run
| What | Result |
|---|---|
| `affected HEAD -Classes SeriesRecordingsTests,SeriesCommandTests,TrainingStorageTests,SeriesFiguresTests`, as a scratch copy of the script with at most 2 test projects at once (otherwise the same) | exit code 0 |
| `affected HEAD -Classes GoRightTests` with a new, unnamed integration class (real script) | exit code 0; the unnamed class was added and ran |
| That class (temporary, deleted): the four id queries, the deletion of one recording, a missing one and a missing series, on PostgreSQL | passed; the list of trainings was empty, so its query is only known to be translated |
| `check-references.ps1` | no violations |

Not checked: the pages in a real browser; ids read while rows are added and finished (AC-1), AC-5, AC-7 and the resume cases of AC-8 on PostgreSQL. They belong to TT-3.

## Deviations and choices
- **The limit of 2 test processes was exceeded once**: `affected` starts all chosen projects at once, so the run for TD-1 had 7, for about a minute. I should have limited it before. The last run therefore used the scratch copy, not the script itself.
- *Clear selection* of Series figures moved into the common bar. With more than 20 ticks the text there has only their number.
- A ticked row that is not on the shown page needs one more read (`ids`) with every read of the list, every 5 s, to find out whether it still exists.
- *Select all N*: N on the button is the total of the last read of the list. What is ticked, and counted afterwards, is what the ids query returned.
- After every 503 the message says that the outcome of the last row is not known, also when the database was not ready before the command began.
- Refused rows are all named in the message, without a limit of 10.
- *Cancel* and the other buttons of a row are off while the row is in the running deletion. *Delete all recordings* and *Delete selected* exclude each other.
- MudBlazor: own ticks instead of the multi-selection of `MudTable`, which forgets rows of other pages when it is used with `Items` (already the reason in Series figures).

## Open questions
1. Opening an episode in the player during a deletion of recordings of the same series does not stop it; another series or page does. Is that meant by *leaving the page*?
2. Shall `affected` get an option for the number of projects at once?
