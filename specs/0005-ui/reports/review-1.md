# Review report 0005-ui, round 1

Saved by the Architect from the report of the reviewer; finding ids R-1 and R-2 are RV-1 and RV-2 in `state.md`.

Reviewed commit: `21e98e74fbdf956c5e107442d2d772f7ae04a1a2` (HEAD of `feature/0005-ui`), whole feature, diff `2a55843..21e98e7`. Production code last changed in `58bb01f`; the later commits change only tests and reports.

**Verdict: approve.** No blocker, no major finding, 2 new minor findings.

All production code of the diff was read. Of the test code only parts of UI.Web.UnitTests were read; for the rest the reviewer relied on the coverage table and the run in `test-1.md`. The full build, the unit tests and the integration tests were not repeated.

## Mechanical checks

| Check | Result |
|---|---|
| `pwsh -NoProfile -File engineering/check-references.ps1` | ran, no violations, exit 0 |
| No `Random.Shared`, `new Random(`, `Guid.NewGuid(`, `DateTime.Now`, `DateTime.UtcNow` in `Domain/` and `Application/` | pass. The only hits in `src` are outside them: `AiSandBox.Simulation/Infrastructure/LiveRunIds.cs:7` (plan D-3) and `AiSandBox.UI.Web/Api/SeriesStart.cs:13` (UI) |
| `Domain/` has no `using` of `Infrastructure` or an external library | pass (only `System*`, `AiSandBox.SharedKernel`, own `Contracts`) |
| Only Host and the migration runner call `Add<Context>` | pass (`AiSandBox.Host/Program.cs:61-63`, `AiSandBox.Migrations/Program.cs:16-17`) |
| Host uses no `AiSandBox.UI.Web` type | pass (only the `ProjectReference`, `AiSandBox.Host.csproj:25`) |
| `AppException` subtypes take their codes from `ErrorCodes` | pass |
| Commands and queries (ADR 0004) | folders: pass. No query uses an aggregate repository. Two points differ from the letter of the ADR, both decided in the plan: finding R-2 |
| Names match the glossary | pass |

## Acceptance criteria
- All 36 criteria are in the coverage table of `test-1.md` with the method of the spec. The `test` and `one-off` ones are reported as passed.
- **AC-23 [manual] is still pending with the user.** It does not block this review, but the feature is not fully verified before it.

## Review focus of the plan
No defect found by reading, beyond the findings below and the known TD-1 to TD-3.
- **Live run (`LiveRunKeeper`):** the end is decided once under the lock, and nothing waits inside it. Stop, replace, expiry, save and shutdown fit together.
- **Recording in memory (`RecordingKeeper`):** a deletion during a load is not lost, and a failed load is not kept.
- **Request key:** it is looked up first in the transaction. A violation of the unique index leads to a second look and is not treated as a loss of the database.
- **Presets:** the limit, the unique name and the last preset are checked under the table lock.
- **Commands from the UI:** sent once. Only the start of a series is repeated, with the same key and content.
- **Player:** the window of steps and the journal are bounded, and late answers are dropped.
- **Errors:** no exception text reaches the API or the UI.

**Double click on *Run*** (Start series and Run page): two starts were suspected, because validation is awaited before the busy flag is set. A temporary bUnit test disproved it. The button is already disabled when the first click returns, and one request is sent on each page.

## Open findings from earlier rounds
None (round 1). TD-1, TD-2 and TD-3 are known and not repeated.

## New findings

**R-1, minor: opening the *Resume* dialog removes the bar while the database is still away.**
- Location: `src/AiSandBox.UI.Web/Features/Series/Executions/ResumeDialog.razor:41`
- Requirement: 4 (in the accepted reading: only a read that needs the database removes the bar) and 5 (history).
- Problem: the dialog reads the options without `needsDatabase: false`, so this read counts as proof that the database is back. The same read in `Features/EpisodeForms/EpisodeFormPage.cs:22-30` has the argument, and `implement-5.md` says that reads of the options say nothing about the database.
- Proof: temporary bUnit test in a clone. The series list failed with 503 until the bar was on, then *Resume* was clicked. The bar went away and the history got *Server and database are available again.* With the fix below the same test passed.
- Why it matters: the page says that the database is back when it is not, just as the user is about to send a command that needs it. The bar returns after the next failed read of the list, and the history then has a false pair of entries.
- Suggested fix: `Poll(Api.GetOptionsAsync, answer => options = answer, untilSuccess: true, needsDatabase: false);` plus a test in `ExecutionsPageTests`.
- If the user does not confirm the reading of requirement 4, this finding falls away together with the rule.

**R-2, minor: ADR 0004 does not mention two exceptions that the plan makes.**
- Locations, under `src/AiSandBox.Simulation/Application/`:
  - `Queries/GetLiveRunState/GetLiveRunStateHandler.cs:9`, `Queries/GetLiveRunSteps/GetLiveRunStepsHandler.cs:9`, `Queries/GetRecordingState/GetRecordingStateHandler.cs:11`, `Queries/GetRecordingSteps/GetRecordingStepsHandler.cs:10`: they work on `ViewedEpisode`, a type of `Domain/`, through the two keepers.
  - `Commands/StartSeries/StartSeriesHandler.cs:15`, `Commands/SaveLiveRun/SaveLiveRunHandler.cs:15`: they return `StartedSeries(Id, Seed, Created)`, not only an id.
- Requirement: ADR 0004, Decision ("It never goes through `Domain/`"; "returns nothing or the id of what it created").
- Problem: the approved plan decides both (D-1, D-2, D-5, D-6), and the code follows the plan. The ADR still states the rule without exception.
- Why it matters: the ADR says that its rules hold only as well as review applies them. The next reviewer has to report the same places again, or the exception spreads without a decision. The code does no harm: no aggregate or repository is loaded for a query, and `Seed` and `Created` are needed for the answer of the API.
- Suggested fix: amend ADR 0004 with one or two sentences (queries may read what a singleton of `Application/` keeps in memory; a command that creates may also return the seed and whether it created something). For the first point, moving `ViewedEpisode` to `Application/Viewing/` would do as well. No change of behaviour is needed.

## Verdict
**Approve.** R-1 is a one-line fix with a test. R-2 is a change of documentation.
