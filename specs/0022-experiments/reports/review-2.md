# Review 2 of 0022-experiments

**Verdict: approve.** RV-1 is fixed. No blocker or major finding, one new minor finding (RV-2) that can stay open. All mechanical checks ran and passed.

- Reviewed commit: 4e3b5f6. Builds on `review-1.md` (d026760, an ancestor of HEAD). Scope: `git diff d026760..4e3b5f6` and what it affects; the only production change is in `TrainingForm.cs`.
- Affected criteria: AC-1, 3, 4, 6, 7, 24, and the automatic name in the form (AC-13). For everything else review 1 counts.
- Method: the form, its classes, the page and the new tests read; the form before and after the fix compared in a clone outside the repository, deleted again.
- Not done: no Docker, no browser, no integration or Host tests (for those `test-3.md` counts).

## Mechanical checks
| Check | Result |
|---|---|
| `engineering/check-references.ps1` | exit 0, no violation |
| `Random.Shared`, `new Random(`, `Guid.NewGuid(`, `DateTime.Now`/`UtcNow` in `Domain/` and `Application/` | no match |
| `using` in `Domain/` | only `AiSandBox.SharedKernel`, `Contracts` of the contexts, `System.*` |
| `Add<Context>` calls | only Host and the migration runner |
| `AiSandBox.UI.Web` in Host | only the `ProjectReference`, no type used |
| Codes of production `AppException` subtypes | all from `ErrorCodes` |

## Open findings from earlier rounds
RV-1: fixed. `Conditions` has enemies while their value varies, and everything reads from it; `RemoveRowsThatDoNotFit` is the only place that still decides by the common value, so no row keeps itself alive. TD-1 to TD-4: unchanged, as in review 1.

## What was checked
- Callers of `Conditions`, `HasEnemies`, `NeedsEnemies`, `Meaning`, `Mode.WithEnemies`/`WithoutEnemies`: nothing wrong now that was right before.
- 4,000 random sequences of 30 changes, before and after the fix. Switch off (67,704 steps): no difference. Switch on with a common value above 0 or a value that does not vary (51,098 steps): only `NeedsEnemies` differs, as accepted. Every other first difference is the case the fix is for.
- 6,000 pairs of forms with and without the detour: the same form and request for an empty value and for 0 with a mode that needs enemies; 0 with *Hero* removes the rows, as AC-1 demands; negative values: RV-2.
- All 1455 UI unit tests pass at 4e3b5f6 (own run in the clone).

## New findings
### RV-2, minor: a negative common value of the enemies still takes their rows away
- **Location:** `TrainingForm.cs:1114` (`RemoveRowsThatDoNotFit`), with `:476` (`SetMode`).
- **Problem:** -1 is no possible value, but is treated like 0. *Enemies* learn, value and distance vary, the common value was set to -1 while the switch was off: a change to *Hero* removes both rows. With *Hero* the rows go as soon as the switch is on again.
- **Why it matters:** filled rows are lost by a typing error in a value that does not count. Small: the removed rows are named, the field shows its error, nothing wrong can be started. No regression.
- **Suggested fix, tried in the clone:** `EnemyValue == 0 ? Mode.WithoutEnemies ?? Mode.WithEnemies : Mode.WithEnemies`. Affected: AC-1, AC-3.
