using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using AiSandBox.Api.Dtos;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// The real Host on a database of the test, used through its API. A second one on the same database is a restart of
/// Host. Test classes that use it need [DoNotParallelize], see <see cref="HostFactory"/>.
/// </summary>
internal sealed class SeriesHost : IAsyncDisposable
{
    /// <summary>Only reached when something hangs.</summary>
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(20);

    private readonly HostFactory factory;
    private readonly WebApplicationFactory<Program> configured;

    private SeriesHost(
        string connectionString,
        Action<IServiceCollection>? configure,
        IReadOnlyDictionary<string, string?>? settings)
    {
        // Without a value Host would have no database, and every test would wait in vain.
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        factory = new HostFactory(connectionString);
        configured = factory.WithWebHostBuilder(builder => builder
            .ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(settings))
            .ConfigureTestServices(configure ?? (_ => { })));
        Client = configured.CreateClient();
    }

    public HttpClient Client { get; }

    public IServiceProvider Services => configured.Services;

    /// <summary>Starts Host. Commands can still be rejected, see <see cref="WaitUntilReadyAsync"/>.</summary>
    /// <param name="connectionString">
    /// For a migrated database: <see cref="PostgresServer.CreateMigratedDatabaseAsync"/>.
    /// </param>
    /// <param name="configure">Replaces services, for example the brain or the number of processors.</param>
    /// <param name="settings">Replace those of <c>appsettings.json</c>.</param>
    public static SeriesHost Start(
        string connectionString,
        Action<IServiceCollection>? configure = null,
        IReadOnlyDictionary<string, string?>? settings = null) => new(connectionString, configure, settings);

    /// <summary>Starts Host and waits until it accepts commands.</summary>
    public static async Task<SeriesHost> StartReadyAsync(
        string connectionString, CancellationToken cancellationToken, Action<IServiceCollection>? configure = null)
    {
        var host = Start(connectionString, configure);
        try
        {
            await host.WaitUntilReadyAsync(cancellationToken);
            return host;
        }
        catch
        {
            await host.DisposeAsync();
            throw;
        }
    }

    /// <summary>Waits until the worker has looked for interrupted series. Changes nothing.</summary>
    public Task WaitUntilReadyAsync(CancellationToken cancellationToken) => WaitUntilAsync(
        async () =>
        {
            // No series has the id 0: 404 when commands are accepted, 503 before.
            using var response = await Client.PostAsync("/api/series/0/stop", null, cancellationToken);
            return (response.StatusCode == HttpStatusCode.NotFound, $"Stop answers {response.StatusCode}.");
        },
        cancellationToken);

    public async Task<SeriesStartedDto> StartSeriesAsync(StartSeriesDto series, CancellationToken cancellationToken)
    {
        using var response = await Client.PostAsJsonAsync("/api/series", series, cancellationToken);
        Assert.AreEqual(
            HttpStatusCode.Created, response.StatusCode, await response.Content.ReadAsStringAsync(cancellationToken));
        return (await response.Content.ReadFromJsonAsync<SeriesStartedDto>(cancellationToken))!;
    }

    public async Task<SeriesDto> GetSeriesAsync(long id, CancellationToken cancellationToken) =>
        (await Client.GetFromJsonAsync<SeriesDto>($"/api/series/{id}", cancellationToken))!;

    /// <summary>Waits until the saved series meets the condition and returns it.</summary>
    public async Task<SeriesDto> WaitForSeriesAsync(
        long id, Func<SeriesDto, bool> condition, CancellationToken cancellationToken)
    {
        SeriesDto? series = null;
        await WaitUntilAsync(
            async () =>
            {
                series = await GetSeriesAsync(id, cancellationToken);
                return (condition(series), $"Last seen: {series}");
            },
            cancellationToken);
        return series!;
    }

    /// <param name="state">Queued, Running, Stopped, Interrupted, Completed or Failed.</param>
    public Task<SeriesDto> WaitForStateAsync(long id, string state, CancellationToken cancellationToken) =>
        WaitForSeriesAsync(id, series => series.State == state, cancellationToken);

    /// <summary>A normal shutdown of Host.</summary>
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await configured.DisposeAsync();
        await factory.DisposeAsync();
    }

    /// <summary>Asks again and again until the condition is met. Fails with what was seen last.</summary>
    public static async Task WaitUntilAsync(
        Func<Task<(bool Met, string Seen)>> check, CancellationToken cancellationToken)
    {
        var elapsed = Stopwatch.StartNew();
        while (true)
        {
            var (met, seen) = await check();
            if (met)
            {
                return;
            }

            Assert.IsLessThan(WaitLimit, elapsed.Elapsed, seen);
            await Task.Delay(PollInterval, cancellationToken);
        }
    }
}
