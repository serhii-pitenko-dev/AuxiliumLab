using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Serilog.Core;
using Serilog.Events;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// A database, the Host that uses it, its brain and its log. Can bring a series into each state. Like
/// <see cref="SeriesHost"/> it needs [DoNotParallelize].
/// </summary>
internal sealed class SeriesScenario : IAsyncDisposable, ILogEventSink
{
    /// <summary>The number of saved results of the series in every state but Queued.</summary>
    public const int SavedResults = 3;

    /// <summary>The text of the exception of a failed episode; only the log may have it.</summary>
    public const string FailureText = "planned-secret-failure";

    public const int Processors = 8;

    private const int Episodes = 20;

    private readonly CancellationToken cancellationToken;
    private readonly ConcurrentQueue<LogEvent> events = [];
    private readonly Dictionary<string, string?> settings;
    private readonly TimeProvider? clock;
    private readonly Action<IServiceCollection>? configure;
    private SeriesHost? host;
    private long lastSeed = 1000;

    private SeriesScenario(
        string database,
        Dictionary<string, string?> settings,
        TimeProvider? clock,
        Action<IServiceCollection>? configure,
        CancellationToken cancellationToken)
    {
        Database = database;
        this.settings = settings;
        this.clock = clock;
        this.configure = configure;
        this.cancellationToken = cancellationToken;
    }

    public string Database { get; }

    public ScriptedBrain Brain { get; } = new();

    public SeriesHost Host => host!;

    public IReadOnlyList<LogEvent> Events => [.. events];

    /// <summary>Host is started and accepts commands.</summary>
    /// <param name="clock">Replaces the one of the computer.</param>
    /// <param name="oneConnection">
    /// Host has a pool of one connection, so whatever it does next uses the connection of what it did before.
    /// </param>
    /// <param name="configure">Replaces more services of Host.</param>
    public static async Task<SeriesScenario> StartAsync(
        PostgresServer server,
        CancellationToken cancellationToken,
        Dictionary<string, string?>? settings = null,
        TimeProvider? clock = null,
        bool oneConnection = false,
        Action<IServiceCollection>? configure = null)
    {
        var database = await server.CreateMigratedDatabaseAsync(cancellationToken);
        if (oneConnection)
        {
            database = new NpgsqlConnectionStringBuilder(database) { MaxPoolSize = 1 }.ConnectionString;
        }

        var scenario = new SeriesScenario(database, settings ?? [], clock, configure, cancellationToken);
        await scenario.RestartAsync();
        return scenario;
    }

    /// <summary>Host is started; the database can be missing or without tables.</summary>
    public static SeriesScenario StartWithoutWaiting(
        string database, CancellationToken cancellationToken, Dictionary<string, string?>? settings = null)
    {
        var scenario = new SeriesScenario(database, settings ?? [], clock: null, configure: null, cancellationToken);
        scenario.StartHost();
        return scenario;
    }

    /// <summary>A normal shutdown and a new start of Host.</summary>
    public async Task RestartAsync()
    {
        await StopHostAsync();
        StartHost();
        await Host.WaitUntilReadyAsync(cancellationToken);
    }

    /// <summary>A normal shutdown.</summary>
    public async Task StopHostAsync()
    {
        if (host is not null)
        {
            await host.DisposeAsync();
            host = null;
        }
    }

    /// <summary>A new series with a seed of its own.</summary>
    public Task<SeriesStartedDto> StartSeriesAsync(int episodes, int? threads = null) =>
        StartSeriesAsync(episodes, ++lastSeed, threads);

    public Task<SeriesStartedDto> StartSeriesAsync(int episodes, long seed, int? threads = null)
    {
        Brain.Know(seed, episodes);
        return Host.StartSeriesAsync(
            new StartSeriesDto { Episodes = episodes, Seed = seed, Threads = threads }, cancellationToken);
    }

    /// <param name="series">With its seed.</param>
    public Task<SeriesStartedDto> StartSeriesAsync(StartSeriesDto series)
    {
        Brain.Know(series.Seed!.Value, series.Episodes!.Value);
        return Host.StartSeriesAsync(series, cancellationToken);
    }

    /// <summary>Starts a series and waits until it is completed.</summary>
    public async Task<SeriesDto> RunSeriesAsync(StartSeriesDto series) =>
        await WaitForStateAsync((await StartSeriesAsync(series)).Id, "Completed");

    /// <summary>The answer of a successful GET.</summary>
    /// <param name="path">After /api.</param>
    public async Task<T> ReadAsync<T>(string path) =>
        (await Host.Client.GetFromJsonAsync<T>($"/api{path}", cancellationToken))!;

