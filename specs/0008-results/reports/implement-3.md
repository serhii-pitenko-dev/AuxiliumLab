# Implement 3: T-6, T-7, T-8

Date: 2026-12-22. T-6, T-7, T-8 and the value comparer from T-2 are done. No blockers. Nothing is committed.

## Checks
| Check | Result |
|---|---|
| `dotnet build AiSandBox.slnx --no-incremental` | 0 warnings, 0 errors |
| `engineering/check-references.ps1` | no violations |
| Pending model changes, both contexts | none |
| Unit tests | 621 passed (Simulation 422, Host 183, Statistics 11, Decision 5); 525 before |
| `AiSandBox.IntegrationTests`, one run | 48 passed (47 before) |

**Real Host** (own `postgres:18` container, own port; both removed), all through HTTP:
- Series with recording, list, one recording, series from its last step, series from that initial state as JSON, also with the objects reversed: the three have the same conditions.
- Every invalid state I tried (two actors, no exit, no path, same id, id 0, outside, size, two blocks in a cell) is 400 with `map` and its text; the last step of a won episode is 400 with `startFrom`; unknown series, recording and step are 404 with their codes.
- An unknown format version, set by SQL: 500 `RecordingUnreadable` for reading and for starting; list and deletion still work. A queued series with such a map becomes `Failed` with `ReadyMapUnreadable` and the next one runs.
- Deletion: 204 twice, figures unchanged, 409 while running. After the source was cancelled the other series still shows it.
- A recording with 45,224 steps (4.6 MB of JSON) was read in 0.24 s. The longest possible one is left to OC-2.
- EF Core's warning about the value comparer: 2 at the start with the old `JsonBody.cs`, 0 with the new one.

## Files
- **T-6:** `src/AiSandBox.Statistics/Contracts/` (`ICompareSeries`, `SeriesComparison`, `SeriesFigures`, `LossCount`, `ValueSpread`, `StatisticsLimits`), `Application/Queries/CompareSeries/` (handler, `FiguresCalculator`, `SameConditions`), registration, `InternalsVisibleTo`; new project `tests/AiSandBox.Statistics.UnitTests`; `AiSandBox.slnx`. Two `.gitkeep` removed.
- **T-7:** 16 new DTOs, `SeriesDto` and `StartSeriesDto` extended; `RecordingsController`, `StatisticsController`; validators; `SeriesMapping`, `RecordingMapping`, `StatisticsMapping`; `ApiExceptionHandler`, `InvalidRequest`. Tests: `SeriesMapsApiTests`, `ResultsApiTests`; the fake Host of `SeriesApiTests` is now in `SeriesApi.cs`, used by all three.
- **T-8:** `tests/AiSandBox.IntegrationTests/SeriesResultsTests.cs`. `SeriesRequestTests` has one cast, because `BlockSharePercent` is nullable now.
- **T-2 fix:** `src/AiSandBox.Simulation/Infrastructure/JsonBody.cs`.

## Shape of the API where the plan leaves it open
- **Statistics:** `{ sameConditions, series: [{ series, successRate, losses: [{ outcome, episodes }], wonSteps, wonTurns, blockedStepShare, pathRatio }] }`. `series` is the whole `SeriesDto`; won, lost, failed and episodes in total are only there. `wonSteps` and `wonTurns` are `{ average, median, min, max }`, or null as a whole.
- **List of recordings:** `{ recordings, maximum, matching, page: [...] }`. An item has `episode`, `outcome`, `turns`, `steps`, `blockedSteps`, `shortestPath`, `seed`, `saved`.
- **One recording:** `{ summary, body: { initialState, steps } }`. Not flat, because `steps` is a number in the summary and a list in the body.
- **Fields of errors** have the full path: `recording.stepsFrom`, `startFrom.step`, `map.objects[0].kind`. `startFrom` together with `map` is reported for `map`, as in the domain.
- **An unknown kind of object** is `ValidationFailed` for `map.objects[n].kind`, not `InvalidEpisodeSetup`: it cannot be mapped to the contract. All other invalid states come from Simulation.
- `MapDto` is one type for answers and requests, so its values are nullable.

## Checked: texts of `InvalidEpisodeSetupException`
I read every place that throws it. The texts have only names of settings, numbers, limits, kinds and coordinates. The names are in the form of the code (`Map is not valid: ...`), the field beside them in the form of JSON (`map`).

## Deviations
- `ListSeriesDto` and its validator are now `PageDto` and `PageDtoValidator`: the list of recordings has the same paging rules, and a second copy could drift apart.

## For the tester
- A 500 gives two lines of level `Error`: ours with the exception, and the request line of Serilog (`HTTP GET ... responded 500`), which has this level for every 500 since before this feature. For "one `Error`" (AC-12) count the entries with the exception.

## Open questions
None.

## Sources
- `HasConversion` with a `ValueComparer`; comparing byte arrays by reference is also EF Core's own default without a converter: https://learn.microsoft.com/en-us/ef/core/modeling/value-comparers
- MVC does not fill a list that is already there and read-only, without an error. So `CompareSeriesDto.SeriesId` has no default value; with `[]` every request was "none given": https://github.com/dotnet/aspnetcore/blob/main/src/Mvc/Mvc.Core/src/ModelBinding/Binders/CollectionModelBinder.cs (branch `main`, not our exact version; the behavior itself is confirmed by our tests)
