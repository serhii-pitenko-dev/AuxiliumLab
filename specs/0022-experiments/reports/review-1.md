# Review 1 of 0022-experiments

**Verdict: changes required.** One major finding (RV-1, called R1-1 by the reviewer), proven on the rendered page. No blocker, no minor findings. All mechanical checks ran and passed.

- Reviewed commit: d026760. Base: 4e9eab5b9b16a85c4fc12c99db505371aaceb264. Scope: the whole feature.
- Method: all production code of the diff read, the three rule files, the changes of glossary and overview. Of the tests the coverage tables of `test-1.md` and `test-2.md` and parts of the code, not every line.
- Docker was not touched: locks, late commits and the migration are judged by reading and by the results in the test reports. For RV-1 a clone outside the repository, deleted again.

## Mechanical checks
| Check | Result |
|---|---|
| `engineering/check-references.ps1` | exit 0, no violation |
| `Random.Shared`, `new Random(`, `Guid.NewGuid(`, `DateTime.Now`/`UtcNow` in `Domain/` and `Application/` | no match |
| `using` in `Domain/` | only `AiSandBox.SharedKernel`, own `Contracts`, `System.*` |
| `Add<Context>` calls | only Host and the migration runner |
| `AiSandBox.UI.Web` in Host | only the `ProjectReference`, no type used |
| Codes of production `AppException` subtypes | all from `ErrorCodes` |

## Open findings from earlier rounds
TD-1 and TD-3: fixed in code, the look not checked by the reviewer. TD-2 and TD-4: fixed.

## New findings
### RV-1, major: settings of the enemies are silently not sent when their value varies and the common value is empty
**Location:** `TrainingForm.cs:82` (`Conditions`), `:1099-1106` (`RemoveRowsThatDoNotFit`), `:1324` and `:1354` (`ToDto`), `StartTrainingPage.razor:142` and `:466`.

**Steps:** value of the enemies 3, smallest distance 7, speed 1. *Several variants* on, row of the value of the enemies with 1 and 2. Switch off, empty the common value, switch on again. *Start 2 trainings*.

**Expected:** every variant has enemies, so their settings stay visible and are sent (requirement 4, AC-4).

**Actual:** the row stays, but all other fields of the enemies disappear without a remark. The request has neither distance, speed, radius, brain or model of the enemies, nor the penalty for being caught, the marks *With enemies* and the typed numbers of stages; Host fills in its defaults. The form also shows and sends the threshold of a training without enemies (55 instead of 30).

**Proof in the clone:** sent without the detour `Distance = 7, Speed = 1, VisionRadius = 5, Brain = Chaser`, with it all four empty; the same when the enemies learn (common value empty or 0) and with *BothInTurns* (empty). Such a request to the real endpoint with a fake start: 201, distance 5 instead of 7.

**Cause:** `RemoveRowsThatDoNotFit` rightly keeps the row, but `Conditions` is built without `mustHaveEnemies`, so `HasEnemies` looks only at the common value that does not count.

**Suggested fix, tried in the clone:** `Conditions` passes `Varies(VaryingSettings.EnemyValue)` as `mustHaveEnemies`; `RemoveRowsThatDoNotFit` judges by the common value only: `EnemyValue is null or > 0 ? Mode.WithEnemies : Mode.WithoutEnemies ?? Mode.WithEnemies`. All 1440 UI unit tests pass with it. Tests with these steps for *Hero* (empty) and *Enemies* (empty and 0).

## Review focus: looked at, no finding
Locks, late commits, lookup of the key at the start, split of `TrainingForm` against the base with the switch off, one source each, `ExperimentTable`, `TimeLeftOfExperiment`, `FillWith(ExperimentDto)`, migration, rule files, ADR 0004, glossary and overview, charts, routes, error texts, API client. AC-1 to AC-25 and AC-29 have tests, AC-27 is done; AC-26 is the Architect's, AC-28 the user's.

## For round 2
Affected by the fix: AC-1, AC-3, AC-4, AC-6, AC-7, AC-24.
