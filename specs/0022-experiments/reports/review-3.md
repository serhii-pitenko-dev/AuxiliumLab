# Review 3 of 0022-experiments

**Verdict: approve.** TD-5 is fixed. No new findings; RV-2 (minor) stays open by decision. All mechanical checks ran and passed.

- Reviewed commit: 294d320. Builds on `review-2.md` (4e3b5f6). Scope: `git diff 4e3b5f6..294d320`, 10 files of `tests/AiSandBox.IntegrationTests/` and documents; nothing under `src/`.
- Affected criterion: AC-25. For everything else reviews 1 and 2 count.
- Method: diff, migration, model snapshot, fixtures and the log of the failed full run read. Nothing built or run (the full run was going on).

## Mechanical checks
| Check | Result |
|---|---|
| `engineering/check-references.ps1` | exit 0, no violation |
| `Random.Shared`, `new Random(`, `Guid.NewGuid(`, `DateTime.Now`/`UtcNow` in `Domain/` and `Application/` | no match |
| `using` in `Domain/` | only `AiSandBox.SharedKernel`, `Contracts` of the contexts, `System.*` |
| `Add<Context>` calls | only Host and the migration runner |
| `AiSandBox.UI.Web` in Host | only the `ProjectReference`, no type used |
| Codes of production `AppException` subtypes | all from `ErrorCodes` |

## TD-5
- The feature adds exactly one migration (Simulation 18, Statistics 1). Every expected number was recounted as 18 minus the migrations in the fixtures of the test; all match, and they are the actual numbers of the failed run.
- Leaving out `experiment_id` and `variant` hides nothing: `ExperimentsMigrationTests` checks that they are null in all old rows, and the migration adds them without a default or an update. Only `trainings` has columns with these names.
- No assertion became weaker. The rename to `LaterColumnsOfTrainings` is complete in the code.

## New findings
None.
