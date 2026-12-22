# Implement 1: T-1, T-2

Date: 2026-12-22. T-1 and T-2 are done. No blockers. Nothing is committed.

## Checks
| Check | Result |
|---|---|
| `dotnet build AiSandBox.slnx --no-incremental` | 0 warnings, 0 errors |
| `engineering/check-references.ps1` (`pwsh`) | no violations |
| Pending model changes, both contexts | none |
| Unit tests | 472 passed (Simulation 369, Host 98, Decision 5); 414 before |
| `AiSandBox.IntegrationTests`, one run | 47 passed |

**Check on a server** (temporary test, own `postgres:18` container; both removed). The integration tests do not reach the new tables yet, so this is the only proof of them so far:
- A row of 0007, inserted before the migration `Results`, reads as generated map with its old settings, no ready map, no recording, result without a shortest path. A second run of the runner applies nothing.
- Series with a ready map (with and without `From`) and recording settings: the same values come back tracked and in a projection, also after a change of the series. `Settings.Map` comes back null although the property has an initializer. I checked this on purpose: EF Core issue 40004 reports the opposite for complex properties in JSON columns, which we do not use.
- Series and map are saved in one `SaveChanges`. A recording without its result is refused by the database.
- `RemoveRecordingsAsync` changes nothing before `SaveAsync`; afterwards the results are still there. Removing the series also removes its map and recordings.
- The filter finds the same episodes in SQL and compiled, for 108 combinations of settings on 60 results.

## Files
- **SharedKernel:** `ErrorCodes.cs`, three codes.
- **Contracts:** all types of the plan's table for Simulation, except the new values of `SeriesProgress` (T-5; nothing needed them earlier).
- **Domain:** `World`, `Episode` (shortest path), `EpisodeSetupValidator`, `Series`, `SeriesEpisodeResult`; new `RecordingFilter`, `RecordedEpisode`, `ReadyMap`, `SavedRecording`, `SavedReadyMap`.
- **Application:** `ISeriesUnitOfWork`; `SeriesRun` passes the shortest path on; `StartSeriesHandler` follows the new `Series.Create`.
- **Infrastructure:** mappings, `JsonBody`, `SeriesUnitOfWork`, `SimulationDbContext`.
- **Migration** `20261222154434_Results`: three columns become nullable, 12 nullable columns, two tables. Nothing else, no change of data.
- **Host:** `SeriesMapping.cs`, only for the nullable `Map`.
- **Tests:** new `ShortestPathTests`, `RecordingFilterTests`, `RecordedEpisodeTests`; `SeriesTests` extended; `InMemorySeriesStore` has maps and recordings; `MigrationRunnerTests` 2 -> 3; the expected `EpisodeResult`s, also the reference episode, got only the shortest path.

## For the next runs
- **T-3:** `RecordingFilter.ToExpression(settings)`: compile it once per run. `RecordedEpisode` checks step numbers and object ids and gives `GetStateAfter(step)`. `Series.EndByUnreadableMap(now)` is the transition `Queued -> Failed`. `SeriesRun` still passes only `settings.Map`, so a series on a ready map cannot run yet.
- **T-4:** `ReadyMap.Create(state, from)` checks and copies the state; the exception has the setting `StartFrom` when `from` is given, otherwise `Map`. Then `Series.Create(settings, readyMap, recording, ...)`, `Add(series)` and `AddReadyMap(new SavedReadyMap(series, version, body))`. `Settings.Map` must be null for a ready map. **Until T-4 the handler ignores `StartFrom` and `Map` of the command**; Host cannot send them yet. `Recording` is already checked and saved, but nothing records before T-3.
- **T-7:** `SeriesMapping.ToDto` uses `Settings.Map!` and fails for a ready map until then. The new error codes still become 400 in `ApiExceptionHandler`. A path limit of 1.5 comes back from the database as 1.50: equal as a value, but JSON would show the zero.

## Choices the plan leaves open
- The domain checks the recording settings too (`RecordingFilter.Check`, called by `Series.Create`). A path condition with *turn limit reached* is reported for `Outcome`, from > to for the `...From` field. T-7 should name the same fields.
- "Exactly one source" uses the existing check of `EpisodeSetupValidator`: its setting is `Map`, its text names `Map` and `InitialState`.
- `RecordedEpisode` also rejects an unknown actor of a step and a repeated object id.
- `RecordingSummary.ShortestPath` is nullable like the column, although every recorded episode has one.

## Deviations
None.

## Open questions
None.

## Sources
- Optional complex types need at least one required property; all three groups and the nested `From` have one: https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-10.0/whatsnew (EF Core 10; confirmed with 11.0.1 by the check above).
- A string property maps to `jsonb` as it is: https://www.npgsql.org/efcore/mapping/json.html. The page does not mention converters; confirmed by the check above.
- Initializer kept for a null JSON column: https://github.com/dotnet/efcore/issues/40004 (seen only as a search result, not read in full).
