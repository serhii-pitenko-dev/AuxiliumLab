# Review report, round 2: 0001-solution-skeleton

Saved by the Architect from the reviewer's returned report (feature part only; the reviewer also checked the separate branch `process/ui-checks`, whose findings PU-1..PU-7 are fixed there).

Reviewed commit `0036d3d` by reading; the mechanical checks were rerun. Build and tests were not run by the reviewer: "0 warnings, 21 of 21 green in 4 runs" is the Architect's result.

**Verdict: approve.** RV-1 to RV-4 are fixed. No new findings.

## Mechanical checks
| Check | Result |
|---|---|
| `pwsh -NoProfile -File engineering/check-references.ps1` | pass: no output, exit 0 |
| No `Random.Shared`, `new Random(`, `Guid.NewGuid(`, `DateTime.Now`/`UtcNow` in `Domain/`, `Application/` | pass (none anywhere in `src` or `tests`) |
| `Domain/` has no `using` of Infrastructure or an external library | pass (no `.cs` files there yet) |
| Only Host calls `Add<Context>` | pass (`src/AiSandBox.Host/Program.cs:40-42` only) |
| Host code uses no `AiSandBox.UI.Web` type | pass (only the project reference, `AiSandBox.Host.csproj:18`) |
| Production `AppException` subtypes take codes from `ErrorCodes` | pass (no production subtypes) |
| Commands and queries (ADR 0004) | pass (no use cases) |
| Glossary names | pass |

## Open findings from round 1
- RV-1: fixed. `TelemetryTests.cs:86-93` always sets the endpoint, to a blank value in the "unset" case; the new assertion shows that the setting overrides the machine's variable.
- RV-2: fixed. `implementer.md` and ADR 0001 name the checker; `implementer.md:19` allows a table change only when the plan names the project or reference.
- RV-3: fixed. `overview.md` has `Host --> SK`.
- RV-4: fixed. `tests.md:8` says "external network (loopback is allowed)".

## New findings
None.

## Observations (not findings)
- Only the AC-20 test isolates itself from the machine's `OTEL_EXPORTER_OTLP_ENDPOINT`. On a machine with that variable, Host still exports the telemetry of the AC-19 test. This does not weaken what the test asserts.
- The fixes went from implement straight to review, although `stages/implement.md` step 6 puts `test` in between. The Architect ran the suite; one test and documents changed.
