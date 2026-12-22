# Review 1 of feature 0008-results

- Reviewed: `04972d2...HEAD`, HEAD `15ce7c7`, against the spec, the plan and the architecture docs.
- **Verdict: changes required**, because of one major finding (F-1). There are also three minor ones and no blocker.
- I changed nothing in the repository. Builds, tests and experiments ran in a scratch clone of `15ce7c7` with my own PostgreSQL container and my own Host process; all three are removed. My two extra test classes existed only in that clone and are gone too.

## Mechanical checks

| Check | Result |
|---|---|
| `pwsh -NoProfile -File engineering/check-references.ps1` | Pass: exit 0, no violations |
| No `Random.Shared`, `new Random(`, `Guid.NewGuid(`, `DateTime.Now`, `DateTime.UtcNow` in `Domain/` and `Application/` of the contexts | Pass |
| `Domain/` has no `using` of Infrastructure or an external library | Pass |
| Only Host and Migrations call `Add<Context>` | Pass (`src/AiSandBox.Host/Program.cs`, `src/AiSandBox.Migrations/Program.cs`) |
| Host uses no `AiSandBox.UI.Web` type | Pass |
| `AppException` subtypes take their codes from `ErrorCodes` | Pass |
| Commands and queries are in their folders; command handlers return a `Task` or an id | Pass |
| Queries do not use `Domain/` | Pass, except `GetRecordingHandler`, which reads through `RecordedEpisode`. Plan D-3 allows this. |
| Build | Debug: 0 warnings, 0 errors. Release build of Host: 0 errors. |
| All tests | 736 of 736 passed (655 unit, 81 integration) |

## Open findings from earlier rounds
None. TD-1 was given to me as fixed and confirmed. I did not repeat its speed measurement.

## New findings

### F-1, major: a list of damaged objects in `map` has no limit
- **Location:** `D:\Development\AiProjects\AuxiliumLab\src\AiSandBox.Host\Validation\MapDtoValidator.cs:18` (`RuleForEach`), with the four rules at lines 25 to 28.
- **Problem:** the length of `objects` is not limited, and every error of every element is kept and answered. An empty object `{}` gives four errors.
- **Measured** on a Release Host with `POST /api/series`:

  | Body | Answer | Time | Memory of Host |
  |---|---|---|---|
  | 1 MB, 200,000 `null` | 400, 10.9 MB | 1.7 s | 146 to 512 MB |
  | 1 MB, 333,333 `{}` | 400, 70 MB | 5.6 s | 2.3 GB |
  | 3 MB, 1,000,000 `{}` | 400, 211 MB | 14.6 s | peak 5.7 GB |
  | the same 3 MB, heap limited to 3 GB, series running | **500 `Unexpected`** (`OutOfMemoryException`) | 13.3 s | 3.2 GB |

- **What this does and does not show:**
  - In the last case Host survived and the series went on.
  - Host accepts bodies up to 30 MB, ten times the largest one I sent. I did not try that size, to protect the user's computer. That it could exhaust the memory and interrupt a running series is my extrapolation, not a measurement.
- **Why it matters:** `map` is the first list in a request, so this is new with this feature. Host is the only place that validates external input.
- **What it breaks:** the reviewer check "Security: input validation" and the rule that DTOs are validated in Host before mapping. No numbered requirement names a limit for the list. If you rate this lower because the API is local and has one user, that is your decision to record.
- **Not affected:** a long list of complete objects. 700,000 of them (28.6 MB) gave 400 `InvalidEpisodeSetup` in 3.7 s with a peak of 316 MB.
- **Suggested fix:** refuse a list of more than 10,000 objects with one error for `map.objects`, and do not look at the elements then. A valid map cannot have more, because the largest grid is 100 x 100. Add a test with a list above the limit.

### F-2, minor: a body above 30,000,000 bytes is answered with 500
- **Location:** `D:\Development\AiProjects\AuxiliumLab\src\AiSandBox.Host\ErrorHandling\ApiExceptionHandler.cs:37-42`.
- **Problem:** Kestrel throws `BadHttpRequestException` ("Request body too large. The max request body size is 30000000 bytes."). The handler treats it as unexpected: 500 `Unexpected` and an `Error` in the log. I confirmed this with 750,000 complete objects (30.6 MB).
- **Why it matters:** a mistake of the client looks like a fault of the program. The branch is older than this feature, but only `map` makes such bodies likely.
- **What it breaks:** `specs/0007-series/spec.md:97` (400 also for a body that cannot be read), which requirement 9 of spec 0008 takes over.
- **Suggested fix:** answer `BadHttpRequestException` as a client error (400, or its own status 413), logged as `Warning`.

