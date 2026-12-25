using System.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Serilog;
using Serilog.Core;

namespace AiSandBox.Tests.Shared;

/// <summary>
/// Host in the in-memory test server, with its log in its own temporary folder that is deleted on disposal.
/// Every test that starts Host uses this class, except those of the health endpoints. Its database is only the given one:
/// Host starts the worker of the series, which would otherwise change the developer's database from the user secrets.
/// Serilog writes through a process-wide logger, so test classes that use this host need [DoNotParallelize].
/// </summary>
/// <param name="connectionString">Empty: without a database.</param>
internal sealed class HostFactory(string connectionString = "") : WebApplicationFactory<Program>
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(20);

    public string LogFolder { get; } = Directory.CreateTempSubdirectory("aisandbox-host-").FullName;

    // The synchronous Dispose of the base class calls this method too.
    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();

        // Host closes its log at the end of its own RunAsync, which can be after the base class has returned.
        var elapsed = Stopwatch.StartNew();
        while (!TryDeleteLogFolder())
        {
            if (elapsed.Elapsed > WaitLimit)
            {
                throw new TimeoutException($"Host did not close its log in {LogFolder}.");
            }

            await Task.Delay(PollInterval);
        }
    }

    // Not UseSetting: it also returns an empty value for the parent section, and Serilog then drops the sink.
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(
            [
                new("Serilog:WriteTo:File:Args:path", Path.Combine(LogFolder, "host-.log")),
                new("ConnectionStrings:AiSandBox", connectionString),

                // Never the real trainer of appsettings.json: nothing listens on port 1.
                new("Trainer:Address", "http://127.0.0.1:1"),
            ]));

    private bool TryDeleteLogFolder()
    {
        if (!Directory.Exists(LogFolder))
        {
            return true; // Disposed before.
        }

        // Host resets Log.Logger when it closes its log. Closing it later would close the log of the next host.
        if (!ReferenceEquals(Log.Logger, Logger.None))
        {
            return false;
        }

        try
        {
            Directory.Delete(LogFolder, recursive: true);
            return true;
        }
        catch (IOException)
        {
            return false; // The file is still open.
        }
    }
}
