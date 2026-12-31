# Implement 12: TD-5

Done. Nothing is committed; `state.md` is not changed.

## Done
- `PostgresServer.GetFreePort`: a random port from 20000 to 31999, the first that a `TcpListener` on `IPAddress.Any` can bind. Only `AddressAlreadyInUse` and `AccessDenied` lead to the next try; after 100 tries a clear error.
- No retry of the container start; no assertion, seed, size or time limit changed.

## Files
- Tests: `tests/Shared/Integration/PostgresServer.cs`.

## Runs
| Run | Result |
|---|---|
| `full-tests.ps1 affected f880d68 -Classes` with the five classes | exit code 0: IntegrationTests 32 of 32, Simulation.UnitTests 1606 of 1606, UI.Web.UnitTests 1123 of 1123 |
| `dotnet build`, `check-references.ps1` | 0 warnings, 0 errors; exit code 0 |

`docker ps` during the run showed five servers with a fixed port, one per class: 20325, 21099, 22644, 25284, 25531.

An earlier run also passed, but with the old code (my first edit had not been applied); it does not count.

## Other uses of TcpListener
Left as they are. `MigrationRunnerTests.GetClosedPort` only needs a port on which nothing listens, for the runner's connection error; no container gets it. The others (`DatabaseProxy` and three files of unit tests) were only seen in a search: all bind to loopback in the test process, none is given to `PostgresServer`.

## Deviations
None.

## Limits
- The collision was not reproduced again. It was rare before, so one passed run does not prove the fix; the port range does, together with the experiment in `test-4.md`. The three runs of *after* are still to be repeated.
- Between the check and the start of the container another process can still take the port, as before.

## Open questions
None.