### F-3, minor: a recording with an impossible state is not reported as unreadable
- **Location:** `D:\Development\AiProjects\AuxiliumLab\src\AiSandBox.Simulation\Application\Recordings\RecordingFormat.cs:55-60`, used by `...\Application\Commands\StartSeries\StartSeriesHandler.cs:81-87`.
- **Problem:** I damaged saved bodies by SQL.
  - With an object outside the grid, width 0 or -1, or no exit, viewing answers 200 with the impossible map. A start from it answers 400 `InvalidEpisodeSetup` for `startFrom`.
  - A change that moves the actor to (-7, 900) behaves the same at step 1.
- **Why it matters:** the answer blames the request for damaged saved data, and the log has only a `Warning`. `ReadReadyMap` (lines 64 to 77) already turns the same damage into `RecordingUnreadableException`.
- **What it breaks:** plan D-3 ("Everything that cannot be read becomes one exception"). The examples in requirement 6 do not name this case, therefore minor.
- **Suggested fix:** in `ReadRecording`, check the size, the positions (also those of the changes) and exactly one actor and one exit. A step on the exit must stay 400, as requirement 7 says.

### F-4, minor: three sentences in the docs are not true any more
- `D:\Development\AiProjects\AuxiliumLab\CLAUDE.md:17` still lists "event bus interfaces" in SharedKernel. There are none. T-9 corrected `shared.md` and `shared-kernel.md`, but its file list does not name `CLAUDE.md`.
- `D:\Development\AiProjects\AuxiliumLab\docs\architecture\glossary.md:19` (Series) says "each episode has its own seed and map". With a ready map all episodes share one map.
- `glossary.md:23` (Cancel) names only the results. Cancel also deletes the recordings (requirement 8).
- **What it breaks:** requirement 13 and T-9 (glossary "check only", event bus).
- **Suggested fix:** correct the three sentences.

## Checked and found in order

**`SeriesRun`**
- By reading:
  - A place is taken under the lock, together with adding the result.
  - `FullBatchWaits`, `CountBatch`, `GetTimeToNextSave` and `TakeFullBatch` agree.
  - The waiting bytes are counted down for every batch.
  - I found no pause without an end.
- By a random test in the clone, with the in-memory store of the unit tests:
  - 400 series with 1 to 12 threads and buffers from 1 byte to 16 MB.
  - Together 131 stops, 147 losses, 143 saves that were committed but reported as lost, and 114 deletions between runs.
  - After every break and at the end, the number of recordings was exactly the smaller of the maximum and the matching results since the last deletion. All results were there and nothing hung.

**`SeriesCoordinator`, series with an unreadable map**
- I held back the save of `Failed` and tried four cases: the save fails, it succeeds but is reported as lost, Host shuts down, and two commands wait.
- The damaged series always ended as `Failed`, or was deleted when the command was a cancel. The next series always completed, after a restart in the shutdown case.
- For information: in the shutdown case and in the "saved but reported lost" case the `Error` line is never written. State and reason are saved and visible in the API.

**`RecordingFormat`**
- These damages give 500 `RecordingUnreadable`, both for viewing and for starting: JSON null, an array, null elements, null kind, a huge number, depth 200, missing `steps`, a gap in the steps, an unknown object, id 0, an unknown version.
- Except for F-3, nothing escaped without its code or stopped the worker.

**`SaveBatchPreparation`**
- It touches only the commands of `SaveChanges`. Errors of the preparation go the same way as other database errors.
- The comment about the driver agrees with the three GitHub issues it names (6391, 6755, 6803): all are open and all concern automatic preparation. I read only the first part of 6755.
- Not checked in the driver's source: that explicit preparation avoids those code paths. The tester's nine failure cases support it.

**API, requirement 9, D-13 and D-14**
- Limits of `int` and beyond, null elements, wrong types, missing fields, two sources, bad paging and bad lists of ids gave 400 or 404 with the right field and code. No answer had internal text.

**Figures and *same conditions***
- One REPEATABLE READ snapshot, 64-bit sums, no integer division, `null` and 0 as required.

**Old series, migration, docs**
- The migration only adds nullable columns and two tables.
- ADR 0002, ADR 0003, `overview.md` and the changed rules agree with the code.

**Tests**
- I sampled the tests for the run buffer, recording, choice, deletion order, ready maps, formats, figures, comparison, shortest path and old series. They verify what they are named for. For example, the shortest path is compared with a separately written search, and the snapshot tests hold a table lock between the statements.
- I did not trace every acceptance criterion to its test, and I did not repeat the one-off measurements.

**For information, not a finding**
- Cancelling a series with 1,000,000 results takes about 3.0 s with the new table `recordings` and 0.4 s without it, even if the series never recorded. I measured this in SQL on tables rebuilt by hand. It is far below the 30 s limit.

## Verdict
**Changes required:** F-1. F-2 to F-4 are minor and do not block.

## Decisions of the Architect
F-1 to F-4 are RV-1 to RV-4 in `state.md`. All are accepted. RV-1 to RV-3 go to the implementer. RV-4: the two sentences of the glossary are corrected; the line in `CLAUDE.md` waits for the user.
