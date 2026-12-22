# Review round 2: feature 0008-results

HEAD `5e886c6`, base `04972d2`, changes since round 1: `15ce7c7...HEAD`.

**Verdict: approve.** There is no blocker or major. RV-1 to RV-3 and the glossary part of RV-4 are fixed. There is one new minor finding: one line in ADR 0003 is outdated.

## What I ran and what I only read
- **Setup:** everything ran in scratch clones of `5e886c6`, with my own PostgreSQL container and Host process. Both are removed, the container list is the same as before, and the working copy is still clean.
- **Build:** 0 warnings, 0 errors.
- **Unit tests:** 676 passed (Simulation 467, Host 193, Statistics 11, Decision 5).
- **Integration tests:** 84 passed, 0 skipped, in one run.
- **Real Host:** a Debug build on Kestrel, called with curl, for the edge cases below.
- **Only read:** the match between acceptance criteria and tests, and the plan's contract table and D-1 to D-14.
- **Not repeated:** the one-off measurements of AC-19 to AC-21. I rely on `test-1.md` and `test-2.md` for them.
- **Not opened:** `implement-1.md` to `implement-4.md`, and ADR 0002 and 0004 in full. `SeriesSavePreparationTests` and `SeriesTests` ran, but I did not read them.

## Mechanical checks
| Check | Result |
|---|---|
| `engineering/check-references.ps1` | pass, exit 0 |
| No forbidden randomness or time calls in `Domain/` and `Application/` | pass |
| `Domain/` has no `using` of `Infrastructure` or an external library | pass |
| `Add<Context>` called only by Host and `AiSandBox.Migrations` (plus unit test hosts) | pass |
| No `AiSandBox.UI.Web` type in Host code | pass |
| `AppException` subtypes take their codes from `ErrorCodes` | pass |
| ADR 0004: folders, return types, no domain types in queries | pass; `GetRecordingHandler` reads through `RecordingFormat`, as plan D-3 allows |

## Findings of round 1
I put the `15ce7c7` version of each fixed file back, one at a time. Each time the new tests failed and no unrelated test did, so the tests are meaningful.

**RV-1 (major, unlimited list of damaged objects): fixed.**
- Without the fix, 6 Host tests fail.
- 5.8 million `null` (29 MB) and 9 million `{}` (27 MB) each give 400 with the single error "Must have at most 10000 objects.", in 0.7 s and 1.7 s.
- 10,000 `{}` give errors for the first object only.
- The peak memory of Host over all my requests was 900 MB. In round 1, 3 MB of `{}` needed gigabytes.
- The limit refuses no valid map: in a valid map no two objects share a cell. A 100x100 map with 9,902 objects was accepted.
- `map.objects` is the only list in a request body, so the problem does not exist elsewhere.

**RV-2 (minor, body too large gave 500): fixed.**
- Without the fix, 3 Host tests fail.
- A 40 MB body gives 413 `ValidationFailed` as `ProblemDetails`, both with a content length and chunked, with one `Warning` each. Broken JSON is still 400.

**RV-3 (minor, impossible recording not reported): fixed.**
- Without the fix, 10 Simulation tests fail.
- I damaged a saved recording in 26 ways in the database and also set an unknown format version. Of the 26, 22 give 500 `RecordingUnreadable` for both viewing and starting; the version was only viewed, with the same result.
- None gave an unexpected error, and no failed start created a series. With an unreadable recording in the series, the list and another recording still answered 200.
- The other four are under "For information".

**RV-4 (minor): the glossary part is fixed** (`docs/architecture/glossary.md:19` and `:23`). The `CLAUDE.md` line stays open, as you said.

## Parts round 1 did not check fully
- **Acceptance criteria:** AC-1 to AC-18, AC-22 and AC-23 each have tests that check what the criterion says. AC-19 to AC-21 have one-off evidence in the test reports.
- **AC-22:** the tests use a fixed file, `schema-0007.sql`, instead of migrating to `Series` as TT-8 says. I generated the script of the 0007 migrations with `dotnet ef`. The file is the same apart from the existence checks that its header says were left out, so this is not a finding.
- **Contract table and D-1 to D-14:** the code agrees with all of them.
- **Figures:** for one series of 5 episodes I recalculated the values by hand from the saved rows. Steps, turns, blocked share and path ratio match the API.

## New findings
**1. minor: `docs/adr/0003-stack-and-runtime.md:24-25`**
- **Problem:** the ADR says that FluentValidation failures are 400 and "Any other exception -> 500, no details exposed to the client, full log entry". Since RV-2, a request that the server refuses gets its own status (for example 413) with `ValidationFailed` and a `Warning`. See `src/AiSandBox.Host/ErrorHandling/ApiExceptionHandler.cs:37-43` and `.claude/rules/host-api.md:14`.
- **Why it matters:** the ADR and the rule now contradict each other. Someone who follows the ADR could remove the branch as a mistake, and RV-2 would return. The code is right; only the document is behind.
- **Suggested fix:** add one line to the ADR between the two: a request that the server refuses (body too large) -> its own status with `ValidationFailed`, logged as `Warning`.

## For information, no action required
Some damaged recordings are still readable. Requirement 6 does not name these cases, and our own code does not write such recordings:
- **A step moves the actor onto a block:** viewing gives 200, starting from that step gives 400 `InvalidEpisodeSetup`. The implementer and tester reported this too, but `state.md` has no decision about it.
- **A step moves a block, or names the block as its actor:** viewing gives 200 and starting gives 201.
- **An empty list of steps:** viewing gives 200, starting from step 1 gives 404.

## Decisions of the Architect
Finding 1 is RV-5: the ADR is corrected. The damaged recordings under "For information" stay as they are: requirement 6 does not name them and our code never writes them.
