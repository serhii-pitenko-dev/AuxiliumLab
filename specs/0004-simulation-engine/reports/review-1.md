# Review 1: 0004-simulation-engine

Reviewed: `ffb5aca..e5c9b00`, read-only, against the spec, the plan (D-1 to D-10, review focus), the glossary, the overview and ADRs 0002 to 0004. The reviewer did not build or run tests; statements about green runs, planted errors and measurements come from `test-1.md`.

**Verdict: approve.** No blocker or major findings, 3 minor findings, all in the docs (T-7).

## Mechanical checks
| Check | Result |
|---|---|
| `engineering/check-references.ps1` | pass: exit code 0, no violations |
| `Random.Shared`, `new Random(`, `System.Random`, `Guid.NewGuid(`, `DateTime.Now`/`UtcNow` | pass: no matches in any `src/**/*.cs` |
| `Domain/` usings | pass: only SharedKernel, Simulation `Contracts` and `System.Collections`; no logging |
| Only Host calls `Add<Context>` | pass: only `src/AiSandBox.Host/Program.cs:40-42` |
| Host code uses no `AiSandBox.UI.Web` type | pass |
| `AppException` subtypes take codes from `ErrorCodes` | pass: `InvalidEpisodeSetupException`, `InvalidDecisionException` |
| Public types only in `Contracts/` plus the module class | pass, for Simulation and Decision |
| Commands and queries (ADR 0004) | pass: no use case was added; the episode loop is exempt |

## Open findings from earlier rounds
None (first round).

## Review focus
- **Boundaries:** respected. `InternalsVisibleTo` goes only to each context's own test project.
- **Immutability:** the ready state is copied before it is checked; lists given out are read-only wrappers; the shared cell array stays private in `VisibleCells`; the only static data are constant action arrays.
- **Cost of a step:** no copy that grows with the grid.
- **Cancellation and end:** the token is checked before the start, before and after each decision; the end condition is checked before the token after an applied step; exceptions are rethrown with `throw;`; every path writes exactly one end message.
- **Randomness:** `Pcg32` follows the reference for initialization, output and rejection threshold. The dictionary in `RandomDecisionMaker` is only looked up by key.
- **Generation:** each cell is tried once, so it always ends. The shortcut of D-7 is equivalent to a full search.
- **Acceptance criteria:** AC-1 to AC-22 each have a test that checks the stated behavior; the stored episode of AC-16 was checked by hand against the rules. AC-23 and AC-24 are one-offs in `test-1.md`.
- **Accepted deviations:** no effect on behavior. **Scope:** nothing outside the plan.
- **T-7** meets requirement 15, except for the findings below.

## New findings

### RV-1, minor: `.claude/rules/decision.md:11`
- **Problem:** the rule says that the session assigns a brain per actor and groups actors by brain. In the code the service creates one decision maker and the session passes the batch on (D-9); `overview.md` correctly says "Later".
- **Fix:** describe today's behavior and say that grouping comes with the second brain.

### RV-2, minor: `docs/adr/0003-stack-and-runtime.md:75`
- **Problem:** the reference episode guards the draws of one episode seed, not the derivation of an episode seed from a series seed, which does not exist yet. "Must be stable across versions" also reads against "No guarantee across versions" in the same ADR.
- **Fix:** word it as a consequence, limit the guard to the draws of an episode, name a reference test for the derivation in 0007.

### RV-3, minor: `docs/architecture/overview.md:89`, `:92`, `.claude/rules/simulation.md:16`
- **Problem:** the rerun guarantee is given without "when the brain is deterministic"; the docs disagree on whether events come with 0007 or 0008 (approved spec 0007: 0008).
- **Fix:** add the condition; name 0008 for the events.
