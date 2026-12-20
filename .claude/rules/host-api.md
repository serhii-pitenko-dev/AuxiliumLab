---
paths:
  - "src/AiSandBox.Host/**"
  - "src/AiSandBox.Api.Contracts/**"
---
# Host and API contracts

- `AiSandBox.Host` is the only external door and the composition root: API endpoints, SignalR hubs, DI. No domain logic here.
- A series never runs inside an HTTP request: the endpoint queues it and returns a `seriesId` at once. Host hosts the background worker that runs series and passes a `CancellationToken` so a series can be cancelled.
- Host forwards progress (`StepCompleted`) and the series result to the UI over SignalR and serves statistics queries from Statistics.
- Worker mechanism (hosted service, queue type, persistence, restart behavior): TBD (ADR).
- `AiSandBox.Api.Contracts` holds DTOs and SignalR event models for the UI and references no other project. Map context contracts to these DTOs in Host; never expose context types to the UI.
- Controllers vs minimal API: TBD.
