# Spec review: 0002-postgresql-docker

Reviewer: ChatGPT (round 1, 2026-12-21), exchanged through `.review/0002-*.md`. Findings verbatim; the Architect's decision under each.

## SR-1 — major — Migration runner dependency boundary

- Section: Requirements 4, 7 and 8. See docs/architecture/overview.md:62 and engineering/check-references.ps1.
- Problem: “No other project references it” conflicts with explicitly allowing IntegrationTests -> Migrations. The checker permits edges without requiring them, so the two enforcement mechanisms would disagree if that reference were added.
- Why it matters: A reviewer could reject a build dependency that the checker accepts. Conversely, launching a separate process requires a reliable way to locate a built runner in a clean checkout.
- Suggested change: Choose one rule. Either exclude Migrations from the test allowlist and arrange an explicit build, or allow only a test build-order reference with ReferenceOutputAssembly=false. Keep production dependencies forbidden. Specify how the test locates the runner for the current configuration and verify execution from a clean checkout.

**Decision: accepted.** The contradiction is real. The rule is now "no production project references it"; the test project has a build-order-only reference and starts the runner from its own build output. How the path is found is left to the plan. AC-11 covers the clean clone.

## SR-2 — major — Test database isolation is not demonstrated

- Section: Requirements 2 and 7, AC-3, AC-6, AC-9 and AC-10.
- Problem: A healthy response cannot identify the database used. Host can ignore the test override and still pass AC-6 when Compose is running. A runner that falls back to local settings can modify the developer database before AC-3 fails. The Development settings also supply a value when the environment override is simply removed.
- Why it matters: The suite promises never to use Compose. An accidental fallback risks modifying persistent data and makes results machine-dependent.
- Suggested change: Inject the disposable connection explicitly into each test host and the child process. Fail before launching migrations if the resolved test target is missing or differs from the disposable endpoint/database. Use a deliberately unusable fallback in tests. With Docker available and Compose absent, verify both processes use the override. For AC-9 use a host configuration with the key genuinely absent and no inherited fallback. Avoid process-wide environment changes across parallel tests.

**Decision: accepted (partly).** Taken: connection strings are passed explicitly to every process and test host, an empty one fails the test first, no process-wide environment changes, and the case with the key genuinely absent (AC-7). Not taken: comparing the resolved target with the container before each launch. The harness sets the value itself, and AC-5 and AC-7 fail if the override is ignored, also while Compose is running.

## SR-3 — major — Real context wiring and schema ownership can go untested

- Section: Requirements 3, 4 and 6, AC-3, AC-6 and AC-11.
- Problem: A runner configured independently and a health action using a direct connection could pass even if AddSimulation or AddStatistics omits its DbContext, maps the wrong default schema or uses different settings. The manually authored schema operations do not prove the EF model defaults.
- Why it matters: Feature 0004 depends on these registrations. A successful connectivity probe or an empty model comparison does not establish them.
- Suggested change: Add a check of both registrations through the actual context modules in a scope. Verify provider, effective database and model default schema. Keep internal types internal. An authorized check in the migrations assembly or a one-off inspection is sufficient. Separately run Host against a fresh database before the runner and verify neither startup nor health creates schemas or history tables.

**Decision: accepted.** The solution is simpler than proposed. The runner now gets its `DbContext`s through `Add<Context>`, so AC-3 tests the real registrations and the settings exist once (verified in an experiment). The default schema is checked in the model snapshots (AC-12). Host creating no schema is AC-9. This changes the 0001 rule that only Host calls `Add<Context>`: the runner may too.

## SR-4 — major — The timeout criterion accepts a violation

- Section: Requirement 6 and AC-8.
- Problem: The contract says five seconds. A probe that waits nine seconds passes AC-8. Independent five-second budgets for opening and querying could also exceed the total.
- Why it matters: The client may wait substantially longer than promised. A silent TCP peer exercises connection setup but may never reach query execution.
- Suggested change: Define one five-second elapsed budget across connection acquisition, open and query. Allow a small documented scheduling tolerance in the assertion and reserve ten seconds for the test watchdog. Check the 503 body too. Verify that a delayed query receives only the remaining budget, using a controlled test seam if necessary. Distinguish probe timeout from client cancellation.

**Decision: accepted.** More serious than the finding says: in an experiment Npgsql ignored a 5-second token and returned after 15 s (silent server) and 60 s (paused container). One 5-second limit that does not rely on driver cancellation; the assertion is 6 s and checks the body; the paused container covers the query phase (AC-8). A separate test seam for the remaining budget is not needed: there is only one limit.

## SR-5 — major — Partial migration failure and retry

- Section: Requirement 4 and AC-3 through AC-5.
- Problem: An unreachable database fails before any schema change. Nothing defines the outcome when one context succeeds and the next fails. The stated per-context applied counts are never asserted.
- Why it matters: A failed invocation can leave a partly initialized database. Rerunning after repair is the natural local recovery path.
- Suggested change: State the intended partial-success policy. A simple option is deterministic order, stop on first failure, retain committed migrations, identify the failing context and exit 1. In a disposable database force failure of the second context, remove the cause and retry. Assert the first history entry is unchanged, only the missing migration is applied and a subsequent run reports zero for both. Also assert initial counts in AC-3. Document whether simultaneous runner invocations are supported.

