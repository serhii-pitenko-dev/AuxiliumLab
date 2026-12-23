# Review report 0005-ui, round 4

Reviewed commit: `587efbc7b61b85d0a1b88a64bc135373a365d069` (HEAD of `feature/0005-ui`), changes `b1ddd84..587efbc`. It builds on `review-3.md` (whole feature at `b1ddd84`).

**Verdict: approve.** RV-5 to RV-8 are fixed. There are no new findings.

- **Affected criteria:** AC-24 (Recordings: *Previous*, *Next*, the address) and the text of requirement 7 (a live run that is gone). AC-23 [manual] is still pending with the user.
- **Production code changed:** `RecordingPages.cs`, `RecordingsPage.razor`, `ErrorTexts.cs`. Nothing in the contexts, Host, project files or migrations.
- **How I checked:** by reading, plus the reference checker and read-only git and grep. I built nothing and ran no tests; test evidence is `test-4.md` (1,340 passed). The commit after the fixes changes nothing in `src`. Repository unchanged.

## Mechanical checks

| Check | Result |
|---|---|
| `pwsh -NoProfile -File engineering/check-references.ps1` | exit 0, no violations |
| No `Random.Shared`, `new Random(`, `Guid.NewGuid(`, `DateTime.Now`, `DateTime.UtcNow` in `Domain/` and `Application/` | pass, 87 files. The hits elsewhere in `src` are the allowed ones of round 3 (`Infrastructure/LiveRunIds.cs:7`, Web `Api/SeriesStart.cs:13`) |
| `Domain/` has no `using` of `Infrastructure` or an external library | pass (only `System.*`, SharedKernel, its own `Contracts`) |
| Only Host and the migration runner call `Add<Context>` | pass (`AiSandBox.Host/Program.cs:62-64`, `AiSandBox.Migrations/Program.cs:16-17`) |
| Host uses no `AiSandBox.UI.Web` type | pass (only the `ProjectReference`, `AiSandBox.Host.csproj:25`) |
| `AppException` subtypes take their codes from `ErrorCodes` | pass (all 16) |
| Commands and queries (ADR 0004) | pass. No file in `Application/Queries/` names `Domain`, a repository or a unit of work. No command or query has changed since round 3 |
| Names match the glossary | pass, now also *Cancel* and *Stop* of a live run |

## Earlier findings

| Id | State | Checked |
|---|---|---|
| RV-5 (R-5) | fixed | `RecordingPages.cs:94-113`, see below |
| RV-6 (R-6) | fixed | `RecordingsPage.razor:258-276`, see below |
| RV-7 (R-7) | fixed | `ErrorTexts.cs:35-36` names the cancel. It is the only place with this text, and a test compares it exactly |
| RV-8 (R-8) | fixed | Both glossary rows match `ICancelLiveRun` and `IStopLiveRun`: cancel ends and forgets, a saved series stays; stop keeps the steps |
| TD-4 | left, accepted | see the note at the end |

## Focus

**`ReadNeighbourAsync` always ends**
- The search for the page of an episode gets smaller with every read, and it also ends on an empty list.
- The outer loop repeats only when the total changed between two reads that follow each other. A running series only adds recordings, up to its maximum (at most 1,000), and none is ever replaced by another. A deletion is possible only when the series is not running.
- Navigation and closing the page end it through the token.

**No wrong neighbour in realistic cases**
- An equal total does mean that nothing moved: Host counts the total and reads the page in one `RepeatableRead` snapshot (`SeriesReader.cs:62-92`, `:208-215`).
- When the opened episode is on the page read, its neighbour comes from that same snapshot, or from the next page with the same total.
- When it is not on that page, *Previous* can be wrong only if the episode has moved by at least 41 places since the list was shown. I derived this from the code without the tester's numbers, and it matches the limit in TD-4.
- An episode that is no longer in the list gives the nearest number before or after it.

**`ReadChosenAsync` and `Show`**
- After the first await, `ReadChosenAsync` uses only local variables (`id`, `list`, `episode`, `direction`).
- `Show` does read `Episode`, `move` and `pages` again, and this is safe. Every change of them by navigation, by *Previous* or *Next*, or by the choice of a page calls `ReadNow` in the same synchronous step. The poller checks its token directly before `Show`, with no await in between (`Poller.cs:120-126`). So an answer that began before a navigation never gets there.
- If no neighbour is found, the page reads once more without a direction. This cannot become a loop.

**The new tests prove the fixes**
- `...SavedSinceTheLastPoll` and `...NoLongerInTheList` need the new start of the search.
- `...SavedDuringTheSearch` needs the comparison of the totals.
- `AnswerAfterTheSeriesWasLeftForTheEmptyPageIsDropped` also proves that the page goes on reading afterwards.
- In `NeighbourIsTheRightOneWhileRecordingsAreAdded` the expected value is taken from the list as it was at the last read, so it is the true neighbour. A limit on the number of reads catches a search that does not end.
- `test-4.md` shows each of them failing without its fix.

## New findings
None.

**Note on TD-4 (not a finding, no action needed):** "needs 42 threads" is exact only as long as no episode failed.
- Failed episodes have no result and are run again after a resume. So up to *threads - 1 + `Series:FailedEpisodesLimit`* earlier recordings can still come.
- With the default limit of 10 that is 21 for 12 threads and 33 for 24 threads, still below 41. So the conclusion holds on this computer.
- It would no longer hold with a much higher `FailedEpisodesLimit`, for example 30 with 12 threads.

## Verdict
**Approve.** No blocker, no major and no new minor finding.
