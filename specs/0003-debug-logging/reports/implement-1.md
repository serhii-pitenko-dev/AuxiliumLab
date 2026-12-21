# Implement 1: T-1, T-2

## Done
- **T-1**: `src/AiSandBox.Host/appsettings.json`: levels, console minimum level and the file sink as in D-1 to D-3. `Program.cs` is unchanged.
- **T-2**, in `tests/AiSandBox.Host.UnitTests/`:
  - `HostFactory.cs` (new): the test host of D-5. `LogFolder` is its temporary folder (`aisandbox-host-*`).
  - `ClientRoutingTests.cs`, `ErrorHandlingTests.cs`, `HealthEndpointTests.cs`, `TelemetryTests.cs`: every `new WebApplicationFactory<Program>()` is now `new HostFactory()`; nothing else changed in the tests.
  - `MSTestSettings.cs`: `[assembly: DoNotParallelize]` with the reason (D-4).

## Finding: the log can still be open after the test host is disposed
Running in sequence (D-4) is not enough on its own. With a plain delete after `base.DisposeAsync()`, 6 of 6 test runs failed with "file is being used by another process", always in `TelemetryTests` where the output shows the test name.

- Cause, from the ASP.NET Core and .NET 11.0.1 sources: both Host's own `RunAsync` and `WebApplicationFactory` dispose the host. The second caller returns at once while the first is still working. `WebApplicationFactory` offers nothing to wait for.
- Second effect, from the Serilog source, not observed: Host closes its log with `Log.CloseAndFlush()`, so a late close could close the log of the next host.
- Solution: `HostFactory.DisposeAsync` waits until Host has reset `Log.Logger` and the folder can be deleted. It polls every 20 ms and throws `TimeoutException` after 30 s.

## Checks
- Build: 0 warnings, 0 errors. `check-references.ps1`: no error reported.
- Unit tests with the final code: 9 runs, each 21 of 21 green, about 10 to 11 s per run.
- After the last run there was no `aisandbox-host-*` folder in the temporary folder, no `host-*.log` under `src/` or `tests/`, and no `src/AiSandBox.Host/logs/`. The failing first runs had left 10 folders; I deleted them.
- Host started from a scratch folder with the committed settings: the file has the start messages and the request line with a TraceId in the format of D-3; the console shows the same events.
- Not checked here: level switching, size limit and blocked log folder (tester; the plan's experiment covered them).

## Deviations from the plan
- None in scope. The wait on disposal is an addition to D-5.

## For the Architect and the tester
- Dispose one `HostFactory` before starting the next, also in new tests: with two hosts alive the first disposal closes the log of the second host, its own file stays open and it runs into the 30 s limit (expected from the sources, not tested). Worth a line in the test host rule of T-4.
- To change a setting in one test, use `factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration(...))`: it should be applied after the settings of `HostFactory` and win (not tested; check it in TT-2). Dispose the `HostFactory` too, it deletes the folder.
- The `[DoNotParallelize]` on two methods of `TelemetryTests` is now redundant. I left it: it has its own reason (process-wide telemetry listeners).

## Open questions, blockers
- None.
