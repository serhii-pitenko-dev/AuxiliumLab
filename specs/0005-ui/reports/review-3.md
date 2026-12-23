# Review report 0005-ui, round 3

Reviewed commit: `b1ddd84eb71fdfd302dd17e34d029e2ea0c5e92c` (HEAD of `feature/0005-ui`), whole feature `2a55843..b1ddd84`. Read in depth: everything new since the last complete review (`f2fb976..b1ddd84`), the code it affects, and the requirements changed in `708e735`. For the unchanged rest I built on `review-1.md` and `review-2.md` and checked it against the changed requirements only.

**Verdict: approve.** No blocker, no major finding. RV-3 and RV-4 are fixed. There are 4 new minor findings: two rare races on Recordings (R-5, R-6) and two texts (R-7, R-8).

Criteria that the changes affect: AC-3, AC-22, AC-24, AC-28, AC-30 to AC-32, AC-37 to AC-39. AC-23 [manual] is still pending with the user.

**What I ran** (in my own clone, with my own PostgreSQL container and my own Host on port 5897; all removed, repository unchanged):
- The reference checker, in the repository.
- 3 temporary UI tests: two failed (R-5, R-6), one passed (one playing loop, see below).
- Lists on 50,000 series, and cancels of live runs over HTTP, some with the request given up.
- Not repeated: the full build and the 1,333 tests. For those I rely on `test-3.md`.

## Mechanical checks

| Check | Result |
|---|---|
| `pwsh -NoProfile -File engineering/check-references.ps1` | exit 0, no violations |
| No `Random.Shared`, `new Random(`, `Guid.NewGuid(`, `DateTime.Now`, `DateTime.UtcNow` in `Domain/` and `Application/` | pass. The only hits in `src` are outside them: `Infrastructure/LiveRunIds.cs:7` and Web `Api/SeriesStart.cs:13` |
| `Domain/` has no `using` of `Infrastructure` or an external library | pass (only `System.*`, SharedKernel and its own `Contracts`) |
| Only Host and the migration runner call `Add<Context>` | pass (`AiSandBox.Host/Program.cs:62-64`, `AiSandBox.Migrations/Program.cs:16-17`) |
| Host uses no `AiSandBox.UI.Web` type | pass (only the `ProjectReference`, `AiSandBox.Host.csproj:25`) |
| `AppException` subtypes take their codes from `ErrorCodes` | pass (all 16) |
| Commands and queries (ADR 0004) | pass. `CancelLiveRun` returns a `Task`. `ListSeriesFigures` uses only contracts. No file in `Application/Queries/` names `Domain`, a repository or a unit of work |
| Names match the glossary | pass, except the meaning of *Cancel* and *Stop*: R-8 |

## Earlier findings

| Id | State | Checked |
|---|---|---|
| RV-3 | fixed | `Journal.cs`, `GetLinesAsync`: after a refused read, empty lines are filled from the kept pieces or the player. By reading; the proof by test is in `test-3.md` |
| RV-4 | fixed | ADR 0004 (Command, Query, *Checked by the reviewer*), `rules/application.md`, `agents/reviewer.md` |

## Review focus

**Cancel of a live run: correct**
- The end is decided once, in `RunAsync` under the lock. A cancel only sets `IsGivenUp` and cancels the token.
- A given up entry gets no expiry timer. One that has ended is forgotten together with its timer.
- A newer live run is never touched: `Find` compares the id under the lock, and the end forgets only when `kept == entry`.
- A save takes settings and seed first, so it gives a whole series or 404.
- Request given up: over HTTP, one cancel that was given up while Host was playing was logged as 499. The live run was still stopped and forgotten, and its id was 404.
- Page: the answer of an older read, a cancel without an answer, a refused cancel and leaving the page are all handled (`RunPage.CancelAsync`, `Lose`, `Clear`).

**Filters: correct**
- Items and `total` use the same filtered query in one snapshot. The header of a request cannot contain the colon of `live:`.
- Indexes are sufficient. With 50,000 series and the 10 live runs at the lowest ids, after the first call:

| Request | Time |
|---|---|
| First page of either list | 11 to 26 ms |
| The mark (`unfinished=true&take=1`) | 6 to 7 ms |
| `skip=49900` | 54 ms |
| Page of 30 figures (series without results) | 126 to 137 ms |

**Series figures: correct**
- `untilSuccess` waits without an end after a success and 5 seconds after a failure.
- A series cancelled between the two reads of Host makes Host read the page again. This ends, because each round needs one more cancelled series.
- Ticks are ids, so they survive a change of the page. `?compare=` reads the series itself and says why it is not ticked.

