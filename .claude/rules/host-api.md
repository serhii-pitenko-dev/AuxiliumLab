---
paths:
  - "src/AiSandBox.Host/**"
  - "src/AiSandBox.Api.Dtos/**"
---
# Host and API DTOs

- `AiSandBox.Host` is the only external door and the composition root: API endpoints, DI. No domain logic here. Register each context through its public `<Context>Module.Add<Context>(...)`; never reference a context's internal types.
- Validate API DTOs with FluentValidation here, before mapping them to context contracts.
- The in-process event bus comes with the first feature that needs it, implemented here (ADR 0003).
- API uses MVC controllers, not minimal API.
- A series or training never runs inside an HTTP request: the endpoint saves it as `Queued` and returns its id and seed at once. The hosted service of Host only runs `IQueueWorker` with the stopping token; the worker (`QueueWorker`), the one queue of both (`QueueCoordinator`) and its commands are in Simulation.
- The progress of a series or training is read from the database through the API; no messages per step for a series. The UI polls; SignalR is not used (ADR 0005). Figures come from Statistics, recordings from Simulation; Host only maps them.
- Paged lists have one answer shape, `PagedListDto<T>`: `items` and `total` (all items with the same filters, from the same moment). The order always ends with a unique field such as the id. Filters are typed parameters, each validated. `skip`/`take`; keyset paging only after a measurement shows that `skip` is too slow. No OData or similar framework.
- Errors: one `IExceptionHandler` maps `AppException` to `ProblemDetails` with the error code; FluentValidation failures to 400 with field errors; a request that the server refuses (body too large) to its own status with `ValidationFailed`; anything else to 500 without details and with a full log entry. An unreadable recording is an `AppException` with 500 and an `Error` in the log.
- 503: `DatabaseNotReady` means nothing changed, `DatabaseLost` means the outcome of the command is unknown, `TrainerNotAvailable` means a training or an experiment was not started because the trainer is off.
- The text of the trainer is only in `GET /api/trainings/{id}`: never in an error answer or in the log of the API errors (ADR 0006).
- `modelId` stands wherever a brain is given or answered, of the hero or of the enemies, only with the brain `TrainedModel` and only a model of that side; answers have the name of the model too.
- On worker start no series is resumed: one still `Running` becomes `Interrupted` and waits for the user (ADR 0003). A training still `Running` becomes `Failed` ("interrupted"); it is never resumed (ADR 0006).
- `AppException` and `ErrorCodes` live in `AiSandBox.SharedKernel`. Exceptions never cross HTTP: only `ProblemDetails` with the code does.
- `AiSandBox.Api.Dtos` holds the DTOs for the UI and references only `AiSandBox.SharedKernel`. Map context contracts to these DTOs in Host; never expose context types to the UI.
