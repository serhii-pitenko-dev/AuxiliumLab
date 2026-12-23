# Implement 2: T-3 and T-4

Both tasks are done. Nothing of T-5 or later, nothing committed.

## T-3: live run (Simulation)
- **`LiveRunKeeper`** (`Application/LiveRuns/`): at most one live run, one lock that is only held for a moment. The end is decided once, at the end of `RunAsync`, and is written to the log before anybody can see it.
- **Stop** requests the cancellation under the lock, waits outside of it and answers by the state of the live run it stopped, also when another one has taken its place meanwhile. Two stops at the same time both get 204.
- **Failure**: code, last applied step + 1, and the TraceId from `Activity.Current` at the line that writes the `Error`.
- **Expiry**: 10 minutes from the end or the last read (live run, `current`, steps, map), by single timers. A save does not count as a read.
- **Save**: settings and seed first, then `IStartSeries` with the key `live:<id>`. *Saved* is logged only when a series was created.
- **Shutdown**: cancels, waits, and allows no other start.
- `IGetDefaultThreads` (D-9), `StepLimits` with `MaxTake` = 100.

## T-4: Host and Api.Dtos
- Controllers `LiveRunsController`, `PresetsController`, `OptionsController`; steps and maps in `RecordingsController`; `PagedListDto<T>` for the series, `items` and `total` for the recordings.
- `RequestKeyHeader`: a wrong, empty or repeated `Idempotency-Key` is 400 with the field `idempotencyKey`.
- `ApiExceptionHandler` has the status of all seven codes of D-12.
- `LiveRunShutdownService` calls `ILiveRunShutdown`. It gives up waiting when the shutdown of Host takes too long, like a `BackgroundService`.
- There were no comments about SignalR in `src/`. `docs/architecture/overview.md` still mentions it (T-11).

## Endpoints
Errors are `ProblemDetails` with `code`; 400 also has `errors` by field. An id that cannot be read is 400.

| Request | Body or query | Success | Refusals besides 400 |
|---|---|---|---|
| `GET /api/options` | - | 200 `OptionsDto` | - |
| `GET /api/presets` | - | 200 `PresetDto[]`, by name | 503 |
| `POST /api/presets` | `SavePresetDto` | 201 `PresetDto`, no `Location` | 409 `PresetNameTaken`, `PresetLimitReached`; 503 |
| `DELETE /api/presets/{id}` | - | 204 | 404 `PresetNotFound`; 409 `LastPreset`; 503 |
| `POST /api/live-runs` | `StartLiveRunDto`, can be empty | 201 `LiveRunStartedDto` | 409 `LiveRunStateConflict` |
| `GET /api/live-runs/current` | - | 200 `LiveRunDto`, or 204 | - |
| `GET /api/live-runs/{id}` | - | 200 `LiveRunDto` | 404 `LiveRunNotFound` |
| `GET /api/live-runs/{id}/steps` | `StepRangeDto`: `from`, `take` | 200 `PagedListDto<ViewedStepDto>` | 404 `LiveRunNotFound` |
| `GET /api/live-runs/{id}/state` | `MapAfterStepDto`: `step` | 200 `MapDto` | 404 `LiveRunNotFound`, `StepNotPlayed` |
| `POST /api/live-runs/{id}/stop` | - | 204 | 404 `LiveRunNotFound`; 409 `LiveRunStateConflict` |
| `POST /api/live-runs/{id}/save` | - | 201 or 200 `SeriesStartedDto` | 404 `LiveRunNotFound`; 409 `LiveRunStateConflict`; 503 |
| `POST /api/series` | `StartSeriesDto`, header `Idempotency-Key` | 201 or 200 `SeriesStartedDto` | as before |
| `GET /api/series` | `PageDto`: `skip`, `take` | 200 `PagedListDto<SeriesDto>` | 503 |
| `GET /api/series/{id}/recordings` | `PageDto` | 200 `RecordingListDto` | 404 `SeriesNotFound`; 503 |
| `GET /api/series/{id}/recordings/{number}/steps` | `StepRangeDto` | 200 `PagedListDto<ViewedStepDto>` | 404 `SeriesNotFound`, `RecordingNotFound`; 500 `RecordingUnreadable`; 503 |
| `GET /api/series/{id}/recordings/{number}/state` | `MapAfterStepDto` | 200 `MapDto` | the same and 404 `RecordingStepNotFound` |

The other endpoints have not changed.