**Player: correct**
- `WaitAgain` is the only place that starts the loop. Every change of the next step, the speed or the pause goes through it.
- Temporary test: 8 random sequences of 600 actions each, with a clock that counts timers. There was exactly one timer while playing and none while paused. After `Dispose` during playing there was none, and nothing moved.
- Setting speed and pause one after another cannot make a wrong step, because the loop always waits at least 1 ms.

**Recordings:** the search for the page of an episode ends in every case, also when the list becomes empty. History is as decided. Two races remain: R-5 and R-6.

## New findings

**R-5, minor: *Previous* can skip a recording when it goes to another page while the series runs.**
- Location: `src/AiSandBox.UI.Web/Features/Sandbox/Recordings/RecordingPages.cs:91-104` (`ReadNeighbourAsync`).
- Requirement: 13 (*Previous* and *Next* go through the list in its order, also over its pages).
- Problem:
  - It begins with the page before the shown one. If an episode with a lower number was saved since the last poll, all later recordings have moved by one place.
  - The real neighbour is then on the shown page, and the last recording of the page before is one too early. The loop does not notice, because it did find a recording.
- Proof (temporary bUnit test): recordings 59 to 98, episode 79 opened, which is the first of page 2. Episode 58 is saved, then *Previous* is pressed. It opens 77 instead of 78.
- Why it matters:
  - It needs a `Running` series with parallel episodes, the first recording of a page, and a click within the 5 seconds between two polls. So it is rare, and *Next* brings the user back.
  - *Next* itself is not affected: recordings only move to later pages.
- Suggested fix: read the page of the opened episode first (`ReadPageOfAsync`), take the neighbour from it, and only then go to the page next to it. Add the case above as a test.

**R-6, minor: `NullReferenceException` in the polling loop when the series is taken out of the address at an unlucky moment.**
- Location: `src/AiSandBox.UI.Web/Features/Sandbox/Recordings/RecordingsPage.razor:266-272` (`ReadChosenAsync`), with `:204` (`pages = CreatePages()`).
- Requirement: 3 (leaving ends the reads without a message; an old answer is dropped).
- Problem: the field `pages` is checked before the first `await` and used after it. Going from `/recordings?series=16` to `/recordings` (menu item Recordings, or Back) keeps the component and sets `pages` to null. T-14 introduced this; the version of `f2fb976` had no such field.
- Proof (temporary bUnit test): like the existing `AnswerForASeriesThatWasLeftIsDropped`, but the navigation goes to `/recordings`. The late answer gives the exception.
- Why it matters:
  - The exception is not an `ApiException`, so it ends the poller and goes to Blazor. There is no error boundary, so the page shows the error bar of Blazor and has to be reloaded.
  - The real client obeys its token. So it can only happen when the answer has already arrived but has not been handed on, a window of milliseconds in each poll.
- Suggested fix: take `pages` into a local variable in the first check and use that; the same for `Episode` and `move`. Then the next read ends with the cancelled token. Add the test.

**R-7, minor (text): the text for a live run that is gone does not name the new cause.**
- Location: `src/AiSandBox.UI.Web/Shell/ErrorTexts.cs:35`.
- Requirement: 7 (*Cancel*; the UI says that it is gone).
- Problem: *it was replaced, not read for a while, or Host was restarted*. Since D-23 it can also have been cancelled.
- Failure: Run is open in two tabs and *Cancel* is pressed in one. The other tab shows three causes, and none of them is true.
- Suggested fix: *it was cancelled, replaced, not read for a while, or Host was restarted*.

**R-8, minor (documentation): the glossary knows *Cancel* and *Stop* only for a series.**
- Location: `docs/architecture/glossary.md`, rows *Cancel* and *Stop, stop all*.
- Requirement: names match the glossary; new meanings are added in the same change (introduction of the glossary).
- Problem: *Cancel* is defined as deleting a series with its results and recordings *from the database*. `ICancelLiveRun` and the button on Run mean something else: the live run is ended and forgotten by Host, nothing in the database changes, and a series saved from it stays. *Stop* also names only series.
- Why it matters: with the glossary alone, a reader expects that *Cancel* on Run also deletes the saved series.
- Suggested fix: one more sentence in each of the two rows.

## Verdict
**Approve.** None of the four findings blocks the merge. R-5 and R-6 are small changes in one page, each with a test. R-7 and R-8 are text only.
