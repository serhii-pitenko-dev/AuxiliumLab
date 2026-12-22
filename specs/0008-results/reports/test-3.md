# Test report 0008-results, round 3

Branch `feature/0008-results` at `b542c66`. Two new tests (3 cases) in existing files, not committed. No production code was changed.

## Result
**Passed. RV-1, RV-2 and RV-3 are fixed, no valid recording became unreadable, and there are no new defects.**

| Suite | Tests | Runs | Failed |
|---|---|---|---|
| Simulation.UnitTests | 467 | 1 | 0 |
| Host.UnitTests | 193 | 1 | 0 |
| Statistics.UnitTests | 11 | 1 | 0 |
| Decision.UnitTests | 5 | 1 | 0 |
| IntegrationTests | 84 (81 old, 3 new) | 2 | 0 |

`dotnet build AiSandBox.slnx --no-incremental`: 0 warnings, 0 errors. `engineering/check-references.ps1`: exit code 0, no violations.

## Coverage
Only what this round checked. The other criteria keep the result of `test-1.md` and `test-2.md`; all their automated tests passed again.

| AC | Method | Evidence | Result |
|---|---|---|---|
| AC-12, unreadable recordings | test | `SavedRecordingWithAnImpossibleStateIsAnErrorOfTheServer` (new), `SavedRecordingOfVersion1IsAnsweredAndADamagedOneIsAnError`, `RecordingFormatTests.WrongValueIsUnreadable` | pass |
| AC-13, AC-15, start from a step or from JSON | test | `RecordingsOnAnUnusualMapCanBeReadAndStartedFrom` (new, 2 cases), `EveryEpisodeStartsFreshFromTheStep`, `InitialStateOfAnAnswerIsAcceptedUnchanged` | pass |
| AC-14, invalid sources | test | `SourceThatIsNotValidSavesNothing` (a step on the exit is 400), `InvalidStateAsJsonIsRejectedWithItsProblem` | pass |
| AC-21, build and references | one-off | above; the migration part was not repeated, no migration has changed | pass |

## Open findings from earlier rounds

| Id | Result |
|---|---|
| RV-1 | fixed |
| RV-2 | fixed |
| RV-3 | fixed |

RV-4 was not part of this round.

The checks below ran against real Release Hosts with my own `postgres:18` container.

### RV-1: long lists in `map.objects`
A new Host for every body. "Peak" is the peak working set of Host before and after the request.

| Body | Answer | Time | Peak |
|---|---|---|---|
| 1 MB, 200,000 `null` | 400, 280 bytes, one error for `map.objects` | 90 ms | 146 to 155 MB |
| 3 MB, 1,000,000 `{}` | 400, 280 bytes, one error for `map.objects` | 0.26 s | 144 to 201 MB |
| 10,000 `{}` | 400, 421 bytes, the four fields of `map.objects[0]` | 76 ms | 150 to 155 MB |
| largest valid map: 100x100, actor, exit and 9,998 blocks | **201** | 0.49 s | 150 to 178 MB |
| the same map with one object more | 400, 280 bytes, one error for `map.objects` | 100 ms | 146 to 152 MB |

- In the review the first two bodies took 1.7 s with 512 MB and 14.6 s with 5.7 GB.
- 10,000 objects are the most a valid map can have: every cell has one, and only one. This series ran and was recorded, its recording could be read, and another series started from it.

### RV-2: a body above the limit

| Request with 31 MB | Answer | Log, exception handler |
|---|---|---|
| `POST /api/series`, with `Content-Length` | 413, `ValidationFailed` | 1 `Warning`, 0 `Error` |
| the same, chunked | 413, `ValidationFailed` | 1 `Warning`, 0 `Error` |
| `POST /api/series/{id}/resume` | 413, `ValidationFailed` | 1 `Warning`, 0 `Error` |