### DTOs
- `OptionsDto`: `Processors`, `Brains`, `DefaultBrain`, and as `LimitsDto(Min, Max, Default?)`: `Episodes`, `Width`, `Height`, `BlockSharePercent`, `MaxTurns`, `ActorSpeed`, `Threads`; `Recording`: `RecordingOptionsDto`.
- `RecordingOptionsDto`: `Outcomes`, `Steps`, `Path`, `PathDecimals`, `Maximum` (`Steps`, `Path`, `Maximum` are `LimitsDto`).
- `IEpisodeSettingsDto`: `Width?`, `Height?`, `BlockSharePercent?`, `MaxTurns?`, `ActorSpeed?`, `Brain?`. Implemented by `StartSeriesDto`, `StartLiveRunDto` (+ `Seed?`) and `SavePresetDto` (+ `Name`). An omitted value gets its default.
- `PresetDto`: `Id` (long), `Name` and the six settings.
- `LiveRunStartedDto(Id, Seed)`; the id is a `Guid`.
- `LiveRunDto`: `Id`, `State` (Running, Completed, Failed, Stopped), the six settings, `Seed`, `Steps` (played until now), `Turns?` (null while running), `Outcome?`, `Failure?`: `LiveRunFailureDto(Code, Step, TraceId?)`.
- `ViewedStepDto(Number, Turn, Actor, ActorPosition, Action, Result, Changes)`; `ActorPosition` is the cell before the step. `Changes`: `ObjectShiftDto(Id, From, To)`. Cells are `PositionDto(X, Y)`. Action and result in lower case, as in `RecordedStepDto`.
- `PagedListDto<T>(Items, Total)`; `RecordingListDto`: `Items`, `Total`, `Maximum?`, `Matching?`.

## Files
- `src/AiSandBox.Simulation/`: `Contracts/`, `Application/LiveRuns/`, `Application/Commands/{Start,Stop,Save}LiveRun/`, `Application/Queries/{GetLiveRun,GetLiveRunSteps,GetLiveRunState,GetDefaultThreads}/`, `Infrastructure/LiveRunIds.cs`, `SimulationModule.cs`
- `src/AiSandBox.SharedKernel/ErrorCodes.cs`: `LiveRunNotFound`, `LiveRunStateConflict`, `StepNotPlayed`
- `src/AiSandBox.Host/`: `Controllers/`, `LiveRuns/`, `Presets/`, `Series/`, `Validation/`, `ErrorHandling/ApiExceptionHandler.cs`, `Program.cs`
- `src/AiSandBox.Api.Dtos/`
- New tests: `LiveRunTests`, `HeldEpisodeRunner` (Simulation); `LiveRunsApiTests`, `PresetsApiTests`, `OptionsApiTests` (Host)
- Adapted: `SeriesTestHost` (own brain, wrapped runner, live runs), `SeriesApi` (headers), `SeriesApiTests`, `ResultsApiTests`; in IntegrationTests `OldSeriesTests`, `SeriesReadyMapsTests`, `SeriesRecordingsTests`, `SeriesRequestTests` (also the total), `SeriesResultsTests`

## Checks
| Check | Result |
|---|---|
| `dotnet build AiSandBox.slnx --no-incremental` | 0 warnings, 0 errors |
| `check-references.ps1` | no violations |
| Unit tests | 826 passed (733 before): Simulation 549, Decision 5, Statistics 11, Host 261 |
| `LiveRunTests` and `LiveRunsApiTests` | 5 more runs each, all passed |
| Integration: `OldSeriesTests`, `SeriesRequestTests`, `SeriesReadyMapsTests`, `SeriesRecordingsTests`, `SeriesResultsTests` | 25 passed |

- The other integration classes were not run.
- **On PostgreSQL through HTTP**, with a throwaway test, now deleted: a live run saved four times at once gives one series, whose recorded steps and last map have the same JSON as the live run; presets listed, saved, refused, deleted; the id of the live run as `Idempotency-Key` gives another series. **No permanent test covers this yet (TT-3).**
- Seven deliberate faults in `LiveRunKeeper` (for example a read that does not count, a shutdown that does not wait) each made a unit test fail.
- Read before the code: ASP.NET Core *Hosted services* and *Routing*, FluentValidation *Including Rules*. It allows `Include` only for validators of the same type, so the common rules are in a generic base class.

## Deviations from the plan
1. **`IEpisodeSettingsDto`** is one type more: three requests have the same six settings, and share their rules (`EpisodeSettingsValidator<T>`) and their mapping. The rules of `StartSeriesDto` moved there unchanged.
2. **Start and the queries of a live run are synchronous** (`Execute`): they only touch memory. Stop, save and shutdown are asynchronous.
3. **`Turns` is there for every ended live run**, also a stopped or failed one, as requirement 21 says "of an ended one": the turn of the last step.

## For the next tasks
- `StepRangeDto` has no constant for 100, because `Api.Dtos` cannot see `StepLimits`. An omitted `take` is 100.
- The in-memory server of the tests drops a header without a value; the empty key is therefore tested on Kestrel.

## Open question
- `GET /api/options` does not have the limits of a preset name (1 to 50), because requirement 20 does not list them. *Save as preset* (T-7) can rely on the 400 with the field `name`, or the architect adds them.
