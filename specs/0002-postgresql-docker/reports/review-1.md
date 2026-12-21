# Review 1: 0002-postgresql-docker

Reviewed `ce62907..c8f2648`. Only read-only git commands and the reference checker were run; statements about test results come from `test-1.md`. (Finding ids changed by the Architect from `R1-n` to `RV-n`.)

## Mechanical checks
| Check | Result |
|---|---|
| `engineering/check-references.ps1` | pass: exit 0, no violations |
| No `Random.Shared`, `new Random(`, `Guid.NewGuid(`, `DateTime.Now/UtcNow` in `Domain/`, `Application/` | pass: none anywhere in `src/` |
| `Domain/` has no `using` of `Infrastructure` or an external library | pass |
| Only Host and `AiSandBox.Migrations` call `Add<Context>` | pass: only the two `Program.cs` files |
| Host uses no `AiSandBox.UI.Web` type | pass: only the project reference |
| `AppException` subtypes take codes from `ErrorCodes` | pass: there are no subtypes yet |

## Open findings from earlier rounds
None (first round).

## New findings

### RV-1, major: an unresolvable host name probably gives 500 instead of 503
- **Location:** `src/AiSandBox.Host/Health/DatabaseHealthCheck.cs:31` (`catch (NpgsqlException exception)`)
- **Problem:** The check turns only `TimeoutException` and `NpgsqlException` into 503. When the host name cannot be resolved (for example `Host=no-such-host.invalid`), Npgsql lets the `System.Net.Sockets.SocketException` from `Dns.GetHostAddresses` through unwrapped. It would then reach `ApiExceptionHandler`: 500, an Error with the stack trace, and no Warning from the check.
- **Evidence:** From knowledge of earlier Npgsql versions; not run on 11.0.0, and no test covers it: the "unreachable" tests use `127.0.0.1` with a closed port, where the error is wrapped.
- **Why it matters:** Requirement 6 says 503 covers a "connection failure", and AC-7 covers an "unreachable database". A mistyped or unavailable host name is a common case of both. D-2 in the plan lists only `NpgsqlException`, so the code follows the plan, but the plan is narrower than the spec.
- **Suggested fix:**
  1. Add a case with an unresolvable host name (`.invalid`) to `DatabaseHealthEndpointTests`, expecting 503, the body and one Warning.
  2. If it fails, also catch `SocketException` with the same `LogFailed(exception.Message)`, and correct D-2. Do not catch more than that; other exceptions must still give 500.
  3. If it already passes on 11.0.0, keep the test and close the finding without a code change.
- The runner is not affected: it catches every exception and prints its message.

### RV-2, minor: leftovers of decisions this feature closed
- **Location:** `docs/architecture/overview.md:122`, `.claude/skills/architect/scripts/preflight.ps1:4`
- **Problem:** The overview still lists "test infrastructure" as open in ADR 0003, but T-8 removed the database part; only the app under test and base URL for e2e tests remain. The preflight header still says "Configuration (TBD until the project exists)", although the database container now has a default.
- **Suggested fix:** Write "e2e test setup" in the overview. In the script write "Configuration (optional environment variables)".

### RV-3, minor: three texts still say every context has a `DbContext`
- **Location:** `.claude/rules/shared.md:27`, `CLAUDE.md:9`, `docs/architecture/overview.md:17`
- **Problem:** ADR 0003 now says a context gets a `DbContext` and schema only when it has data to store, and Decision has none. These lines still state it for each context.
- **Why it matters:** `shared.md` is a rule that agents follow, so it can lead to an empty `DbContext` in Decision, which the spec puts out of scope.
- **Suggested fix:** Add "that stores data" to the rule in `shared.md`; the other two can follow.

## Review focus
- **Password:** no path found to output, logs, HTTP, process arguments or committed files. Host and the runner parse the string separately from connecting and drop the parser's exception; for connection errors they use only the message. The setup script passes the value through stdin and its errors do not quote it. `compose.yaml` has only variable names.
- **5-second limit:** one limit, on the waiting (`WaitAsync`), independent of the driver. The abandoned task is cancelled, observed and disposed in `EndQueryAsync`; the connection is not pooled.
- **What is caught:** matches D-2, except for RV-1. A request aborted by the client is not caught and logs no Warning from the check.
- **Registration:** connection, migrations assembly and history table are set only in `Add<Context>`, used by Host and the runner. Host has no migration call.
- **Integration tests:** they cannot reach the user's secrets or the Compose database. `HealthTestHost` clears all configuration sources and asserts the resulting value; the runner gets a non-empty string in the child's environment only.
- **ADR 0002, 0003:** respected. `DatabaseHealthCheck` being public (accepted deviation) breaks no rule: the "only `Contracts/` is public" rule is for contexts.

## Requirement 9 (T-8)
Every listed item is present, and the preflight logic matches the four cases of AC-14 and the `docker: FAIL` case of AC-15. The migration command in `migrations.md` has project, startup project, context and output folder. Leftovers: RV-2 and RV-3.

## Acceptance criteria and scope
- All 19 criteria have an implementation and a check by their method. The gap is in AC-7: the unresolvable host name (RV-1).
- `test-1.md` says OC-3 (AC-11) ran with `-UserSecretsId` and `-p` instead of the literal commands. The plan requires that, to protect the user's values; accepted.
- Nothing outside the plan's scope, no unused abstractions. No use cases were added, so ADR 0004 has nothing to check. Names do not conflict with the glossary.

## Verdict
**Changes required**: RV-1 (major). RV-2 and RV-3 are minor and do not block.
