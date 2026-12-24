# Review 0012-go-right-brain, round 1

**Verdict: approve.** No blocker, no major finding, 2 minor ones. All mechanical checks ran and passed.

- Reviewed commit: `5e1b47df88e8072612a86b29c54210d651c48356` (whole feature, `6f92b346a51d505d58e12fd6a6db2d02ab82cf05..HEAD`).
- `src/` has not changed since `0b7260c`, the commit that the tester ran. The later commits only add tests, reports and state.
- Method: reading the code and the tests, and the mechanical checks. No build and no tests, because there was no suspected blocker or major finding to prove. The test results come from `reports/test-1.md`.
- No command was denied. Nothing was changed, and no container was touched.

## Mechanical checks
| Check | Result |
|---|---|
| `pwsh -NoProfile -File engineering/check-references.ps1` | Pass: exit code 0, no violations |
| `Random.Shared`, `new Random(`, `Guid.NewGuid(`, `DateTime.Now`/`UtcNow` in `Domain/` and `Application/` | Pass: no match |
| `Domain/` without `using` of `Infrastructure` or an external library | Pass: only `System.*`, `AiSandBox.SharedKernel` and `AiSandBox.Simulation.Contracts` |
| Only Host and Migrations call `Add<Context>` | Pass in `src/`: `Host/Program.cs:62-64`, `Migrations/Program.cs:16-17`. Two test classes of Simulation call `AddSimulation`; both are older than this feature |
| Host uses no `AiSandBox.UI.Web` type | Pass: only the project reference in the `.csproj` |
| `AppException` subtypes take their codes from `ErrorCodes` | Pass. The feature adds none |

## Open findings from earlier rounds
None, this is the first round.

## Review focus
- **Order of the rules, kept target, change of the side: correct.** `GoRightActor.Choose` follows requirement 4 in the order of the spec. Rule 2 is one check: the target is still among the open cells with the greatest X, which is the same as "still open, and no open cell has a greater X". The side only matters when the actor and the open cells are both in the last column. It flips without a new draw, all cells of step 1 are then taken, and the tie rule already uses the new side.
- **Previous result before the observation, only for its own actor: correct.** `entered` belongs to each `GoRightActor`. A blocked move to a cell outside the grid is ignored.
- **No knowledge that the brain must not have: correct.** It reads the position, the grid size, the previous result and the visible cells. The exit is only known from an observation. The last column appears only in the choice of the target.
- **One random number per actor, nothing shared, Random unchanged: correct.** The side is the first `Next(2)` of `Pcg32(seed, actor id)`, drawn when the session starts. The only static data in Decision are two tables that nothing writes to. `RandomDecisionMaker` is not in the diff, and a session with one brain still passes the batch on as before.
- **ADR 0002: respected.** Decision uses only `Contracts/` of Simulation and `SharedKernel`. All new types are `internal`. No new package, project reference or migration.

## Acceptance criteria
| AC | Judgment |
|---|---|
| AC-1 | Covered. The test reads the file of the spec itself, fails when a case is missed, and compares actions, blocked steps, shortest path and outcome for both sides and both speeds |
| AC-2, AC-3 | Covered. The expected number of maps is asserted (314,594 in total, so 2,516,752 runs). The path search of the test is independent of the product code |
| AC-4 | Covered, including the two 5x2 maps. Pairs whose first observations differ are skipped, which is right because they prove nothing. Minimum numbers of pairs are asserted |
| AC-5, AC-6, AC-7 | Covered. The file of the reference episode is unchanged |
| AC-8 | Covered, except for one path: finding 1 |
| AC-9, AC-10 | Covered |
| AC-11 | One-off by the Architect: 10,000 won, 0 lost, 0 failed, path figure 1.149 (allowed 1.13 to 1.16), with the times next to those of Random. The report does not name the commit of the Release build |
| AC-12 | Manual, pending for the user |
| AC-13 | Covered by `GoRightLongWayTests`; its place in the integration tests: finding 2 |

The deviations in `implement-1.md` agree with the spec: the extra file `Distances.cs`, the actor's own cell always set to free, and *stay* when the actor is already on the exit.

## New findings
### 1 (`RV-1`), minor: no test saves a live run with the GoRight brain
- **Location:** `src/AiSandBox.Simulation/Application/Commands/SaveLiveRun/SaveLiveRunHandler.cs:26`; existing tests `tests/AiSandBox.IntegrationTests/LiveRunTests.cs:43`, `tests/AiSandBox.Simulation.UnitTests/LiveRunTests.cs:329`.
- **Problem:** the handler copies `ActorBrain` correctly, but every test of saving a live run uses Random, which is also the default. If this line were lost, all of them would stay green.
- **Why it matters:** AC-8 asks that the brain's name is there when a live run is started, saved and read. A lost line would give a series labelled Random, with other steps than the user watched.
- **Suggested fix:** at the end of `LiveRunsApiTests.ChosenBrainPlays`, save one of the live runs and check that `host.Commands.Started` has `BrainKind.GoRight`. Or let the integration test of saving use GoRight.

### 2 (`RV-2`), minor: the documents say that the integration tests need PostgreSQL, but the new test does not
- **Location:** `.claude/rules/tests.md:10` and `:13`, `docs/architecture/overview.md:32`; the test is `tests/AiSandBox.IntegrationTests/GoRightLongWayTests.cs`.
- **Problem:** the rules put everything that runs in-process without Docker or a database into `*.UnitTests`. `GoRightLongWayTests` needs neither. Its reason (about one minute) is only in the comment of the class and in the test report.
- **Why it matters:** the move is sensible, but by the written rule the next agent could move the test back or see it as an error.
- **Suggested fix:** half a sentence in `.claude/rules/tests.md`: a test that is too slow for the baseline also belongs in the integration tests, with the reason in its comment. Adjust `overview.md` to match.

**Approve.** Both minor findings can be fixed now or left. AC-12 stays open for the user.
