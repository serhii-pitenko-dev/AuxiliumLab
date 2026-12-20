---
paths:
  - "src/AiSandBox.Web/**"
---
# Frontend

- References only `AiSandBox.Api.Contracts`. Talks only to Host over HTTP and SignalR.
- Simplified structure, no onion layers.
- Prefer native Blazor/C#; JavaScript interop only with a clear reason.
- Hosting model (Server vs WebAssembly), UI architecture, component library (MudBlazor proposed): TBD (ADR).
