# Review report 0005-ui, round 2

Saved by the Architect from the report of the reviewer; finding ids R-3 and R-4 are RV-3 and RV-4 in `state.md`.

Reviewed commit: `f2fb9760f85ad7e2c4a3a784d028cb7c60e878ea` (HEAD of `feature/0005-ui`), diff `21e98e7..f2fb976`. Production code last changed in `083c2af`. Builds on `reports/review-1.md` (whole feature, `21e98e7`).

**Verdict: approve.** No blocker, no major finding. TD-1, TD-2, TD-3, RV-1 and RV-2 are fixed. There are 2 new minor findings: R-3 is a small regression from the fix of TD-2, R-4 is the wording of ADR 0004.

Criteria that the changes affect: AC-3, AC-7, AC-16, AC-17, AC-19, AC-31. AC-22 was measured again in `test-2.md`. AC-23 [manual] is still pending with the user.

**What the reviewer ran**
- The reference checker, in the repository.
- 3 temporary tests in a clone, because an endless loop in `GetAsync` would be a blocker. UI.Web and its test project built there with 0 warnings.
- The full build and the 1,209 tests were not repeated; for those the reviewer relied on `test-2.md`.

## Mechanical checks

| Check | Result |
|---|---|
| `pwsh -NoProfile -File engineering/check-references.ps1` | exit 0, no violations |
| No `Random.Shared`, `new Random(`, `Guid.NewGuid(`, `DateTime.Now`, `DateTime.UtcNow` in `Domain/` and `Application/` | pass. The only hits in `src` are the two known ones outside them: `LiveRunIds.cs:7` and `SeriesStart.cs:13` |
| `Domain/` has no `using` of `Infrastructure` or an external library | pass |
| Only Host and the migration runner call `Add<Context>` | pass (`AiSandBox.Host/Program.cs:61-63`, `AiSandBox.Migrations/Program.cs:16-17`) |
| Host uses no `AiSandBox.UI.Web` type | pass (only the `ProjectReference`, `AiSandBox.Host.csproj:25`) |
| `AppException` subtypes take their codes from `ErrorCodes` | pass |
| Commands and queries (ADR 0004) | pass with the amended ADR; for its wording see R-4. No handler has changed since round 1 |
| Names match the glossary | pass (new: `LiveRunProgress`) |

## Earlier findings

| Id | State | Checked |
|---|---|---|
| TD-1 (D-1) | fixed | `RunPage.razor:149-153` |
| TD-2 (D-2) | fixed, all three cases | `Journal.cs:52-63`, `StepPieces.cs:33-71`; side effect: R-3 |
| TD-3 (D-3) | fixed, also the second place | `EpisodePlayer.cs:262-264`, `LiveRunProgress.razor` |
| RV-1 (R-1) | fixed | `ResumeDialog.razor:41`. All other reads of the UI were checked; none that works without the database lacks `needsDatabase: false` |
| RV-2 (R-2) | fixed: both exceptions are in ADR 0004, the rule and the reviewer file | wording: R-4 |

## Questions of the Architect

**`StepPieces` and `Journal`**
- **Endless loop: no.**
  - Each wait begins at most one read of its own and then returns its answer, however short. It goes round again only after a read that another call began.
  - A finished read is out of `reads` before its waiters go on. This relies on the single thread of the browser, as before.
  - Temporary test: 20 waits for a step that never comes. All ended, with at most 20 reads.
- **A read that fails** gives its exception to every waiter; none tries again.
- **A live run that is gone or replaced:** a 404 ends the read. A replaced one is closed, which cancels the token of its reads.
- **The same piece twice at once: no.** The check and the entry in `reads` have no wait between them. The same test never saw two.
- **Limit of kept lines: holds.** At most 10 pieces of at most 100 steps. A request holds only its own few pieces until it is answered.
- **Indexes: safe.** `ReadAsync` filters by step number, so `newest - step.Number` is always inside the array. Temporary test: a source that answers with steps shifted by 37 caused no exception and no line of a wrong step. The old code failed this test.

**`EpisodePlayer.JumpAsync`: safe**
- Only `PlayerPart` listens to `Changed`. Its parts compare and draw; none starts a jump or closes the player.
- During the event the old step and map are still consistent and `Target` is still set, so the page shows *reading step N*.
- A late answer is dropped before `Report` (line 260).
- A recording has its end from the beginning, so `Report` changes nothing.

**`MarkGone` after `current`: cannot hit a live run that has just been started or saved**
- A successful start calls `Show` and then `state.ReadNow()` with no wait between them. An older answer of `current` therefore arrives either while nothing is shown or after its round was cancelled, and is dropped.
- With a live run shown, `current` is read only after a start without a clear answer. When it then says that there is none, the shown one really is gone, because ids are never used again.
- A save that is still running keeps its own reference and still shows its link.

**ADR 0004:** the sentence about commands says what `StartSeries` and `SaveLiveRun` do. The sentence about queries is not right for recordings: R-4.

## New findings

**R-3, minor: when the read of one piece is refused, the journal also loses the lines that the browser has.**
- Location: `src/AiSandBox.UI.Web/Features/Sandbox/Player/Journal.cs:64-67` and `:79`.
- Requirement: 11 (journal). Also what the code itself promises: `ShownLiveRun.IsGone` (*What the browser has can still be looked at*) and `implement-6.md`, TD-1.
- Problem:
  - `ReadAsync` gives either all steps of a request or an exception. After an `ApiException`, every line that does not come from the player becomes *not available*, also lines whose piece is still kept.
  - Before `083c2af`, `pieces.Find` filled those lines.
- Proof: temporary test. Steps 4801 to 4900 were kept, then the source answered 404 and lines 4810 to 4791 were requested.
  - `f2fb976`: all 20 lines are *not available*.
  - Same test with the old `Journal.cs` and `StepPieces.cs`: only the 10 that were never read.
- Why it matters: after a live run is gone or a recording is deleted, lines that the user has just read disappear when the journal is scrolled to the edge of what is kept. They come back when the user scrolls away from the edge. It needs a refused read, so it is rare, and no wrong text is shown.
- Suggested fix: in the `catch (ApiException)`, fill the lines that are still empty from `pieces.Find(number)`, plus a test like the one above.

**R-4, minor (documentation): ADR 0004 says that a viewed recording is only in memory and has no store.**
- Location: `docs/adr/0004-lightweight-cqrs.md:12`; the short forms *state kept only in memory* in the same file (line *Checked by the reviewer*), `.claude/rules/application.md:12` and `.claude/agents/reviewer.md:33`.
- Requirement: spec, requirement 12 (*the recording that was last opened (read from the database once)*); plan D-5.
- Problem: this is true for a live run. A recording is saved in the database; `RecordingKeeper` (`LoadAsync`) reads it through `IGetRecording` and keeps a copy.
- Why it matters: read literally, the exception does not cover `GetRecordingState` and `GetRecordingSteps`, which are two of the four queries it was written for. The next reviewer could report them again.
- Suggested fix: name both cases; in the short forms *an episode kept in memory for viewing*.
- Optional in the same edit: in the sentence about commands, *can be repeated* could say *has a request key*, which is the only case in the code.

## Verdict
**Approve.** Neither new finding blocks the merge. R-3 is a small fix with a test; R-4 is text only.
