# Review 0011-diagonal-movement, round 1

Reviewed commit: `60ee7d5cf4bb1cd8558f6cb36483687d73237b75`, whole feature from the base commit `87729ae`. First round, so there is no earlier review to build on.

**Verdict: approve.** No blocker, major or minor findings. All mechanical checks ran. AC-13 (manual check of the user) is still pending.

## Mechanical checks
| Check | Result |
|---|---|
| `engineering/check-references.ps1` | exit code 0, no violations |
| `Random.Shared`, `new Random(`, `Guid.NewGuid(`, `DateTime.Now`, `DateTime.UtcNow` in `Domain/` and `Application/` | none |
| `Domain/` uses no `Infrastructure` or external library | OK. New `using`: only `System.Collections.Immutable`, part of .NET |
| `Add<Context>` called only by Host and the migration runner | OK (`src/AiSandBox.Host/Program.cs:62-64`, `src/AiSandBox.Migrations/Program.cs:16-17`; otherwise only unit tests of Simulation) |
| Host uses no `AiSandBox.UI.Web` type | OK, only the project reference |
| `AppException` subtypes take their codes from `ErrorCodes` | OK, no new subtype |
| Commands and queries (ADR 0004) | no use case added or changed |

## Tests run by the reviewer
In a clone outside the repository, Debug build with 0 warnings and 0 errors:

| Tests | Passed | Failed |
|---|---|---|
| Decision unit | 5 | 0 |
| Host unit | 290 | 0 |
| Simulation unit | 613 | 0 |
| Statistics unit | 14 | 0 |
| UI unit | 368 | 0 |
| Integration, run alone after the unit tests | 119 | 0 |

The numbers are the same as in `test-1.md`.

## Review focus
- **Map generation.** `Movement.Straight` has the four moves in the old order, and the search is otherwise unchanged. Only `MapGenerator` uses `Straight`; `World` and `EpisodeSetupValidator` use `All`. The new `MapGenerationTests` with the committed `generated-maps.txt` pass on the unchanged engine of `87729ae` (17 of 17), so the stored maps are those of the old engine.
- **Recording version.** `RecordingFormat` is the only place that knows it. The one place that saves a recording (`SeriesRun.cs:517`) takes the constant, so version 2 is always written. Version 1 reads with its own table of five names and refuses diagonal actions. `ReadyMapVersion` stays 1. `recording-v1.json` and `ready-map-v1.json` are unchanged.
- **Names of actions.** One mapping in Host (`RecordingMapping.ToName`), used by the recording and by the steps for viewing, and one in the recording format. The UI has only its constants in `StepActions`.
- **Migration.** It deletes the rows of `simulation.series`. Results and ready maps cascade from the series, recordings from the results. Nothing links presets to a series, and the test compares them including `xmin`. The model in the new designer file equals the snapshot and that of the migration before it, so the changed `LastMigrationId` is only the bookkeeping of EF.
- **Drawing.** Y is flipped only in `MapGeometry`. The last move has length 1, so the arrow tip is on the circle of the actor for diagonals too. Straight moves give the same numbers as before. The diagonal mark is across the direction of the move and inside the cell with its whole width. The tests calculate this from the rule.

## Acceptance criteria
| AC | Judgment |
|---|---|
| AC-1 to AC-11, AC-14, AC-15 | implemented; the new and changed tests check what the criteria say |
| AC-5 | the lines of the initial state in the stored reference are unchanged, only the steps and the result differ. The 44 steps were not replayed again; the implementer and the tester each did it with a script of their own |
| AC-12 (one-off) | from the log in `state.md`, not repeated: 0 failed, success rate 63.84% (allowed 60% to 66%) |
| AC-13 (manual) | pending, for the user |

Requirement 10: the glossary has the nine actions. No other comment, rule or ADR names four directions or five actions. Specs 0004, 0005 and 0008 are unchanged. The three deviations in `implement-1.md` are justified and have no effect outside the plan's scope.

## Open findings from earlier rounds
None (first round).

## New findings
None.

## Checked, not a finding
**Time of the deletion.** The migration is one statement, and the runner sets no command timeout, so the driver's default of 30 seconds applies. Measured on the 0005 schema in a separate `postgres:18` container: 50,000 saved results 0.13 s, 100,000 0.27 s, 200,000 0.53 s, 400,000 1.0 s. By extrapolation the limit is reached at roughly 12 million saved results on this computer, fewer on a slower disk; not measured with recordings in the table. If it ever happens, the runner should report a failed migration and the deletion should be rolled back; this case was not tested. By the log of OC-1 the local database already has all migrations.

## Environment
No command was denied. The repository is unchanged. The clones and the container of the reviewer are removed; `aisandbox-postgres` and containers of other projects were not touched.
