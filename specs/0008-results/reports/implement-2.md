# Implement 2: T-3, T-4, T-5

Date: 2026-12-22. T-3, T-4 and T-5 are done. No blockers. Nothing is committed. T-6 to T-8 are not started.

## Checks
| Check | Result |
|---|---|
| `dotnet build AiSandBox.slnx --no-incremental` | 0 warnings, 0 errors |
| `engineering/check-references.ps1` | no violations |
| Pending model changes, both contexts | none |
| Unit tests | 525 passed (Simulation 422, five runs; Host 98; Decision 5); 472 before |
| `AiSandBox.IntegrationTests`, one run | 47 passed |

**Check on a server** (temporary test with the real module, own `postgres:18` container; both removed):
- A series from JSON that records, a series from a step of it, deletion twice, cancel of the source, resume: all as expected.
- The list of recordings does not select the body. The number of recordings is a subquery in the statement of the series.
- The totals equal hand-calculated ones: a median with a fraction, sums above 32 bits, a result without a shortest path, no path at all, no results.
- A ready map with an unknown version: `Failed` with `ReadyMapUnreadable`, one `Error`, and `GetSeriesResults` gives null for the map.
- 1,000,000 results through `IGetSeriesResults`: 0.37 to 0.39 s.

**Do the tests find the faults?** I put four faults in, one at a time; each made at least one test fail: bytes not counted down, no save signal at the byte limit, last transaction limited by the number of results only, worker not woken after an unreadable map.

**Not checked by me:**
- The speed without recording (AC-19). By design it adds a null check per episode, one comparison under the lock and one empty list per save; nothing per step.
- A batch committed between the statements of one query (AC-4). The code uses one `REPEATABLE READ` transaction as in P3, but no test of mine commits in between.
- The longest recording (OC-1, OC-2).

## Files
- **T-3:** new `Application/Recordings/` with `RecordingFormat`, `EpisodeRecorder`, `RecordingPlaces`, `RecordingBuffer` (the 16 MB, registered with `TryAdd` like `ProcessorCount`); `SeriesRun`, `SeriesCoordinator`.
- **T-4:** `StartSeriesHandler`; new `Commands/DeleteRecordings/`; `SeriesLog`; `Series.CheckRecordingsCanBeDeleted`; comments of `IStartSeries` and `ICancelSeries`.
- **T-5:** new `Queries/ListRecordings/`, `GetRecording/`, `GetSeriesResults/`, `Queries/SavedBody.cs`; `SavedSeries`, `SeriesProgress`, `SeriesReader`; registrations in `SimulationModule`.
- **Tests:** new `RecordingFormatTests`, `SeriesRecordingTests`, `SeriesRecordingBufferTests`, `SeriesReadyMapTests`; `InMemorySeriesStore`, `SeriesTestHost`, `SeriesBrain` and `SavedSeriesTests` extended.

## Choices the plan leaves open
- **Next choice after an unreadable map:** the coordinator sets the signal the worker waits for, so the worker chooses again at once. A command that waits for the lock can come in between.
- **A ready map that can be parsed but is not a valid state** (for example two actors) counts as unreadable too. Otherwise every episode would fail and the reason would be the limit of failed episodes.
- **Negative step** in the command: `InvalidEpisodeSetupException` for `StartFrom`. The number of sources is checked before the lock and the database.
- **Accepted message:** `map generated`, `map from JSON` or `map from step 40 of episode 345 of series 12`, then `recording off` or the settings.
- `GetRecordingHandler` uses `RecordingFormat`, which returns the domain type `RecordedEpisode` (D-3). The handler reads only its contract values, but strictly this is an indirect use of `Domain/` in a query.

## For the next runs
- **T-6:** a series with a ready map whose `SeriesResults.ReadyMap` is null has an unreadable map; `Progress.ReadyMap` tells the two cases apart.
- **T-7:** for a ready map the command needs `Settings.Map = null`; its default is a generated map, and two sources are rejected. `SeriesMapping.ToDto` still fails for a ready map. `RecordingUnreadable` still becomes 400 and `Warning` in `ApiExceptionHandler`.
- **Tester:** `SeriesTestHost(bufferBytes: ...)` lowers the limit; `ReplaceReadyMap` and `ReplaceRecording` of the store damage saved data. The store in memory returns no totals.

## Deviations
None.

## For the architect to decide
- **A new warning at every start of Host, from T-2.** EF Core logs twice that `SavedReadyMap.Body` and `SavedRecording.Body` have a value converter but no value comparer. It does no harm, because a body never changes. A comparer in `Infrastructure/JsonBody.cs` should remove it; I left it, because it is outside T-3 to T-5.

## Sources
- Missing constructor parameters are errors only with `RespectRequiredConstructorParameters`: https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/required-properties
- Null in a list is not checked for classes, so the elements are structs: https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/nullable-annotations
- A struct needs `[JsonConstructor]`: https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/immutability
- `SqlQuery<T>` for a type outside the model: https://learn.microsoft.com/en-us/ef/core/querying/sql-queries

All four are also confirmed by the tests or by the check on the server.
