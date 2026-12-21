# Test 2: 0002-postgresql-docker

Result: RV-1 verified, no defects. All 19 acceptance criteria pass: the automated tests ran again, the one-off results come from round 1 unless noted. Tested on `91d425c`, clean tree. No test files changed in this round.

- `dotnet test --solution AiSandBox.slnx`: 38 passed, 0 failed, 0 skipped (29 unit, 9 integration). Baseline 21, no regressions.
- `dotnet build AiSandBox.slnx --no-incremental`: 0 warnings, 0 errors. `check-references.ps1`: exit 0, no violations.
- `preflight.ps1`: exit 0, no FAIL; `unit-tests: OK (29 tests in 1 projects)`. WARN: `aisandbox-postgres` not found (with the start command), ports not configured, no Playwright project.

## Open findings
| Id | Result | Evidence |
|---|---|---|
| RV-1 | fixed (no defect in production code) | see below |

`DatabaseHealthEndpointTests.UnresolvableHostNameIsUnhealthy` calls `HealthTestHost.AssertDatabaseUnhealthyAsync`, which asserts:
- `/api/health` is 200 `{"status":"Healthy"}`; `/api/health/database` is 503 with exactly `{"status":"Unhealthy"}`;
- exactly one Warning from `DatabaseHealthCheck`;
- the password is in no log entry (message, properties, exception).

The 503 comes from the name resolution, not from the 5 s limit: the test took 0.5 to 0.7 s in 3 separate runs. A real Host process with the same connection string answered 503 in 0.27 s and logged `Database check failed: No such host is known.`, without the password.

RV-2 and RV-3 are text changes: not tested here, they are for the reviewer.

## Coverage
| AC | Method | Tests or check | Result |
|---|---|---|---|
| AC-3 to AC-6, AC-8 to AC-10 | test | same tests as in `test-1.md`, run again | pass |
| AC-7 | test | tests of `test-1.md` plus `UnresolvableHostNameIsUnhealthy` | pass |
| AC-13 | one-off | build, references, solution run and preflight test count repeated; projects in the solution: round 1 | pass |
| AC-14 | one-off | round 1; the "container missing" case seen again in the preflight run (only a comment changed in the script) | pass |
| AC-16 | one-off | round 1; also no Testcontainers container left after this run, 24 volumes before and after | pass |
| AC-18 | one-off | round 1; the lines added since then contain only the synthetic test password | pass |
| AC-1, AC-2, AC-11, AC-12, AC-15, AC-17, AC-19 | one-off | not repeated, subject unchanged: `test-1.md` | pass (round 1) |

## Defects
None.

## Environment problems
None.

## Manual checks for the user
None.
