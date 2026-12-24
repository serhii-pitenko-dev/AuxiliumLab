# Review 0009-actor-vision, round 1

Verdict: **approve**. No blocker, no major, 1 minor.

- Reviewed commit: `e0ec3fd5ae77078110a5a9f86997a5ba59704dae`, the whole feature `92a3f90..e0ec3fd`.
- The review is complete: every mechanical check ran.
- The reviewer ran no build and no tests: its role allows that only in a clone, to prove a suspected blocker or major finding, and there was none. Statements about tests rest on reading the test code and on `reports/test-1.md`. `src/` has not changed since `ab34eed`, the production code that was tested.
- No command was denied. Nothing in the repository was changed.

## Mechanical checks
| Check | Result |
|---|---|
| `engineering/check-references.ps1` | pass, exit code 0 |
| No `Random.Shared`, `new Random(`, `Guid.NewGuid(`, `DateTime.Now`/`UtcNow` in `Domain/` and `Application/` | pass, no match |
| `Domain/` without `using` of `Infrastructure` or an external library | pass: only `System.*`, `AiSandBox.SharedKernel` and `AiSandBox.Simulation.Contracts` |
| Only Host and the migration runner call `Add<Context>` | pass: `src/AiSandBox.Host/Program.cs:62-64`, `src/AiSandBox.Migrations/Program.cs:16-17` |
| Host code uses no `AiSandBox.UI.Web` type | pass: only the project reference in the `.csproj` |
| `AppException` subtypes take their codes from `ErrorCodes` | pass; the feature adds no subtype |
| ADR 0004: folders, query handlers and read ports without `Domain/` and aggregate repositories, results of commands | pass. The viewing queries use the documented exception (episode kept in memory) |

## Open findings from earlier rounds
None, this is the first round.

## New findings
### R1-1 (`RV-1` in `state.md`), minor: `ViewedStepDto.Visible` has a default that means *whole map*
- **Location:** `src/AiSandBox.Api.Dtos/ViewedStepDto.cs:26` (`IReadOnlyList<CellRunDto>? Visible = null`)
- **Problem:** `reports/implement-1.md` says the default exists only so that UI tests which build steps by hand can stay as they are. In this contract `null` is not "unknown" but a statement: the actor sees the whole map (requirement 10). The sibling contracts `ViewedMapDto.Visible` and `ViewedStep.Visible` have no default.
- **Why it matters:** code that builds a step and forgets the value compiles and says "whole map". The player would then show no tint, disable the switch and drop *not visible* from the tooltip. Today nothing is wrong: the only production place, `StepMapping.ToDto`, passes the value.
- **Suggested fix:** remove the default and pass `Visible: null` in the tests that rely on it (`JournalTextsTests`, `TrailDrawingTests`).

## Review focus of the plan
- **`FieldOfView`:** correct. Whole numbers only, intermediate values far below the limit of `int`. `DivideDown` rounds down for negative values too, and the last column is the matching ceiling. Both ends of the range are inclusive for free cells, and an opaque cell in the row is shown. The deviation in `implement-1.md` (cells beside the circle or the grid are left out instead of scanned as opaque) is harmless, checked by calculation: an opaque cell outside the circle at (column c, depth d) can only cut off cells with a column of at least c in deeper rows, and those are outside the circle too. Recursion is limited to 100 rows.
- **Laziness:** kept. `World.Observe` only passes shared arrays on; `RandomDecisionMaker` never reads `VisibleCells`. `ViewedEpisode.Append` stores steps with `Visible: null`; `GetSteps` and `FindStateAfter` calculate only for the answer and outside of the lock. A late first read is safe, because nothing it reads changes after the constructor of `World`.
- **One rule:** kept. `FieldOfView` is called only by `VisibleCells` and `ViewedEpisode`. Host maps the runs and the UI draws them.
- **Radius wherever the speed is:** complete, by comparing all uses of `ActorSpeed` and `VisionRadius` in `src/`. No default in the migration, the EF mappings, the model snapshot or the designer file.
- **Player:** map and vision are one `EpisodeMap`, so they cannot belong to different steps. Step 0 uses the kept initial map, or reads it when a jump has overtaken the first read; `MoveTo(0)` cannot be reached without it. Late answers are dropped by the token before anything is set. The switch redraws the map through `EpisodePlayerView`, and the layer is redrawn whenever it gets other runs.
- **ADRs 0002 to 0005:** respected. Nothing is outside the plan's scope. The radius is read in the same database snapshot as the recording, in the statement that already read the seed, so there is no extra query.
- **Terms and docs:** names match the glossary. `overview.md` (227 lines) and `.claude/rules/simulation.md` say what requirement 12 asks for. `spec.md` and `vision-cases.md` are unchanged.

## Acceptance criteria
| AC | Verified by | Assessment |
|---|---|---|
| AC-1, AC-2 | tests | Covered. The file of the spec is linked, not copied. `LinesOfSight` shares no code with the engine |
| AC-3 to AC-6 | tests | Covered |
| AC-7 | one-off, `test-1.md` | Passed, limits met with a wide margin in both runs. The opening was measured through the real keeper, without database and HTTP |
| AC-8, AC-9 | tests | Covered. *Same conditions* compares the whole settings record |
| AC-10 | tests | Covered on the raw JSON, for live runs and recordings |
| AC-11, AC-12 | tests (bUnit) | Covered, including steps the browser no longer keeps, late answers and a live run that was played further |
| AC-13 | test | Covered with `schema-0011.sql`, including a resume of the stopped series and a second run of the migrations |
| AC-14 | one-off, `state.md` | Recorded as passed by the Architect with 12 cases (8 required); not repeated |
| AC-15 | manual | Pending, for the user |
| AC-16 | tests | Covered, including the stopped database, the 10 minutes and a deletion during the load |

**Approve.** R1-1 can be fixed or left as a minor. AC-15 stays open for the user.
