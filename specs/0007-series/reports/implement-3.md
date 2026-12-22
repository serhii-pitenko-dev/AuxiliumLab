# Implement 3: T-7, T-8

Date: 2026-12-22. T-7 and T-8 are done. Not committed.

## State
- `dotnet build AiSandBox.slnx --no-incremental`: 0 warnings, 0 errors. `check-references.ps1`: no violations.
- On the final code: unit tests 355 passed, run 3 times (Host 98, Simulation 252, Decision 5; Host had 38). `AiSandBox.IntegrationTests` 10 passed, run once (9 before; the new one is AC-2).

## Files
- `src/AiSandBox.Api.Dtos/`: `StartSeriesDto`, `SeriesStartedDto`, `ResumeSeriesDto`, `ListSeriesDto`, `SeriesDto`.
- `src/AiSandBox.Host/`: `Controllers/SeriesController.cs`; `Series/SeriesMapping.cs`, `Series/SeriesWorkerService.cs`; three validators in `Validation/`; `ErrorHandling/InvalidRequest.cs` (the one 400 shape), `ErrorHandling/ApiExceptionHandler.cs`; `Program.cs`; `appsettings.json`; `FluentValidation` 12.2.0 in the project and `Directory.Packages.props`.
- Tests: `HostFactory` moved from `AiSandBox.Host.UnitTests` to `tests/Shared` and compiled into both projects that start Host; `SeriesApiTests` (Host, no database); one test in `LoggingTests`; `SeriesHost`, `SeriesTests` and `PostgresServer.CreateMigratedDatabaseAsync` (integration).

## EF Core's own log
Checked with the real Host process. EF Core logged two `Error`s of its own at every failed access, so every 5 seconds: `Database.Connection` + `Query` (closed port), `Database.Command` + `Query` (no tables), `Database.Command` + `Update` (lost during a series). The override `Microsoft.EntityFrameworkCore: Fatal` is set. Repeated afterwards for the closed port and the loss during a series: one `Warning` for the loss, one that it is back, one for the interrupted series, nothing of EF Core. The case without tables was not repeated.

## Database of the tests
- Host is started in tests only by `HostFactory` (also through derived factories) and `HealthTestHost`. `HostFactory` sets the connection string last, empty by default, and so hides user secrets and environment; a test checks it through a derived factory. `HealthTestHost` clears all sources and needed no change; Host works there without the section `Series`.

## Requests with `curl`
Real Host process, own `postgres:18` container (removed), connection string only in the environment of that process.

| Request | Answer |
|---|---|
| `POST /api/series` with the largest seed | 201, id, the same seed, `Location: .../api/series/2` |
| `GET /api/series`, `?skip=1&take=1`, `GET /api/series/2` | 200 |
| `POST /api/series/1/resume` without body and content type; with `{"threads":2}` | 204 |
| the same for a running and for a completed series | 409 `SeriesStateConflict` |
| `POST /api/series/1/stop`; `POST /api/series/stop`, twice | 204 |
| `DELETE /api/series/1`, then `GET` and stop of it | 204, then 404 `SeriesNotFound` |
| no body, unreadable body, number too large, 99 threads, id `abc`, `skip=x` | 400 `ValidationFailed` with the field |
| `GET` and `POST` without a database | 503 `DatabaseNotReady` |
| `/api/unknown` | 404 |

Found by it and fixed: the message of an unreadable body was empty. Checked by the unit tests afterwards, not again with `curl`.

## Choices
- The name of the field is empty (`""`) when the body as a whole cannot be read, as ASP.NET Core does it.
- An answer never has the text of the JSON reader, because it names .NET types. The messages of FluentValidation are always English; by default they follow the language of the computer.
- The brain is accepted in any case (`random`), but not as a number. JSON numbers in quotes are accepted (default of ASP.NET Core).
- `BackgroundServiceExceptionBehavior.Ignore`: the framework logs an exception of the worker service and Host goes on. The service itself has no code for it. It does not restart the worker, which handles its own faults. .NET 10 and later run all of `ExecuteAsync` in the background, so it does not delay the start.
- The limits of `take` are constants of `ListSeriesDto`, because no context has them.

## For the Architect
- `.claude/rules/tests.md` should say that `HostFactory` is in `tests/Shared` and also used by the integration tests.
- **Open: 415.** A body with a wrong or missing content type gives 415 as `ProblemDetails` without a code (ASP.NET Core's own answer). I left it, because the spec does not list 415. If "a body that cannot be read" includes it, it must become 400.
- **Open: 503 in the log.** Serilog's request line is an `Error` for every status from 500, so also for each 503 of the series API. That is the existing behavior of `/api/health/database`. In addition each 404, 409 and 503 writes a `Warning` with a stack trace, as every `AppException` did before.

## For the tester
- `SeriesHost.StartReadyAsync(database, token, configure)` starts Host and waits until commands are accepted; `Start` does not wait (AC-16). `configure` replaces services (brain, `ProcessorCount`, an `ILogEventSink` to collect the log). A second `SeriesHost` on the same database is a restart; disposing is a normal shutdown.
- Test classes that use it need `[DoNotParallelize]`.
- `SeriesApiTests` already has the values just outside every limit, but the accepted limit values only in part (AC-5).

## Sources
- `InvalidModelStateResponseFactory`: https://learn.microsoft.com/en-us/aspnet/core/web-api/?view=aspnetcore-11.0
- `BackgroundService` since .NET 10: https://learn.microsoft.com/en-us/dotnet/core/compatibility/extensions/10.0/backgroundservice-executeasync-task
- FluentValidation: https://docs.fluentvalidation.net/en/latest/aspnet.html, `start.html`, `localization.html`, `built-in-validators.html`
- `AllowInputFormatterExceptionMessages`, `BackgroundServiceExceptionBehavior`: XML documentation of ASP.NET Core 11.0.1
