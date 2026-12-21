---
paths:
  - "src/AiSandBox.UI.Web/**"
---
# Frontend

- References only `AiSandBox.Api.Contracts`. Talks only to Host over HTTP and SignalR.
- Simplified structure, no onion layers.
- Prefer native Blazor/C#; JavaScript interop only with a clear reason.
- Blazor WebAssembly. Series system errors are shown on their own tab.
- Uses `ErrorCodes` from `AiSandBox.SharedKernel` (reached through Api.Contracts) and no other SharedKernel type.
- The API client turns an error `ProblemDetails` into one `ApiException(code)`; the UI switches on the code. No exception type per error.
- UI internal architecture and component library (MudBlazor proposed): TBD (ADR, before feature 0005, UI).
