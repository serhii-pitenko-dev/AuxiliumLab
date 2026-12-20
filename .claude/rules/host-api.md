---
paths:
  - "src/AiSandBox.Host/**"
  - "src/AiSandBox.Api.Contracts/**"
---
# Host and API contracts

- `AiSandBox.Host` is the only external door and the composition root: API endpoints, SignalR hubs, DI. No domain logic here. Register each context through its public `<Context>Module.Add<Context>(...)`; never reference a context's internal types.
- Validate API DTOs with FluentValidation here, before mapping them to context contracts.
- Host implements the in-process event bus (`IEventPublisher`, `IEventHandler<TEvent>` from SharedKernel), thread-safe.
- API uses MVC controllers, not minimal API.
- A series never runs inside an HTTP request: the endpoint queues it and returns a `seriesId` at once. Host hosts the background worker that runs series and passes a `CancellationToken` so a series can be cancelled.
- Host forwards progress (`StepCompleted`, through its own event handler) and the series result to the UI over SignalR and serves statistics queries from Statistics. Which progress goes to the UI (every step vs only for a single episode watched live): TBD ("Still open" in ADR 0003, before spec 0004).
- Errors: one `IExceptionHandler` maps `AppException` to `ProblemDetails` with the error code; FluentValidation failures to 400 with field errors; anything else to 500 without details and with a full log entry.
- The worker has its own single error handling point: catch, log, mark the series `Failed` with an error code, write an error record (series, episode, code, message, time, TraceId), notify the UI over SignalR.
- On worker start: resume series by rerunning only unfinished episodes; mark every training run still `Running` as `Failed` ("interrupted") and report it to the UI (training run: see glossary; it is never resumed).
- `AppException` and `ErrorCodes` live in `AiSandBox.SharedKernel`. Exceptions never cross HTTP: only `ProblemDetails` with the code does.
- `AiSandBox.Api.Contracts` holds DTOs and SignalR event models for the UI and references only `AiSandBox.SharedKernel`. Map context contracts to these DTOs in Host; never expose context types to the UI.
