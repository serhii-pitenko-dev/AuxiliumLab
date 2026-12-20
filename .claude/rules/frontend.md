---
paths:
---
# Frontend (Blazor WASM) rules

Applies to: the Web project (glob TBD until solution project names are agreed).

- Prefer native Blazor/C#; JavaScript interop only with a clear reason.
- UI library: TBD (MudBlazor proposed). Use its components before custom ones.
- Components call the API through typed clients; no business logic in components.
- TBD
