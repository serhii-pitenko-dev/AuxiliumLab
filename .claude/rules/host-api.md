---
paths:
  - "src/AiSandBox.Host/**"
  - "src/AiSandBox.Api.Dtos/**"
---
# Host and API DTOs

- `AiSandBox.Host` is the only external door and the composition root: API endpoints, SignalR hubs (from feature 0005), DI. No domain logic here. Register each context through its public `<Context>Module.Add<Context>(...)`; never reference a context's internal types.
- Validate API DTOs with FluentValidation here, before mapping them to context contracts.
- From feature 0008 Host implements the in-process event bus (`IEventPublisher`, `IEventHandler<TEvent>` from SharedKernel), thread-safe.
- API uses MVC controllers, not minimal API.
- A series never runs inside an HTTP request: the endpoint saves it as `Queued` and returns its id and seed at once. The hosted service of Host only runs `ISeriesWorker` with the stopping token; the worker itself, its queue and its commands are in Simulation.
- The progress of a series is read from the database through the API; no messages per step for a series. SignalR comes with feature 0005, statistics queries with feature 0008.
- Errors: one `IExceptionHandler` maps `AppException` to `ProblemDetails` with the error code; FluentValidation failures to 400 with field errors; anything else to 500 without details and with a full log entry.
- 503 of the series API: `DatabaseNotReady` means nothing changed, `DatabaseLost` means the outcome of the command is unknown.
- On worker start no series is resumed: one still `Running` becomes `Interrupted` and waits for the user (ADR 0003). Every training run still `Running` is marked `Failed` ("interrupted") and reported to the UI (training run: see glossary; it is never resumed).
- `AppException` and `ErrorCodes` live in `AiSandBox.SharedKernel`. Exceptions never cross HTTP: only `ProblemDetails` with the code does.
- `AiSandBox.Api.Dtos` holds DTOs and SignalR event models for the UI and references only `AiSandBox.SharedKernel`. Map context contracts to these DTOs in Host; never expose context types to the UI.