    /// <summary>Starts a series with this text as the body and returns the text of the answer.</summary>
    public async Task<(HttpStatusCode Status, string Body)> PostSeriesAsync(string json)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await Host.Client.PostAsync("/api/series", content, cancellationToken);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(cancellationToken));
    }

    /// <summary>Sends a POST. Text has the answer, Code that of its ProblemDetails, null after a success.</summary>
    /// <param name="path">After /api.</param>
    /// <param name="key">The header Idempotency-Key.</param>
    public async Task<(HttpStatusCode Status, string Text, string? Code)> PostAsync(
        string path, object? body = null, string? key = null, CancellationToken giveUp = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api{path}")
        {
            Content = body is null ? null : JsonContent.Create(body, body.GetType()),
        };
        if (key is not null)
        {
            Assert.IsTrue(request.Headers.TryAddWithoutValidation("Idempotency-Key", key));
        }

        using var either = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, giveUp);
        using var response = await Host.Client.SendAsync(request, either.Token);
        var text = await response.Content.ReadAsStringAsync(either.Token);
        return (response.StatusCode, text,
            response.IsSuccessStatusCode ? null : JsonElement.Parse(text).GetProperty("code").GetString());
    }

    public Task ExecuteAsync(string sql) => PostgresServer.ExecuteAsync(Database, sql, cancellationToken);

    /// <summary>Waits until a statement with this text waits for a lock of the test.</summary>
    public Task WaitForBlockedAsync(string statement) => SeriesHost.WaitUntilAsync(
        async () =>
        {
            var waiting = await QueryAsync(
                "SELECT query FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'");
            return (waiting.Any(query => query.Contains(statement, StringComparison.Ordinal)),
                $"Nothing with '{statement}' waits, only: {string.Join("; ", waiting)}");
        },
        cancellationToken);

    public Task<SeriesDto> WaitForStateAsync(long id, string state) =>
        Host.WaitForStateAsync(id, state, cancellationToken);

    /// <summary>
    /// A new series in this state. A Queued one waits behind another that is held back, a Running one holds its episodes
    /// back; <see cref="ScriptedBrain.Release"/> lets both go on.
    /// </summary>
    public async Task<SeriesStartedDto> BringToAsync(string state)
    {
        if (state == "Queued")
        {
            await BringToAsync("Running");
            return await StartSeriesAsync(1);
        }

        var seed = ++lastSeed;
        Brain.Holds = key => key.SeriesSeed == seed && key.Number > SavedResults && state is not ("Completed" or "Failed");
        Brain.Fails = key => key.SeriesSeed == seed && key.Number > SavedResults && state == "Failed"
            ? new InvalidOperationException(FailureText)
            : null;
        var series = await StartSeriesAsync(state == "Completed" ? SavedResults : Episodes, seed, threads: 1);
        if (state is "Completed" or "Failed")
        {
            await WaitForStateAsync(series.Id, state);
            return series;
        }

        await Host.WaitForSeriesAsync(series.Id, item => item.Done == SavedResults, cancellationToken);
        if (state == "Stopped")
        {
            Assert.AreEqual(HttpStatusCode.NoContent, await SendAsync(HttpMethod.Post, $"/{series.Id}/stop"));
        }
        else if (state == "Interrupted")
        {
            await RestartAsync();
        }

        Assert.AreEqual(state, (await GetAsync(series.Id)).State);
        return series;
    }

    public Task<SeriesDto> GetAsync(long id) => Host.GetSeriesAsync(id, cancellationToken);

    /// <summary>Sends a request without a body.</summary>
    public async Task<HttpStatusCode> SendAsync(HttpMethod method, string path) => (await SendForCodeAsync(method, path)).Status;

    /// <summary>Returns the status and the code of the ProblemDetails, null after a success.</summary>
    public async Task<(HttpStatusCode Status, string? Code)> SendForCodeAsync(
        HttpMethod method, string path, HttpContent? content = null)
    {
        using var request = new HttpRequestMessage(method, $"/api/series{path}") { Content = content };
        using var response = await Host.Client.SendAsync(request, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            return (response.StatusCode, null);
        }

        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return (response.StatusCode, problem.RootElement.GetProperty("code").GetString());
    }

    /// <summary>The first column as text of every row.</summary>
    public Task<string[]> QueryAsync(string sql) => PostgresServer.QueryAsync(Database, sql, cancellationToken);

    /// <summary>The numbers of the episodes with a saved result.</summary>
    public async Task<int[]> GetSavedNumbersAsync(long id) =>
    [
        .. (await QueryAsync(
            $"SELECT number::text FROM simulation.episode_results result WHERE series_id = {id} ORDER BY result.number"))
            .Select(int.Parse),
    ];

    /// <summary>Everything that a command could change, and all results. Not the running time, which goes on.</summary>
    public Task<string[]> GetSnapshotAsync(long id) => QueryAsync(
        $"""
        SELECT concat_ws(' ', state, queue_position, requested_threads, used_threads, won, lost, failed, created,
            first_started, ended, failure_reason, last_error_code)
        FROM simulation.series WHERE id = {id}
        UNION ALL
        SELECT string_agg(result::text, ';' ORDER BY number) FROM simulation.episode_results result WHERE series_id = {id}
        HAVING count(*) > 0
        """);

    void ILogEventSink.Emit(LogEvent logEvent) => events.Enqueue(logEvent);

    public async ValueTask DisposeAsync() => await StopHostAsync();

    /// <summary>After <see cref="StopHostAsync"/>. Does not wait until commands are accepted.</summary>
    public void StartHost() => host = SeriesHost.Start(
        Database,
        services =>
        {
            Brain.Register(services);
            services.AddSingleton(new ProcessorCount(Processors));
            services.AddSingleton<ILogEventSink>(this);
            if (clock is not null)
            {
                services.AddSingleton(clock);
            }

            configure?.Invoke(services);
        },
        settings);
}
