# Review report 1: 0015-larger-maps

**Verdict: approve.** No blocker or major finding, 1 minor finding. The review is complete: every mechanical check ran.

- **Reviewed commit:** `4b09fac60fc1845bca1ef8d713ff095e2f7e15f2`
- **Diff:** `f3b0ef304d97a7b9717eaa6379ea9656fb5b942e..HEAD`, the whole feature
- **Open findings from earlier rounds:** none (round 1)

## Mechanical checks
| Check | Result |
|---|---|
| `engineering/check-references.ps1` | pass, exit code 0 |
| No `Random.Shared`, `new Random(`, `Guid.NewGuid(`, `DateTime.Now`/`UtcNow` in `Domain/` and `Application/` | pass |
| `Domain/` uses no `Infrastructure` and no external library | pass |
| Only Host and `AiSandBox.Migrations` call `Add<Context>` | pass |
| Host uses no `AiSandBox.UI.Web` type | pass |
| `AppException` subtypes take their codes from `ErrorCodes` | pass; no new subtype |

## What the reviewer ran
In clones outside the repository:
- Build: 0 warnings, 0 errors. All six unit test projects: 2,428 passed.
- `MigrationRunnerTests`, `OldSeriesTests`, `TrainingsOfTheVersionBeforeStayAndGoOn`: 12 passed.
- AC-2: the stored 4,000 map hashes and their test pass on the base commit too, so they are really the maps of the old code.

Not repeated, taken from `test-1.md`: the other integration tests, the Python tests in the image, OC-1 and OC-2.

## Review focus
- **Old maps and saved models:** map generator, vision, explored cells and recording format are unchanged; `ModelInput` divides by its own constant 100. No other place uses 100 as a unit or a buffer size.
- **D-5:** the only division by the speed in Host runs after the validation; Simulation checks before it proposes or multiplies; both name the same field.
- **D-9:** rename, fill and drop only; no default stays, nothing is recalculated.
- **D-11, D-13, D-14:** errors stay with their row object; everything is locked while a proposal is open; the flag for the episodes stays raised.
- **ADRs** 0003 to 0006 are respected; nothing outside the plan.

## Acceptance criteria
AC-1 to AC-10 and AC-13 are implemented and have tests that check what the criterion says. AC-11 and AC-12: one-off checks in `test-1.md`.

## Changes in existing tests
None is weakened. Removed are only tests of the largest map and of hidden stages (spec 0010, AC-10), whose subject no longer exists.

## Findings
| Id | Severity | Place | Problem | Suggested fix |
|---|---|---|---|---|
| RV-1 | minor | `docs/architecture/overview.md:224` | The list of what the forms read does not name `GET /api/trainings/proposed-stages`, which *New training* needs before it can open | Add the endpoint, and that it works without database and trainer |

## Note
- `ml/` has changed: after the merge the image of the trainer has to be built again.
