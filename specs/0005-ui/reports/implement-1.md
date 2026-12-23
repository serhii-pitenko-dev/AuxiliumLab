# Implement 1: T-1 and T-2

Both tasks are done. Nothing of T-3 or later, nothing committed.

## T-1: request key, presets, list with total
- **Request key.** `StartSeriesCommand.RequestKey`; `IStartSeries` returns `StartedSeries(Id, Seed, Created)`. The lookup is the first thing in the transaction. A violation of `IX_series_request_key` becomes the internal `RequestKeyTakenException`, and the handler looks once more. *Accepted* is logged only for a new series.
- **Presets.** Aggregate `PresetList`, entity `SavedPreset`, commands `SavePreset` and `DeletePreset`, query `ListPresets`. `ISeriesUnitOfWork.LockPresetsAsync` opens the transaction, locks the table and loads. `SeriesDatabase.ChangeWithoutCoordinatorAsync` reuses the time limit and turns a loss before the save into `DatabaseNotReady`.
- **Unique values.** `DatabaseErrors.GuardSaveAsync` recognizes exactly the two index names. Every other violation is still a loss.
- **Lists.** `SeriesList(Items, Total)`, both read in one snapshot. The HTTP answers of Host have not changed.
- **Migration** `20261223112842_Ui`: `request_key` with its unique index, table `presets`, *Default* by SQL without an id.
- New codes: `PresetNotFound`, `PresetNameTaken`, `PresetLimitReached`, `LastPreset`.

## T-2: viewing an episode
- **`ViewedEpisode`**: one writer, many readers; the lock is held only to take or publish the array and the count.
- **`RecordingKeeper`** (`Application/Viewing/`): one entry, a load that belongs to no request, a failed load is not kept, 10 minutes by single timers.
- `CancelSeries` and `DeleteRecordings` drop the entry in a `finally`. A reader reads again when anything was dropped during its load, also when another recording had taken the place of its entry.
- Queries `IGetRecordingSteps` and `IGetRecordingState`. A step beyond the last one is the existing `RecordingStepNotFound`.

## Files
- `src/AiSandBox.Simulation/`: `Contracts/`, `Domain/`, `Application/`, `Infrastructure/`, `SimulationModule.cs`
- `src/AiSandBox.SharedKernel/ErrorCodes.cs`, `src/AiSandBox.Migrations/Simulation/Migrations/`
- `src/AiSandBox.Host/Controllers/SeriesController.cs`, `src/AiSandBox.Host/Series/RecordingMapping.cs` (only adapted)
- New unit tests: `PresetListTests`, `PresetTests`, `SeriesRequestKeyTests`, `ViewedEpisodeTests`, `RecordingKeeperTests`, `RecordingViewTests`; more cases in `SeriesTests` and `DatabaseErrorsTests`
- Adapted: `InMemorySeriesStore`, `SeriesTestHost`, `SeriesRecordingTests`, `SeriesReadyMapTests`; in Host.UnitTests `SeriesApi`, `ResultsApiTests`; in IntegrationTests `MigrationRunnerTests` (3 to 4), `OldSeriesTests`

## Checks
| Check | Result |
|---|---|
| `dotnet build AiSandBox.slnx --no-incremental` | 0 warnings, 0 errors |
| `check-references.ps1` | no violations |
| `has-pending-model-changes`, both contexts | none |
| Unit tests | 733 passed (676 before): Simulation 524, Decision 5, Statistics 11, Host 193 |
| New tests with threads or timing | 5 more runs, all passed |
| Integration: `MigrationRunnerTests`, `OldSeriesTests`, `SeriesRequestTests`, `SeriesReadyMapsTests`, `SeriesRecordingsTests`, `SeriesResultsTests`, `SeriesCommandTests` | 52 passed |

- The other integration classes were not run.
- **PostgreSQL behavior** was checked with a throwaway test class, now deleted: 10 rounds of two requests at the same time for each limit of the presets, a key that is committed while the second start waits for it (the running series goes on, no loss in the log), six starts at the same time, the total of the list. **No permanent test covers this yet; it is TT-3.**
- Seven deliberate faults in the new code (for example no drop after a deletion, no second look for the key) each made a unit test fail.
- Read before the code: PostgreSQL 18 `LOCK`, EF Core *Transactions*, Npgsql `PostgresException`. The documented ways are used, no workaround.

## Deviations from the plan
1. **`PresetSettings`** is one public type more than the contract table has: the settings without a name and an id, used by `Preset` and `ISavePreset`.
2. **`RecordingList`** already has `Items` and `Total` instead of `Page` and `Recordings`. The contract table names it, but the files of T-4 do not include Simulation. `RecordingListDto` is unchanged.
3. **`ISavePreset` returns only the id** (rule for commands). T-4 can build the answer of the 201 from the request.
4. **Two checks in the domain that the plan does not name**, because PostgreSQL would refuse the value and that would look like a lost database: the length of the request key (1 to 100), and a preset name with the character U+0000 (400).
5. **`OldSeriesTests`** expects 2 applied migrations instead of 1: its database is one of 0007.

## For T-3 and T-4
- `ApiExceptionHandler` does not know the four preset codes yet and would answer 400.
- The characters of the key and the limit of 100 for `take` are not checked in Simulation; `GetSteps` only refuses values below 1. There is no constant for the 100 yet.
- `InMemorySeriesStore` has `HoldRecordingRead`, `RecordingReads` and `SeriesSave.Presets` for the tester.
- Presets are sorted by the upper-case name with the collation of the database.

## Open questions, blockers
None.