- There was no `Error` line of any kind; the request line is `Information`. The answer names nothing internal.
- A body of 29.9 MB with `episodes` 0 is still an ordinary 400 for `episodes`. Host went on and ran a series afterwards.

### RV-3: recordings damaged by SQL
Twelve kinds of damage in recordings of a real series: an object outside the grid, a negative position, width 0, width -1, height 101, a width too small for the objects, no exit, no actor, two exits, no objects, the first change to (-7, 900), the last change one cell outside.

- **Each one:** viewing it and starting from steps 0, 1 and the last one gave 500 `RecordingUnreadable`, with exactly one `Error` of the exception handler per request. No series was created.
- **Step on the exit** of an intact recording: 400 `InvalidEpisodeSetup`.
- **With all of them in the series:** the list had all 60 entries, the statistics and an intact recording were answered, the deletion was 204 and left 0 recordings and all 60 results.

**Outside the finding, as the implementer reported:** a change that moves the actor onto a block is still accepted. Viewing gives 200, a start from that step 400 `InvalidEpisodeSetup`. I do not count it as a defect: requirement 6 does not name it, and the finding asked only for changes outside the grid.

## No valid recording became unreadable
The build before the fix (`15ce7c7`) wrote 2,280 recordings and answered each one. The new build then read the same database.

| Recordings of a series with | Viewed | Started from |
|---|---|---|
| generated maps: 2x1, 100x1, 2x100 (50% blocks), 10x10 default, 10x10 (50%), 37x8, 100x100 without blocks and with 50% | 1,880 | 423 |
| a map from JSON, ids up to 2,147,483,647, exit and actor between the blocks | 200 | 56 |
| the last step of a recording of the series before | 200 | 55 |

- All 2,280 answers were identical to those of the old build.
- All 534 new series ran on exactly the state after the chosen step (0, middle, last but one, last), with the same ids and the same order. My script calculated that state itself.
- 26 starts from the last step of a won episode were refused with 400, as they should be.

## Tests
New, in `tests/AiSandBox.IntegrationTests`:
- `SeriesRecordingsTests.SavedRecordingWithAnImpossibleStateIsAnErrorOfTheServer`: six kinds of damage in the real database, viewed and started from three steps; one `Error` each, no series, list and deletion work. The implementer's tests check only the reading of the format, not the start, which answered 400 before. On `15ce7c7` it fails at its first check: viewing gives 200 instead of 500.
- `SeriesReadyMapsTests.RecordingsOnAnUnusualMapCanBeReadAndStartedFrom`: unusual ids and order, and the full 100x100 map with 10,000 objects; three series in a row, each from a recording of the one before. It passes on `15ce7c7` too: it guards against a check that is too strict.

Already covered by the implementer, so nothing was added:
- **RV-1:** `SeriesMapsApiTests.ListWithMoreObjectsThanAGridHasCellsIsOneError`, `ListWithAsManyObjectsAsAGridHasCellsIsLookedAt`, and the new rows about several damaged objects.
- **RV-2:** `SeriesApiTests.BodyThatIsTooLargeForTheServerIsAnErrorOfTheClient` (real Kestrel), `RequestThatTheServerRefusesKeepsItsStatus`.
- **RV-3, format:** the 11 new rows of `RecordingFormatTests.WrongValueIsUnreadable`.

## New defects
None.

## Environment problems
None. My first live run stopped making progress because my script ended Host while a series was running, and the interrupted series then held the queue. I corrected the script; the results above are from a complete run after that.

## Not verified
- Speed, as agreed.
- Bodies of about 30 MB full of `{}`: the implementer measured 752 MB for one of 29.7 MB; I did not repeat it.
- Other requests that the server refuses, such as a timeout, on a real Host. The implementer's test covers their status through the exception handler.

## Manual checks for the user
None in the plan.

## Clean-up
My containers, processes and copies of the source are removed. The script and its raw output are in the session's scratchpad, folder `oc/r3`.
