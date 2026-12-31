# Implement 11: T-23

Done. Nothing is committed; `state.md` is not changed.

## Done
- `Format.ShortDuration`: three significant digits in milliseconds below 1 second, in seconds below 1 minute, from 1 minute on like the running time; *less than 0.001 ms* below 0.001 ms.
- Borders: the unit is that of the rounded value, so 999.5 ms is `1.00 s` and 59.95 s is `1 min 0 s`; 9.996 ms is `10.0 ms`, 99.96 ms is `100 ms`.
- All three places (stages, training, series) use this method, so nothing else had to change.

## Files
- UI.Web: `Shell/Format.cs`; `Features/Statistics/EpisodeTimeTexts.cs` (comment only).
- Tests: `FormatTests` (borders added), `SeriesFiguresPageTests`, `TrainingPageTests` (expectations).

## Runs
| Run | Result |
|---|---|
| `AiSandBox.UI.Web.UnitTests` | 1123 of 1123 passed (first run: 1 failed, a wrong expectation of a new case, see below) |
| `dotnet build`, `check-references.ps1` | 0 warnings, 0 errors; exit code 0 |

`full-tests.ps1 affected` and the integration tests were not run, as the task says. Not looked at in a browser.

## Deviations
None.

## Note
.NET 11 converts a `double` to `decimal` exactly (checked with a small program on 11.0.1). A value written as an exact half can therefore be stored slightly below it: 0.09995 s is `99.9 ms`, not `100 ms`. The new case uses 0.09996.

## Open questions
None.
