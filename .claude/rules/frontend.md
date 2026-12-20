---
paths:
  - "src/AiSandBox.Web/**"
---
# Frontend

- References only `AiSandBox.Api.Contracts`. Talks only to Host over HTTP and SignalR.
- Simplified structure, no onion layers.
- Prefer native Blazor/C#; JavaScript interop only with a clear reason.
- Blazor WebAssembly. Error codes come from `AiSandBox.Api.Contracts`; series system errors are shown on their own tab.
- UI internal architecture and component library (MudBlazor proposed): TBD (ADR, before feature 0005, UI).
