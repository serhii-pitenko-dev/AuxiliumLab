---
paths:
  - "src/AiSandBox.Host/**"
  - "src/AiSandBox.Api.Contracts/**"
---
# Host and API contracts

- `AiSandBox.Host` is the only external door and the composition root: API endpoints, SignalR hubs, DI. No domain logic here.
- Host forwards `StepCompleted` to the UI over SignalR and serves statistics queries from Statistics.
- `AiSandBox.Api.Contracts` holds DTOs and SignalR event models for the UI and references no other project. Map context contracts to these DTOs in Host; never expose context types to the UI.
- Controllers vs minimal API: TBD.
