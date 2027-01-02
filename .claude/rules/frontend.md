---
paths:
  - "src/AiSandBox.UI.Web/**"
  - "tests/AiSandBox.UI.Web.UnitTests/**"
---
# Frontend (ADR 0005)

- References only `AiSandBox.Api.Dtos`. Talks only to Host over HTTP.
- Simplified structure, no onion layers. Folders by feature: `Features/<Area>/` has the page, its components and its logic; shared code is in `Api/` (client, retries, `ApiException`) and `Shell/` (layout, menu, notifications, polling, error texts).
- MudBlazor first: an own component only when MudBlazor has none (the map, the player, the charts). Follow its official example for the scenario.
- Logic that is not drawing (texts, rounding, stepping, retries, paging) is in plain C# classes, not in `.razor` files. State lives in the page or in a small scoped service; no Fluxor, no MVVM.
- Y grows from bottom to top everywhere (glossary, Coordinates). Only the code that draws the grid flips Y.
- Charts are own SVG (`Features/Statistics/Charts/`): plain classes calculate positions, colours and texts, components only draw. A missing value is a gap or a mark, never 0; shares are calculated from counts.
- Prefer native Blazor/C#; JavaScript interop only with a clear reason.
- Pages never use `HttpClient`, only the one typed client. Progress is polled: read again 5 seconds after the last read has ended, while the page is open; what cannot change any more is read once. No SignalR.
- Reads are retried (1, 2, 4 seconds), then the bar *unavailable* stays until a read succeeds. Commands are never sent twice; the only exceptions are the starts of a series, of a training and of an experiment, which have a request key.
- Never show the text of an exception or a stack trace: the error code in words, from the one table of codes, and a step and a TraceId where there is one. Errors of the program are only in the log of Host. One exception: the text of the trainer on the page of its training, as plain text, never as markup and never in a notification (ADR 0006).
- All texts of the UI are in English, with the terms of the glossary; numbers in the English format, times local. Time comes from `TimeProvider`.
- Uses from `AiSandBox.SharedKernel` (reached through Api.Dtos) only `ErrorCodes`, and `EnemyAmount` and `EnemyWay` for the number of enemies on a map and the room for them; no other SharedKernel type.
- The API client turns an error `ProblemDetails` into one `ApiException(code)`; the UI switches on the code. No exception type per error.
