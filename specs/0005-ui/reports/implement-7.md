# Implement 7: T-12 (part D, backend)

T-12 is done: cancel of a live run, filters of the series list, page of figures (D-23 to D-26). Nothing committed. No package, project reference or migration added; the UI is not changed.

## Checks
- Build of the solution: 0 warnings, 0 errors. Reference check (`pwsh`): passed.
- Unit tests, all passed: Simulation 564, Host 288, UI.Web 265, Statistics 14, Decision 5. The new cancel tests ran 10 more times without a failure.
- Integration tests: `SeriesRequestTests`, `SeriesFiguresTests`, `SeriesResultsTests`, `RecordingViewingTests`, `LiveRunTests`: 25 passed. The full run was not done.
- The existing integration tests do not use the new filters. I checked them once on PostgreSQL with a temporary test, now removed: 12 series, among them keys `live:...`, `live-3`, `LIVE:4` and none. Items and totals were right for each filter, for both together, and for `origin` with `skip`/`take`; `/api/statistics/series` had only the completed ones. **Permanent tests on PostgreSQL are still to be written by the tester.**

## For the UI
| Request | Answer |
|---|---|
| `DELETE /api/live-runs/{id}` | 204; of a running one after its end. Then `current` is 204 and the id 404. Unknown, replaced, expired or already cancelled: 404 `LiveRunNotFound`. Not a GUID: 400 |
| `GET /api/series?skip=&take=&origin=&unfinished=` | `PagedListDto<SeriesDto>` as before; `total` counts with the filters |
| `GET /api/statistics/series?skip=&take=` | `PagedListDto<SeriesFiguresDto>`, only `Completed`, highest id first. `skip` from 0, `take` 1 to 100, default 20, so the page must send `take=30` |

- `origin`: `Series` or `LiveRun`, upper or lower case. Any other value, also a number, is 400 with the field `origin`.
- `unfinished`: `true` gives only `Running`, `Queued`, `Interrupted`. A value that is not a boolean is 400 with the field `unfinished`.
- Mark of the other list (D-29): `GET /api/series?origin=LiveRun&unfinished=true&take=1`, `total` > 0.
- DTOs: only `SeriesFilterDto` (`Origin`, `Unfinished`) is new, and it is only the query. `SeriesDto` and `SeriesFiguresDto` are unchanged, so a series does not say its origin.
- `IApiClient` has none of this yet. It needs a cancel of the live run, the two filters and the page of figures (T-13, T-15).
- Until a cancelled live run has ended, reads still show it as `Running`, and a start is 409.

## What changed
- **Cancel** (`ICancelLiveRun`, `CancelLiveRunHandler`, `LiveRunKeeper.CancelAsync`): as in D-23. A cancel at the same time as a stop: the stop answers as without it. Two cancels of a running one: both 204.
- **Origin**: `LiveRunRequestKey` has the prefix `live:` for the save and the filter. Contract: `SeriesOrigin`, `SeriesFilter`; `IListSeries.ExecuteAsync(filter, skip, take, ...)`.
- **Filters**: `SeriesReader.Filter`, used for items and total in one snapshot. The database of the unit tests uses the same method.
- **Page of figures** (`IListSeriesFigures`, `SeriesFiguresList`, `ListSeriesFiguresHandler`): as in D-26. When a series is gone before its results are read, the whole page is read again.
- **Host**: the two new endpoints and the filters, `SeriesFilterDtoValidator`, mapping.
- **New tests**: `LiveRunCancelTests`, `SeriesListTests`, `ListSeriesFiguresTests`; more cases in `LiveRunsApiTests` and `ResultsApiTests`.

## Deviations and choices
- `FiguresCalculator` moved from `Queries/CompareSeries/` to `Queries/`, because two queries use it now. Two helpers of `CompareSeriesTests` moved to `TestResults.cs` for the same reason.
- Log: a live run cancelled while it runs has two `Information` lines, first its end (`stopped after 2 steps`, or its completion; a failure is an `Error` as always), then `cancelled`. One that had ended before gets only `cancelled`.
- `unfinished=false` does the same as leaving it out, because the spec defines only `true`. An empty value (`origin=`) should also count as left out; I did not test that case.
- When a page value and `origin` are both wrong, the 400 names only the page value.

## Open questions
None.

`engineering/check-references.ps1` fails in Windows PowerShell 5.1 (`StringSplitOptions`) and needs `pwsh`. Not part of this task, not changed.
