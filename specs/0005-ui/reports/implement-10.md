# Implement 10: RV-5, RV-6, RV-7 (review round 3)

All three are fixed. Nothing committed. Only the UI and its tests are changed; no package or project reference added. One question at the end.

## What changed
- **RV-5** (`RecordingPages.ReadNeighbourAsync`):
  - The search now begins at the page that the opened episode is on at that moment, and goes to the page next to it only when the neighbour is not there. This is also right when the opened recording is no longer in the list: it then finds the nearest number before or after it.
  - One addition to the suggested fix: a recording can also be saved between these two reads, with the same wrong result. When the total differs between them, the search begins again. It ends, because a running series only adds recordings, up to its maximum.
  - Cost: a move to another page of the list reads two pages instead of one.
- **RV-6** (`RecordingsPage.ReadChosenAsync`): `pages`, `Episode` and `move` are taken into local variables before the first await. The answer for what was left is dropped by the poller, as before.
- **RV-7** (`ErrorTexts`): *The live run is gone: it was cancelled, replaced, not read for a while, or Host was restarted.*

**The other pages** (by reading): nothing to fix.
- `SeriesFiguresPage`: the compared id is taken before the await, and the table is never replaced.
- `ExecutionsPage`: both lists are taken before the first await.
- `RunPage`: the read and the commands work with the live run they began with, and `Clear` compares it with the shown one. After a start, `live` is set right before it is used.

## New tests
Run first without any fix: 5 failed, the 340 old ones passed. With the fixes all 345 pass.

| Test | Without its fix |
|---|---|
| `PreviousOneIsFoundWhenARecordingWasSavedSinceTheLastPoll` (59 to 98, 79 opened, 58 saved) | 78 is not opened |
| `PreviousOneIsFoundWhenARecordingIsSavedDuringTheSearch` | 78 is not opened; also with the suggested fix alone, without the comparison of the totals |
| `PreviousOneIsFoundWhenTheOpenedOneIsNoLongerInTheList` (all deleted, the resumed series has 1 to 30 and 120 to 149) | 30 is not opened |
| `AnswerAfterTheSeriesWasLeftForTheEmptyPageIsDropped` (from `?series=16` to `/recordings`, then series 16 again) | `NullReferenceException` |
| `EveryCauseOfALiveRunThatIsGoneIsNamed` | the old text |

## Checks
- Build of the solution: 0 warnings, 0 errors. Reference check (`pwsh`): exit 0.
- Unit tests, all passed: UI.Web 345 (5 times), Simulation 570, Host 289, Statistics 14, Decision 5.
- Not run: integration tests (only the UI changed) and a browser.
- No web research: none of the three findings is about the behavior of a library.

## Question
A smaller gap of the same kind remains **within** a page, and I did not change it, because the finding is only about the way to another page. When the shown page has a neighbour, `RecordingsPage.Move` opens it at once, without a read. Example: 2, 5 and 9 are recorded, 9 is opened, and 7 is saved since the last poll. *Previous* then opens 5 and skips 7. In the same way, the buttons learn of a new first or last recording only at the next poll.

Reading before every move would close the first part. But then every click waits for an answer, and without the database *Previous* and *Next* no longer move at once. I would leave it as it is. **Do you agree?**
