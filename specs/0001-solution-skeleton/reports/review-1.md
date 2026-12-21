# Review report, round 1: 0001-solution-skeleton

Saved by the Architect from the reviewer's returned report; the Architect's notes are at the end.

Reviewed `a6e0d8d..8cb225b` by reading. The only check run was the reference checker; build and test results come from `test-1.md` and the Architect's clean-clone rerun after the renames.

**Verdict: approve.** No blocker or major findings, 4 minor.

## Mechanical checks
| Check | Result |
|---|---|
| `pwsh -NoProfile -File engineering/check-references.ps1` | pass: no output, exit 0 |
| No `Random.Shared`, `new Random(`, `Guid.NewGuid(`, `DateTime.Now`/`UtcNow` in `Domain/`, `Application/` | pass (none anywhere in `src` or `tests`) |
| `Domain/` has no `using` of Infrastructure or an external library | pass (empty) |
| Only Host calls `Add<Context>` | pass (`src/AiSandBox.Host/Program.cs:40-42` only) |
| Host code uses no `AiSandBox.UI.Web` type | pass (the only mention is the project reference) |
| Production `AppException` subtypes take codes from `ErrorCodes` | pass (no production subtypes yet) |
| Commands and queries (ADR 0004) | pass (folders exist, no use cases yet) |
| Glossary names | pass |

## Acceptance criteria
- `test` (AC-3 to AC-7, AC-15, AC-19, AC-20, AC-24): each has a test that asserts the criterion. AC-20 has a gap in its "unset" case, see RV-1.
- `one-off`: all recorded as passed in `test-1.md` with command and result; the code and scripts read agree with those results.
- `manual` (AC-8, AC-9): confirmed by the user on 2026-12-21, per `state.md`.

## Review focus
- Host: one `IExceptionHandler`; the 500 body carries no exception data; the only non-controller route is the D-2 404 rule; no `MapFallbackToFile` (D-1).
- Contexts: only the module classes are public, and only they use the DI and Configuration namespaces.
- Telemetry: registered once in Host; the tests extend that registration and build no second pipeline.
- Tests: no fixed delays (the 20 ms pause is inside a bounded poll); no process environment variables are set.
- Checker table: equals requirement 2 plus the Migrations and `<Context>.UnitTests` rules, nothing broader.
- `.editorconfig`: no rule is switched off.
- `verify-build.ps1`: the new `$command` parameter keeps the `dotnet` calls unchanged; a violation or a missing script gives a non-zero exit and goes through the same block counter.
- `preflight.ps1`: `$LASTEXITCODE` is read right after the checker call; several violation lines are joined into one; the check runs even when the build fails.
- Renames: no old project name remains outside the historical report and the `state.md` log.

## Open findings from earlier rounds
None (round 1).

## New findings
**RV-1, minor: the "unset" case of AC-20 does not control the setting**
- Location: `tests/AiSandBox.Host.UnitTests/TelemetryTests.cs:88-94`
- Problem: with `endpointIsSet == false` the test sets nothing, so Host still reads `OTEL_EXPORTER_OTLP_ENDPOINT` from the machine's environment.
- Why it matters: on a machine with that variable set, the case passes without testing "unset", and Host exports test telemetry to that endpoint.
- Suggested fix: in that case call `UseSetting(EndpointKey, "")`; Host treats a blank value as unset (`Program.cs:16`).

**RV-2, minor: two workflow documents still describe `verify-build` without the reference checker**
- Location: `.claude/agents/implementer.md:24`, `docs/adr/0001-agentic-development-workflow.md:17`
- Problem: both say the hook covers only the build and the unit tests. Requirement 11 does not list this text, so it is a gap in the list, not a skipped task.
- Why it matters: the implementer can be blocked by a check its instructions do not mention, and nothing tells it that extending the allowlist is not an acceptable fix unless the plan names that reference.
- Suggested fix: name the checker in both places; in `implementer.md` add that the table changes only when the plan says so.

**RV-3, minor: the dependency diagram omits Host -> SharedKernel**
- Location: `docs/architecture/overview.md`, Dependencies section
- Problem: the new text says this section explains the allowlist; the script and requirement 2 allow Host -> SharedKernel, the diagram has no such edge. The omission is older than this feature; the claim is new.
- Why it matters: the script and the overview are meant to be kept in step.
- Suggested fix: add `Host --> SK`.

**RV-4, minor: `tests.md` conflicts with the AC-24 test**
- Location: `.claude/rules/tests.md:8`, `tests/AiSandBox.Host.UnitTests/TelemetryTests.cs:63-80`
- Problem: the rule says `*.UnitTests` contains only tests that need no network; the AC-24 test uses loopback, as the spec and plan (TT-5) require.
- Why it matters: a later tester or reviewer following the rule would move or reject that test.
- Suggested fix: change "network" to "external network (loopback is allowed)".

## Observations (not findings)
- Untracked `src/AiSandBox.UI.Web/Properties/launchSettings.json` is not part of the change, but `preflight.ps1` counts untracked files, so the next preflight in this working copy reports `git: FAIL`. Visual Studio may recreate it after deletion.
- The D-2 fallback accepts every method, so `POST /api/health` probably returns 404 instead of 405 (inferred, not run). The spec does not cover it.

## Architect's notes
- Checked by running Host: `POST /api/health` returns 404. To decide in feature 0004, with the first real endpoints.
