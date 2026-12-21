# Review 2: 0002-postgresql-docker

Reviewed `c8f2648..042beab`, with the full feature diff `ce62907..042beab` as context. Only read-only git commands, file searches and the reference checker were run. Statements about test results and Npgsql behavior come from `test-2.md` and `implement-2.md`.

Nothing under `src/` changed since round 1. The changes are one test, five text lines (four files plus a script comment), `state.md` and reports.

## Mechanical checks
| Check | Result |
|---|---|
| `engineering/check-references.ps1` | pass: exit 0, no violations |
| No `Random.Shared`, `new Random(`, `Guid.NewGuid(`, `DateTime.Now/UtcNow` in `Domain/`, `Application/` | pass: none anywhere in `src/` |
| `Domain/` has no `using` of `Infrastructure` or an external library | pass: no `using` lines in any `Domain/` |
| Only Host and `AiSandBox.Migrations` call `Add<Context>` | pass: only the two `Program.cs` files |
| Host uses no `AiSandBox.UI.Web` type | pass: only the project reference in the `.csproj` |
| `AppException` subtypes take codes from `ErrorCodes` | pass: there are no subtypes yet |

## Findings of round 1
| Id | Result | Evidence |
|---|---|---|
| RV-1 (major) | fixed: not a defect with Npgsql 11.0.0 | `UnresolvableHostNameIsUnhealthy` covers the case: 200 on `/api/health`, 503 with the exact body, one Warning, no password in the log. A real Host logged `No such host is known.`, so the 503 comes from name resolution and not from the limit. The assumption described Npgsql before 10.0. |
| RV-2 (minor) | fixed | `overview.md` says "e2e test setup"; the `preflight.ps1` header says "optional environment variables". |
| RV-3 (minor) | fixed | `shared.md`, `CLAUDE.md` and `overview.md` say "that stores data", consistent with ADR 0003. |

## Architect's decision: errors that Npgsql does not wrap stay 500
Accepted; no code change needed. The cases need an unusual setting or a server that is not a normal PostgreSQL. Catching `InvalidOperationException`, `NotSupportedException` or `ArgumentException` around the query would hide our own errors, which must reach the 500 handler. The reason given for the decision is not exact, see RV-4.

## New findings

### RV-4, minor: the accepted 500 cases are a small deviation from requirement 6, but are recorded as following it
- **Location:** `state.md` (Log), `plan.md`, D-2
- **Problem:** The Log says these cases stay 500 "as requirement 6 says for any other exception". Requirement 6 also lists "connection or authentication failure" under 503. Read literally, that includes a server asking for an unsupported authentication method, and `Host=0.0.0.0`.
- **Why it matters:** Only the record is affected. A later reader, or the user, would not see that D-2 is slightly narrower than the approved spec.
- **Suggested fix:** Word the Log entry as an accepted deviation from requirement 6 and mention it to the user in the final summary. Optionally add one sentence to D-2. No code or test change.

## Other checks of the changes
- **Secrets:** the only added `Password=` line outside the reports is the new test, with the synthetic test value (allowed by AC-18). `.env` is ignored.
- **Test isolation:** the new test uses `HealthTestHost`, which clears all configuration sources. It needs no Docker, so its project is the right one.
- **Password in the 500 path:** for the unwrapped cases `ApiExceptionHandler` logs the whole exception. The types and causes in `implement-2.md` give no reason to expect the password in them, but no report checks this explicitly.
- **Scope:** nothing outside the plan; no new names.

## Acceptance criteria
All 19 are implemented and verified by their method. One-off results not repeated in round 2 come from round 1; acceptable, because production code, Compose and the setup script are unchanged and only a comment changed in `preflight.ps1`.

## Verdict
**Approve**: no blocker or major findings. RV-4 is minor and does not block.