**Decision: accepted.** Fixed order, stop at the first failure, committed migrations stay, retry continues (AC-10); counts are asserted in AC-3 and AC-4. Simultaneous runners: documented as not supported.

## SR-6 — major — Failure handling and redaction

- Section: Requirements 2, 4 and 6, AC-5 and AC-7. See .claude/rules/host-api.md and src/AiSandBox.Host/Program.cs.
- Problem: The existing generic handler maps unexpected errors to 500. The probe requires a dedicated 503 response, but malformed settings and authentication/query failures are unspecified. AC-5 checks only an unreachable host, which may never exercise sensitive parsing errors. AC-7 counts warnings without identifying the event.
- Why it matters: Invalid configuration may prevent Host startup, fall through to the generic 500 response or expose credentials in diagnostics. Unrelated framework messages can make the warning count unstable.
- Suggested change: Define which expected failures yield the unhealthy result and keep unexpected programming faults on the normal error path. Verify startup, ordinary health and database health with malformed settings and invalid credentials. Use a unique synthetic password and check runner stdout/stderr, Host logs and HTTP output for leakage. Count one application probe warning by category or event ID. Keep the public response limited to the status.

**Decision: accepted.** The 503 cases are listed, everything else stays 500. Verified: for a malformed connection string Npgsql's inner exception contains the invalid value, so requirement 7 forbids printing or logging it. AC-5 and AC-7 use unique secrets, and the Warning is counted for the check only.

## SR-7 — major — Preflight conflates process state with readiness

- Section: Requirements 1 and 8, AC-13 and AC-14. See .claude/skills/architect/scripts/preflight.ps1:41–56.
- Problem: Preflight currently checks State.Status == running. A starting or unhealthy PostgreSQL container can be running. Defaulting the container name also activates Docker checks for every preflight, including unrelated changes. AC-14 checks only the build hook.
- Why it matters: The readiness check can pass too early, while unrelated work may be blocked by a stopped Compose service even though the fast baseline and isolated tests do not use it.
- Suggested change: Separate Docker availability, Compose readiness and fast-test results. Specify when Compose is mandatory. When required, check health and define behavior for starting, unhealthy, missing and overridden containers. Add cases for an unhealthy running container and AUXILIUM_DB_CONTAINER. Document whether baseline execution continues after an infrastructure failure.

**Decision: accepted.** Verified in `preflight.ps1`: it checks only `running`. Now health is checked, and a missing Compose database is WARN instead of FAIL, because no automated test uses it. Docker itself is always checked and is FAIL, because the integration tests need it. AC-14 and AC-15 cover the cases.

## SR-8 — minor — Reproducible EF tooling check

- Section: Requirement 5, AC-11 and F1.
- Problem: AC-11 compares existing models. It does not show that the pinned local tool can scaffold a migration for each internal context. The trial used a different global version.
- Why it matters: More than one context and a separate migrations assembly make startup and target selection consequential.
- Suggested change: Record commands from the repository root with explicit project, startup project and context. Verify the resolved tool version after restore. During F1 scaffold a disposable migration per context, inspect its destination and snapshot, and discard it in an isolated copy. Limit generated-code treatment to migration artifacts, excluding handwritten runner code.
- Reference: [EF Core CLI — target and startup projects](https://learn.microsoft.com/en-us/ef/core/cli/dotnet#target-project-and-startup-project).

**Decision: accepted.** Exact command in `rules/migrations.md`, tool version in AC-12, a disposable migration per context in F1, `generated_code` limited to the migration folders.

## SR-9 — minor — Package list and solution membership

- Section: Constraints, requirements 7–8 and AC-12.
- Problem: The package list does not distinguish newly introduced dependencies from existing centrally managed MSTest and Microsoft.AspNetCore.Mvc.Testing packages. AC-12 checks build and allowed references but neither proves the new projects are listed in the solution.
- Why it matters: A project can exist on disk and pass the reference allowlist while solution-wide test discovery misses it.
- Suggested change: Label the list as new packages and explicitly permit reuse of existing test dependencies. Check solution membership for both projects and demonstrate that the solution command discovers the integration tests while the fast baseline excludes them.

**Decision: accepted.** The list is labelled as new packages; AC-13 checks solution membership and test discovery.

## SR-10 — minor — Reproducible setup and cleanup

- Section: Requirements 1, 2 and 7, AC-2, AC-10, AC-14 and F2.
- Problem: Host defaults depend on the Development launch profile. Runner settings resolution depends on how its content root is chosen. AC-14 calls for stopping Docker, which can interrupt unrelated workloads. Cleanup after a failed integration test is unverified.
- Why it matters: A machine-specific success or an abandoned container can hide defects in the documented setup.
- Suggested change: Give exact root-directory commands and profile for AC-10 with no inherited connection override. Verify runner settings also resolve when launched by the test harness. Use a unique disposable marker for AC-2 and retain the volume. Simulate an unavailable daemon for AC-14 in an isolated process or test environment. Verify cleanup after both success and a deliberately failed test with the intended Ryuk configuration.

**Decision: accepted.** Verified: run from the repository root, the default host builder does not find the runner's `appsettings.json`; the runner must read it from its output folder. AC-2 uses a marker, AC-11 has exact commands, AC-15 simulates an unreachable daemon, AC-16 checks cleanup.
