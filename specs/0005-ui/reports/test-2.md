# Test report 0005-ui, round 2

Commit `083c2af`, no uncommitted changes in code or tests. **Passed.** TD-1, TD-2, TD-3 and RV-1 are fixed, also in the extra places that the implementer found. No new defect in production code. All 1,209 tests are green. I changed no test: every fix is covered.

## Open findings from earlier rounds
I took each fix out again in a scratch clone, one at a time, and ran all tests of UI.Web. In every case tests failed, and only tests of that finding or the random test.

| Finding | Steps checked | Fails without the fix | Result |
|---|---|---|---|
| TD-1 (AC-7) | Completed live run shown, *Run*, no answer, `current` gives 204: the page says at once that the live run is gone, *Save* is off, *Run* is on, one start was sent, the old id was not read | `RunPageTests.StartWithoutAnAnswerDoesNotLeaveTheOldOneInPlace` | fixed |
| TD-2 (AC-17), the reported case | Shown step 1581, journal at the border of the kept steps, the next steps answer first: all lines have their text | `JournalTests.StepsThatThePlayerDropsDuringTheReadHaveTheirLines` | fixed |
| TD-2, second case | The journal drops one piece while it waits for another one | `JournalTests.PieceThatIsDroppedDuringTheReadOfAnotherOneHasItsLines` | fixed |
| TD-2, third case | The journal joins a read that began before Host had played the wanted step | `JournalTests.StepsPlayedAfterTheBeginOfARunningReadHaveTheirLines` | fixed |
| TD-3 | 354 steps known, Host has 400, *Go to step* 354, play at 50 per second: 400 steps known after the jump, *One step forward* is active, never *waiting for Host* | `EpisodePlayerTests.ShownStepIsNeverAfterTheLastKnownOneOfALiveRun` | fixed |
| TD-3, second place | The line *N steps played* above the player follows the player, not the last poll | `RunPageTests.ReadStepsAreCountedBeforeTheNextPoll` | fixed |
| RV-1 (AC-3) | Database away, bar on, *Resume* clicked: the bar stays, the history has one entry; the bar goes away with the next successful read of the list | `ExecutionsPageTests.ResumeDialogDoesNotRemoveTheBarOfTheDatabase` | fixed |

- The three cases of TD-2 were taken out together (old `Journal.cs` and `StepPieces.cs`); each case has its own test, and all three failed. `EpisodePlayerRandomTests` also failed without the fix of TD-2 (4 of 12 cases) and without the one of TD-3 (6 of 12).
- RV-1: I also read all other reads of the UI. No other one that works without the database is without `needsDatabase: false`.
- RV-2 is documentation (ADR 0004) and was not part of this round.

**More seeds for TD-2 and TD-3 (one-off, in the clone):** `EpisodePlayerRandomTests` with 300 more seeds, 150 for a recording and 150 for a live run. First run: 298 passed, 2 failed (1020 and 1047, both recordings). The cause is the test, not the player: its random part can end with a jump that is still running while the last step is shown; the test then does not play to the end. With a wait for that jump before playing, all 300 passed. The 12 seeds in the repository do not meet this and always run the same way, so I left the test as it is. Whoever adds seeds puts `Settle();` at the start of `Run.PlayToTheEnd`.

## Coverage
Only what the fixes touch; everything else counts from round 1 (`test-1.md`), and all its tests are green again.

| AC | Method | Tests or check | Result |
|---|---|---|---|
| AC-3 | test | `ApiReaderTests`, `MainLayoutTests`, new `ExecutionsPageTests.ResumeDialogDoesNotRemoveTheBarOfTheDatabase` | pass |
| AC-7 | test | as in round 1, `RunPageTests.StartWithoutAnAnswerDoesNotLeaveTheOldOneInPlace` now without the wait for the poll | pass |
| AC-16, AC-17, AC-19 | test | `JournalTests`, `EpisodePlayerTests`, `EpisodePlayerRandomTests` (now no line may be *not available*, and the shown step is never greater than the number of steps), `RunPageTests` | pass |
| AC-36 | one-off | OC-1 below | pass |
| AC-1, AC-21, AC-22, AC-34 | one-off | OC-2 to OC-5 | for the Architect |
| AC-23 | manual | see below | for the user |

## OC-1
`git diff 58bb01f HEAD`: under `src` only 7 files of `AiSandBox.UI.Web` have changed (one of them new). No project file, no reference, no migration, nothing in `engineering/`. The rest is tests, docs, specs and `.claude`. So the checks of the migrations count from round 1.

| Command | Result |
|---|---|
| `dotnet build AiSandBox.slnx --no-incremental` | 0 warnings, 0 errors |
| `pwsh -NoProfile -File engineering/check-references.ps1` | exit 0, no violations |

## Full test run
`dotnet test --solution AiSandBox.slnx`, no filter, on `083c2af`: exit code 0, 4 min 36 s. No changed test files.

| Project | Passed | Failed | Skipped |
|---|---|---|---|
| Simulation.UnitTests | 551 | 0 | 0 |
| Decision.UnitTests | 5 | 0 | 0 |
| Statistics.UnitTests | 11 | 0 | 0 |
| Host.UnitTests | 265 | 0 | 0 |
| UI.Web.UnitTests | 265 | 0 | 0 |
| IntegrationTests | 112 | 0 | 0 |
| Total | 1,209 | 0 | 0 |

UI.Web.UnitTests, all tests 5 times in a row before it: 265 of 265 each time, exit code 0.

## New defects
None.

## Environment problems
None.

## Manual checks for the user
| Criterion | Steps | Expected |
|---|---|---|
| AC-23 | Start a live run (for example 30x30, 5 steps per second), watch it, step back, click in the journal. Then open a recording and do the same. | Map, trail and journal are easy to follow |

## Notes for the Architect
- `measure.ps1` appeared in the scratch folder while my tests were running. If OC-5 was measured in that time, the processor was under load from them; the full run ended at about 16:29.
- I deleted only my own files there (`tester2-0005*`), by name. The Host on 5091, `src-look`, `run-host.ps1` and all containers were not touched.

## Checks of the Architect (round 2)
- **OC-2 to OC-4** count from round 1: the fixes change no layout, colour or route. Looked at once more in the browser on the new build: live run 30 x 30, pause, two steps back, one forward; map, trail, numbers and journal agree.
- **OC-5** repeated, because the player and the journal have changed. Same recording (100,000 steps, map 100 x 100), Release build of `083c2af`, headless Edge, processor load before it 7.7% on average (21% at most), no tests running.

| What | Round 1 | Round 2 |
|---|---|---|
| Highest speed, 60 s | 89.6 steps/s | 87.9 steps/s |
| *Go to step* 100,000, 5 times | 194 to 233 ms | 187 to 341 ms (in the 341 ms one, Host took 94 ms for `state`; the others at most 239 ms) |
| Journal, 100 places | 7.3 s, no missing line | 7.6 s, no missing line, 199 reads, slowest 5 ms |
| WebAssembly memory | 98.9 to 118.7 MB | 100.2 to 120.3 MB |
| Host memory | 303 to 354 MB | 307 to 333 MB (180 MB before the recording was read) |

One run per round; the differences are small and I count them as noise, not as an effect of the fixes. **Passed.**
