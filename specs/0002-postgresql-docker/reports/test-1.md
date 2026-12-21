# Test 1: 0002-postgresql-docker

Result: all 19 acceptance criteria pass, no defects. Tested on `040967f` plus the new, uncommitted tests.

- Unit tests: 28 passed (baseline 21, implementer 6, new 1).
- Integration tests: 9 passed in each of 3 runs in the working copy; also green in the solution run (OC-5).
- Build 0 warnings, 0 errors; `check-references.ps1` no violations.

## Coverage
U = `AiSandBox.Host.UnitTests/DatabaseHealthEndpointTests`, M = `AiSandBox.IntegrationTests/MigrationRunnerTests`, D = `AiSandBox.IntegrationTests/DatabaseHealthTests`.

| AC | Method | Tests or check | Result |
|---|---|---|---|
| AC-1 | one-off | OC-1: `up -d --wait` exit 0, healthy, `5432/tcp -> 127.0.0.1:15450` only; project name `aisandbox` | pass |
| AC-2 | one-off | OC-2: marker value still there in the new container; dropped | pass |
| AC-3 | test | M `EmptyDatabaseGetsBothSchemasWithTheirOwnHistory` | pass |
| AC-4 | test | M `MigratedDatabaseIsNotChanged` (compares the rows including `xmin`) | pass |
| AC-5 | test | M `UnreachableDatabaseFailsWithTheReason`, `WrongPasswordFailsWithTheReason`, `MalformedConnectionStringFailsWithoutItsContent` | pass |
| AC-6 | test | D `ReachableDatabaseIsHealthyAndStaysEmpty` | pass |
| AC-7 | test | U `MissingConnectionStringIsUnhealthy` (key absent), `MalformedConnectionStringIsUnhealthy` (4 cases), `UnreachableDatabaseIsUnhealthy`; D `WrongPasswordIsUnhealthy` | pass |
| AC-8 | test | U `ServerThatNeverAnswersIsUnhealthyWithinTheLimit`; D `DatabaseThatStopsAnsweringIsUnhealthyWithinTheLimit` | pass |
| AC-9 | test | D `ReachableDatabaseIsHealthyAndStaysEmpty` | pass |
| AC-10 | test | M `FailedStatisticsMigrationKeepsSimulationAndIsAppliedByTheNextRun` | pass |
| AC-11 | one-off | OC-3: the four commands in a clone; runner 1 + 1 applied; endpoint 200 `{"status":"Healthy"}` | pass |
| AC-12 | one-off | OC-4: `dotnet ef` 11.0.1; no model changes in both contexts; snapshots `simulation`, `statistics` | pass |
| AC-13 | one-off | OC-5: build and references clean, both projects in the solution; solution run 37 tests (28 + 9); preflight baseline 28 in 1 project | pass |
| AC-14 | one-off | OC-6: healthy OK; stopped, missing, and unhealthy (through `AUXILIUM_DB_CONTAINER`, while `aisandbox-postgres` was healthy) WARN with the start command | pass |
| AC-15 | one-off | OC-7: `docker: FAIL`, `unit-tests: OK (28)`; hook exit 0 with no recorded failure | pass |
| AC-16 | one-off | OC-8: after a green run and a run with one deliberate failure (exit 2) no container and no volume left | pass |
| AC-17 | one-off | OC-9: same password in both places, not in the output; `.env` deleted and recreated with the same credentials; the volume accepts them over TCP, a wrong password is rejected | pass |
| AC-18 | one-off | OC-10: generated password and user name not found in `HEAD` or the new tests; `Password=` / `POSTGRES_PASSWORD` only as variable names or synthetic test values; `git check-ignore .env` exit 0 | pass |
| AC-19 | one-off | OC-11: exit 1, "run engineering/setup-local-db.ps1 to create .env" | pass |

How the one-off checks ran:
- Disposable clones with the new tests copied in, Compose project and secrets id `aisandbox-check`. In OC-3 the setup script therefore had `-UserSecretsId` and Compose had `-p`; OC-1, OC-2 and OC-9 ran between the commands of OC-3 in the same clone.
- Preflight showed `git: FAIL (uncommitted changes)` in the clones, because the copied tests are not committed. Expected, not a defect.
- The clones, containers, volume, network and secrets of the checks are removed.

## Test files
- New: `tests/AiSandBox.IntegrationTests/{PostgresServer,MigrationRunner,MigrationRunnerTests,DatabaseHealthTests}.cs`.
- New: `tests/Shared/HealthTestHost.cs`, compiled into both test projects through a link in their project files. It holds the test host and the log check that were in `DatabaseHealthEndpointTests`.
- Changed: `DatabaseHealthEndpointTests.cs` uses it. The missing connection string is now an absent key (before: a key with the value null), and the body of `/api/health` is checked too.
- The unit tests take about 5 s longer, because the silent server test waits for the limit.

## Open findings from earlier rounds
None (first round).

## Defects
None.

## Environment problems
None.

## Denied commands
None.

## Manual checks for the user
None.
