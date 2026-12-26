# ADR 0005: UI architecture

Status: accepted
Date: 2026-12-23, extended by feature 0019 (charts) on 2026-12-26

## Context
ADR 0003 chose Blazor WebAssembly and left open how the UI is built inside, which components it uses, and how it watches a single episode. Feature 0005 is the first real UI: a live run, recordings, series and figures. There is one user on the own computer (`docs/product-vision.md`), and agents write most of the code, so the structure must be easy to recognize and to check.

## Decision

### Structure of `AiSandBox.UI.Web`
- **MudBlazor** for everything it has a component for: menus, tables, forms, dialogs, notifications, drawers, virtualized lists. Own components only for what it does not have: the map, the player and the charts. Reason: one consistent set of components under MIT, written in C#, so that our code needs no JavaScript.
- **Folders by feature:** `Features/<Area>/`, with a page, its components and its logic together. What all pages share is in `Api/` and `Shell/`.
- **One typed API client.** Pages do not use `HttpClient`. Time limits, retries and the translation of errors into `ApiException(code)` are in one place.
- **State lives in the page,** or in a small scoped service when several components need it (notifications, whether the server is available). No Fluxor, no MVVM.
- **Logic that is not drawing is in plain C# classes,** not in `.razor` files, so that it can be tested without a browser and without rendering.

### Progress by polling, no SignalR
A page reads what it shows and reads again 5 seconds after the last read has ended. There is one user, the progress of a series is saved about once a second anyway, and since spec 0008 there is no event bus that could feed a hub. What cannot change, such as the figures of completed series, is read once and again on request. Polling needs no connection state, no reconnecting and no second way for the same data.

### Live run as its own mode
- A live run is one episode that Host plays in its memory, at full speed, while the UI follows at its own speed. It is not a series: it does not wait in the queue, works without a database and leaves nothing behind unless the user saves it. Saving starts a series of one episode with the same seed.
- Host keeps one live run at a time.
- The pace belongs to the UI: play, pause, step back and jump do not reach the engine.

### Steps are read in pieces
A live run and a recording are viewed in the same way: steps from a number on, at most 100 at a time, and the map after any step. The browser keeps only what is near the shown step. An episode can have 100,000 steps, and later more objects will move in each of them.

### Charts as own SVG
The charts are drawn by own Blazor components as SVG. The charts of MudBlazor were tried for spec 0019: the points are in the right places, but lines have no tooltip, an axis has no lower end that can be set, and there are no marks for the stages. Scales, positions, colours and texts are calculated in plain classes and tested by numbers; the components only draw what has changed.

### Presets in the database, limits in code
Presets are data of the user and are stored. Limits and defaults of the settings are rules: they stay in code, and `GET /api/options` gives them to the forms from the same place the validators use.

## Rejected alternatives
- **SignalR for progress and for the live run:** see above. It can come later for a feature that needs a push.
- **Fluxor or MVVM:** more types and indirection for pages that share almost no state.
- **Other component libraries, or none:** own tables, dialogs and virtualized lists are work without a benefit for this product.
- **A live run paced by the server** (one step at a time on request): stepping back and jumping would need a history anyway, and a slow or closed page would hold an episode open.
- **All steps of an episode in one answer:** 11 to 12 MB as JSON for the longest episode (measured for spec 0008), kept in the browser.
- **OData, Gridify, Sieve or GraphQL for lists:** a few lists with few filters. One answer shape and written rules (`.claude/rules/host-api.md`) are enough.

## Consequences
- What a page shows can be a few seconds old.
- A restart of Host loses the live run that was not saved.
- The UI depends on MudBlazor; its major versions have to be followed.
- Behavior of components is tested with bUnit, logic with unit tests; what is drawn is only seen in a browser until the end-to-end tests of feature 0006.
