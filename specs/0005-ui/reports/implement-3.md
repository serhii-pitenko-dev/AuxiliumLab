# Implement 3: T-5 and T-6

Both tasks are done. Nothing of T-7 or later, nothing committed.

## How a page uses the shared classes
| Class | What a page does with it |
|---|---|
| `Shell/PollingComponent` | Base of a page or dialog: `@inherits PollingComponent`. Gives `Api`, `Reader`, `Commands`, `Notifications`, `Time`, `Closing`. Disposing it ends its reads without a message. |
| `Poll(read, show, handle, limit, untilSuccess)` | In `OnInitialized`. Reads now and 5 s after the end of every read, then calls `show` and renders. Returns the `Poller`. `handle` returns true when the page deals with a failure itself (404 of figures, live run gone). `untilSuccess`: for options and presets, read again only after a failure or on `ReadNow`. |
| `Poller.ReadNow()` | After a command, or when the shown page of a table changes. A running read is ended, its answer dropped, then it reads again. |
| `Api/ApiReader` | `Reader.ReadAsync(read, limit, Closing)` for reads that are not polled (steps, maps, comparison). Figures: `ApiReader.FiguresLimit`. |
| `Api/CommandSender` | `await Commands.SendAsync(token => Api.StopSeriesAsync(id, token))` throws `ApiException`; never sent twice; goes on when the page is left. |
| `Commands.StartSeriesAsync(start)` | `new SeriesStart(dto)` is one start with its key. Up to four tries. *Try again* is the same call with the same object; a new start is a new object. An unknown outcome stays in the object until a try succeeds. |
| `Api/ApiException` | `Code`, `TraceId`, `GetFieldError("threads")`, `IsUnavailable` (the bar shows it), `IsUnconfirmed` (*Could not confirm*). `NoAnswer` is the one code of the UI itself. |
| `Shell/Notifications` | `Success`, `Warning`, `Error(exception, "Series 16")`. |
| `Shell/ErrorTexts.Get(code)` | The one table; also for the failure of a live run. |
| `Shell/Paging` | `Skip`, `Size`, `PageCount`, `GoTo`; `Accept(total)` is false when the page is gone: then `ReadNow`. |
| `Shell/Format`, `LimitTexts`, `Routes` | Numbers, times, durations, *—*; hint and error of a limit; all addresses. |
| `Shell/PageHeader`, `BusyButton`, `ConfirmDialog.AskAsync`, `TraceIdText` | Title, button of a command, question before a command, TraceId with copy button. |
| `Api/SeriesStates`, `Features/Series/SeriesTexts` | States of a series; outcome, map source, recording settings and failure reason in words. |

`IApiClient` has all endpoints of the feature. `Features/Series/Executions/ExecutionsPage.razor` is the example of a page, `ResumeDialog.razor` of a form.

Tests: `UiTestContext` (`await using`; fake clock, `FakeApi`, page in the layout), `TestData`. `FakeApi` answers only the calls that T-5 and T-6 need; the others throw until a task adds them.

For the next tasks:
- `MudNumericField` silently changes a value outside `Min`/`Max`. So the forms must not set them, but use `Validation` with `LimitTexts.GetError`, as in `ResumeDialog`.
- An error of the server is shown under its field through the same `Validation`, as long as the field has the refused value.
- In bUnit `ClickAsync` waits for the end of the event handler. When the test holds the command back or a dialog is open, use `Click`.

## Files
- New: `src/AiSandBox.UI.Web/{Api,Shell,Features}/`, `UiServices.cs`; `tests/AiSandBox.UI.Web.UnitTests/`
- Changed: `App.razor`, `Program.cs`, `_Imports.razor`, `wwwroot/index.html`, `wwwroot/css/app.css`, `AiSandBox.UI.Web.csproj`, `Directory.Packages.props`, `AiSandBox.slnx`, `engineering/check-references.ps1` (the new test project)
- Deleted: `Layout/`, `Pages/` (home page of 0001; the layout and *Not found* are in `Shell/` now)

## Checks
| Check | Result |
|---|---|
| `dotnet build AiSandBox.slnx --no-incremental` | 0 warnings, 0 errors |
| `check-references.ps1` | no violations |
| Unit tests | 916 passed (826 before): Simulation 549, Decision 5, Statistics 11, Host 261, UI.Web 90 |
| UI.Web tests | 10 runs in a row passed; after them only the bell and the colours changed, and the tests ran once more |

Integration tests were not run: no backend code changed.

**In a browser.** bUnit cannot show whether the app starts, so I ran it once in a headless Edge (language `uk-UA`, no internet), with my own Host on another port and a throwaway PostgreSQL container, all removed. Seen to work: the root and every menu item; no request to another server; stop, resume, cancel, stop all; the card; tooltips; the last existing page; copying a TraceId; the bar after the database was stopped (17 s, because every try waits for Host) and its end 1 s after the container was started again. This does not replace OC-2 and OC-4.

## Deviations from the plan and choices
1. **`BlazorWebAssemblyLoadAllGlobalizationData`** in the project file. With D-17 alone the app does not start when the language of the browser is not `en-US` (seen with `uk-UA`; Microsoft documents the property). It loads more culture data at the start.
2. **`PollingComponent`** is one class more than D-13 to D-16 name. Without it every page would repeat the disposal of its pollers and the handling of a fault in a loop that nobody awaits.
3. **`ReadNow` also cancels the running read**, D-16 only waits for its end. Otherwise a page could wait for the retries of an outdated read. Two reads still never overlap.
4. **Table with `Items` and `MudPagination`**, not `ServerData`: the poller decides when to read. Both are official examples. 20 series per page, the spec names no number.
5. **`ConfirmDialog`** follows the official template dialog, because the ready message box has no red button. The button that does nothing is called *Back*: *Cancel* would be ambiguous in *Cancel series*.
6. **The end of the bar is a `Warning` entry**, because the history has only errors and warnings.
7. **Warnings are yellow** (`UiTheme`); MudBlazor's own colour is orange. Buttons are written as in the spec, not in capitals.
8. A successful answer that cannot be read counts as no answer.

## Please look at
- Executions with a long running series for a minute: does the table stay calm while it is polled (widths of the columns, hover, tooltip)?
- The bar under the app bar when the page is scrolled, and the messages over the buttons of the lowest rows.
- The card and the dialogs in a narrow window: the table has no layout for small screens.
- The four pages that have only a title.

## Open question
- "Any successful read removes the bar" also holds for reads that need no database (options, live run). On the Run page without a database the bar can therefore go away and come back when presets are read again. I followed the text; T-7 and T-10 will show whether it disturbs.
