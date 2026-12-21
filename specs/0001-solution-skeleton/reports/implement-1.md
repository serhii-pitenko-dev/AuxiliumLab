# Implementation report 1: 0001-solution-skeleton

Build and tests are green. One decision is needed before the feature is accepted: T-3 departs from the package line of requirement 3 (see "Decision needed").

## Tasks
| Task | State | Files |
|---|---|---|
| T-1 | done | `AiSandBox.slnx`, `global.json`, `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`, `.gitignore` |
| T-2 | done | `src/AiSandBox.SharedKernel/` |
| T-3 | done except the package references, provisional | `src/AiSandBox.{Simulation,Decision,Statistics}/` |
| T-4 | done | `src/AiSandBox.Api.Contracts/`, `src/AiSandBox.Web/` |
| T-5 | done | `src/AiSandBox.Host/` |
| T-6 | done, AC-3 and AC-15 only | `tests/AiSandBox.Host.UnitTests/` |
| T-7 | done | `engineering/check-references.ps1` |

Nothing is committed; all new files are untracked.

## Decision needed: requirement 3 cannot be built as written
Requirement 3 and the plan's package table give each context `Microsoft.Extensions.DependencyInjection.Abstractions` and `Microsoft.Extensions.Configuration.Abstractions`. With them, restore fails with 6 errors `NU1510` (two per context), because warnings are errors.

- Cause (documented): .NET 11 moved both libraries into the base shared framework, and an explicit reference raises NU1510. The documented action for `net11.0`-only projects is to remove the reference: [breaking change](https://learn.microsoft.com/en-us/dotnet/core/compatibility/extensions/11/extensions-in-shared-framework), [NU1510](https://learn.microsoft.com/en-us/nuget/reference/errors-and-warnings/nu1510). Also checked locally: both DLLs are in `Microsoft.NETCore.App.Ref` 11.0.1.
- Current state, provisional: I removed the two `PackageReference` items from the three contexts and the two `PackageVersion` lines. The module signature compiles unchanged.
- Options:
  1. Accept the removal (recommended). The spec (requirement 3 and the package constraint) and the plan's package table need correcting, which only the user can approve for the spec.
  2. Keep the packages and suppress NU1510. This adds a warning exception that requirement 1 does not list, for references that have no effect.
- Consequence for review: the rule "packages used only by the module class, never in `Domain/`" can no longer be seen from package references. These namespaces are now available to every project.

## Commands run in the working copy
| Command | Result |
|---|---|
| `dotnet build AiSandBox.slnx` | succeeded, 0 warnings, 0 errors |
| `dotnet test --solution AiSandBox.slnx` | total 6, succeeded 6, failed 0, skipped 0 |
| `pwsh -NoProfile -File engineering/check-references.ps1` | no output, exit 0 |

## Extra checks (not a replacement for the tester's)
- Host on port 5080 with the OTLP endpoint set to a closed port: `/`, `/some/client/route`, `/apiary`, `/a.b/c` gave 200 `text/html`; `/api`, `/api/`, `/api/unknown`, `/api/a.js`, `/missing.js` gave 404; `/api/health` gave 200 `{"status":"Healthy"}`; HEAD on a client route gave 200 `text/html`; one Serilog line per request.
- Headless Edge on `/` rendered `API: Healthy`. `API: unavailable` (AC-9) was not tried.
- Disposable copy, throwing actions: 400 with code `X` and 500 with code `Unexpected`, both `application/problem+json`, also with `Accept: text/html`; no `secret` in the body; logged at Warning and Error.
- Disposable copy, checker: Simulation -> Decision and the unknown project `AiSandBox.Extra` each gave one violation line and exit 1.
- Disposable copy, CA2016: a token not passed on in Host failed the build with CA2016.
- Not checked: telemetry export (AC-19, AC-24, AC-25) and the endpoint-unset request of AC-20 as a separate case.

The Host and browser processes I started are stopped, port 5080 is free, and the copy is deleted.

## Deviations and choices
- Package references of T-3: see above. No other deviation from the plan.
- No analyzer rule is switched off. `.editorconfig` only raises CA2016 to error and sets basic formatting.
- The exception handler writes its response with `TypedResults.Problem(...).ExecuteAsync`. It is only a response writer, not a minimal API endpoint. It uses the registered `IProblemDetailsService` and still answers with `application/problem+json` when the request does not accept it.
- `HealthDto.Healthy` is a constant shared by Host and Web, so the two cannot drift apart.
- The Web project has no launch profile, because it only runs through Host. Bootstrap, the navigation menu and the sample pages of the template are removed.

## Notes for the tester
- Public test-only controllers trigger CA1822 when an action does not use instance state. Making the action use `ControllerBase` members avoids it.
- In a run with several test hosts, one request log line was missing from the console. The cause was not investigated (likely Serilog's static logger shared by the hosts, or a host disposed before the line was written): do not assert on console output. `MSTestSettings.cs` runs tests in parallel at method level.

## Open questions
- The decision on requirement 3 above. There are no other blockers.
