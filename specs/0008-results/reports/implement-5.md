# Implement 5: RV-1, RV-2, RV-3

Date: 2026-12-22. **All three findings are fixed.** Build with 0 warnings and 0 errors, no reference violations, 676 unit tests (21 new) and 81 integration tests green. Nothing is committed.

## RV-1: long lists in `map.objects`
`src/AiSandBox.Host/Validation/MapDtoValidator.cs`

- **Too long:** more than `EpisodeLimits.MaxWidth * EpisodeLimits.MaxHeight` objects (10,000) give one error for `map.objects`, "Must have at most 10000 objects." The validator does not look at the elements then.
- **Up to the limit:** only the first damaged object is reported, with all its errors (at most four fields). This is `Cascade(CascadeMode.Stop)` of FluentValidation on the `RuleForEach`. The existing tests about the fields hold unchanged.
- **Model binding:** the JSON reader stops at the first value it cannot read, so wrong types always gave one error. Null elements give none there. Nothing had to change.

Measured on a Release Host, a new process for each case, without a database (the validation comes first). Memory of Host before each request was 102 to 107 MB.

| Body | Answer now | Time | Peak memory | Before (review 1) |
|---|---|---|---|---|
| 1 MB, 200,000 `null` | 400, 280 bytes | 39 ms | 126 MB | 10.9 MB, 1.7 s, 512 MB |
| 3 MB, 1,000,000 `{}` | 400, 280 bytes | 0.25 s | 173 MB | 211 MB, 14.6 s, 5.7 GB |
| 10,000 `{}` | 400, 421 bytes | 5 ms | 115 MB | not measured |
| 10,000 objects, only the last one damaged | 400, 433 bytes | 90 ms | 126 MB | not measured |
| 200,000 numbers instead of objects | 400, 276 bytes | 6 ms | 115 MB | not measured |
| 25 MB, 700,000 complete objects | 400, 280 bytes | 1.2 s | 180 MB | similar body: 3.7 s, 316 MB |
| 29.7 MB, 9,900,000 `{}` (heap limited to 3 GB) | 400, 280 bytes | 1.7 s | 752 MB | not tried |

The last row is close to the worst body that Host accepts. Its memory is the list itself, which is read before it is validated.

## RV-2: requests that the server refuses
`src/AiSandBox.Host/ErrorHandling/ApiExceptionHandler.cs`

- `BadHttpRequestException` is answered with its own status, 413 for a body that is too large, and logged once as `Warning`.
- **Code: the existing `ValidationFailed`.** Its description already covers a value that "cannot be read or is outside its limits".
- The answer has only title, status, code and trace id. It has no `errors`, because no field is wrong.
- Measured with 31 MB on the real Host: 413 with 197 bytes, with `Content-Length` and chunked.
- The log method `LogAppException` is now `LogRefusedRequest`, because both cases use it.

## RV-3: recordings with an impossible state
`src/AiSandBox.Simulation/Domain/RecordedEpisode.cs`, which `RecordingFormat.ReadRecording` creates

- **Initial state:** checked with the existing `EpisodeSetupValidator.CopyValid`, so no rule is written twice. It covers size, positions, ids, and exactly one actor and one exit.
- **Stricter than asked:** an initial state with the actor on the exit, without a path, or with two blocks in one cell is unreadable too. No episode can start from such a state, so none can have been recorded.
- **Changes:** each target must be inside the grid. Changes cannot add or remove objects or change ids, so the other rules hold after every step.
- A start from a step with the actor on the exit stays 400 `InvalidEpisodeSetup`; an existing test covers it.
- **Cost:** for 100,000 steps on 100x100 with 4,952 objects (10.7 MB), all checks take 4 to 49 ms of 266 to 766 ms for the whole reading (6 rounds). This includes the checks that were there before.

## Tests
I ran the 21 new test cases before the fixes: 19 failed. The other two pin behaviour that was already right: a repeated id, and wrong types in a list.

- `SeriesMapsApiTests`: over the limit with `null`, `{}` and complete objects; exactly at the limit; only the first damaged object. All through HTTP.
- `SeriesApiTests`: a body above the limit against real Kestrel on a free loopback port (`WebApplicationFactory.UseKestrel`), because the in-memory server has no limit; statuses 400 and 408 are kept. `SeriesApi` got an optional `maxBodySize` for this.
- `RecordingFormatTests`: 11 kinds of impossible states and changes.

| Check | Result |
|---|---|
| `dotnet build AiSandBox.slnx` | 0 warnings, 0 errors |
| `engineering/check-references.ps1` | no violations |
| Unit tests | 676 passed (Host 193, Simulation 467, Decision 5, Statistics 11) |
| `AiSandBox.IntegrationTests`, one run | 81 passed |

My Hosts have ended, and the list of containers is the same as before the integration tests.

## Sources
- FluentValidation: [cascade modes](https://docs.fluentvalidation.net/en/latest/cascade.html). The page does not mention `RuleForEach`; that it stops at the first damaged element is from the [source](https://github.com/FluentValidation/FluentValidation/blob/main/src/FluentValidation/Internal/CollectionPropertyRule.cs) (main branch) and confirmed by the tests with our version 12.2.0.
- ASP.NET Core 11: [request size limit of Kestrel](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/kestrel/options), [`UseKestrel` for tests](https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.mvc.testing.webapplicationfactory-1.usekestrel).

## Deviations
None from the plan. No package, no new error code.

## For the architect
- **Not covered by RV-3:** a change that moves the actor onto a block, or into a closed area, is inside the grid and is still accepted. Viewing shows it, and a start from that step gives 400. The finding does not name this case, so I left it.
- **`.claude/rules/host-api.md`** says "anything else to 500". This is no longer exact: a request that the server refuses keeps its own status, with the code `ValidationFailed`.
- **Left over:** `bin/Release` and `obj/Release` folders, created by my measurements and ignored by git, under all projects in `src/` and under `tests/AiSandBox.Simulation.UnitTests`. The published Host is still in the scratchpad. A safety check refused my delete command and I did not repeat it. They can be deleted.
