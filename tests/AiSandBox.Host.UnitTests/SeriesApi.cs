using System.Net;
using System.Text;
using System.Text.Json;
using AiSandBox.Simulation.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;

namespace AiSandBox.Host.UnitTests;

/// <summary>
/// Host without a database, with commands that only remember what they get. The queries are the real ones, unless the test
/// replaces them; the real ones and the commands that are not replaced answer 503.
/// </summary>
internal sealed class SeriesApi : IAsyncDisposable
{
    public const int Processors = 4;

    private readonly HostFactory factory = new();
    private readonly WebApplicationFactory<Program> configured;
    private readonly HttpClient client;

    /// <param name="configure">Replaces services.</param>
    /// <param name="maxBodySize">
    /// In bytes. When given, Host runs on Kestrel with a free port of this computer: the in-memory server has no limit.
    /// </param>
    public SeriesApi(Action<IServiceCollection>? configure = null, long? maxBodySize = null)
    {
        configured = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services
                .AddSingleton(new ProcessorCount(Processors))
                .AddSingleton<IStartSeries>(Commands)
                .AddSingleton<IResumeSeries>(Commands)
                .AddSingleton<ILogEventSink>(Log);
            configure?.Invoke(services);
        }));
        if (maxBodySize is not null)
        {
            configured.UseKestrel(options =>
            {
                options.Limits.MaxRequestBodySize = maxBodySize;
                options.Listen(IPAddress.Loopback, 0);
            });
        }

        client = configured.CreateClient();
    }

    public FakeCommands Commands { get; } = new();

    public CollectedLog Log { get; } = new();

    public static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    public async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string path,
        HttpContent? content,
        CancellationToken cancellationToken,
        params (string Name, string Value)[] headers)
    {
        using var request = new HttpRequestMessage(method, path) { Content = content };
        foreach (var (name, value) in headers)
        {
            Assert.IsTrue(request.Headers.TryAddWithoutValidation(name, value));
        }

        return await client.SendAsync(request, cancellationToken);
    }

    /// <summary>Returns the JSON of a successful GET.</summary>
    public Task<string> GetAsync(string path, CancellationToken cancellationToken) =>
        client.GetStringAsync(path, cancellationToken);

    /// <summary>The answer is 400 with exactly these fields.</summary>
    public Task AssertInvalidAsync(
        HttpMethod method, string path, HttpContent? content, string[] fields, CancellationToken cancellationToken) =>
        AssertInvalidAsync(method, path, content, "ValidationFailed", fields, cancellationToken);

    /// <summary>The answer is 400 with this code and exactly these fields. Returns all messages.</summary>
    public async Task<string[]> AssertInvalidAsync(
        HttpMethod method,
        string path,
        HttpContent? content,
        string code,
        string[] fields,
        CancellationToken cancellationToken,
        params (string Name, string Value)[] headers)
    {
        using var response = await SendAsync(method, path, content, cancellationToken, headers);

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode, body);
        Assert.AreEqual("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(body);
        Assert.AreEqual(code, problem.RootElement.GetProperty("code").GetString());
        var errors = problem.RootElement.GetProperty("errors").EnumerateObject().ToArray();
        CollectionAssert.AreEqual(
            fields, errors.Select(field => field.Name).Order(StringComparer.Ordinal).ToArray(), body);
        var messages = errors.SelectMany(field => field.Value.EnumerateArray(), (_, message) => message.GetString() ?? "");
        Assert.IsTrue(messages.All(message => message is not ""), body);
        // No type names of the JSON reader.
        Assert.DoesNotContain("System.", body);
        return [.. messages];
    }

    /// <summary>The answer is an error with this status and code and nothing else about the failure.</summary>
    public async Task AssertFailedAsync(
        HttpMethod method,
        string path,
        HttpContent? content,
        HttpStatusCode status,
        string code,
        CancellationToken cancellationToken)
    {
        using var response = await SendAsync(method, path, content, cancellationToken);

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        Assert.AreEqual(status, response.StatusCode, body);
        Assert.AreEqual("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(body);
        Assert.AreEqual(code, problem.RootElement.GetProperty("code").GetString());
        Assert.IsFalse(problem.RootElement.TryGetProperty("detail", out _), body);
    }

    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        await configured.DisposeAsync();
        await factory.DisposeAsync();
    }

    internal sealed class FakeCommands : IStartSeries, IResumeSeries
    {
        public StartSeriesCommand? Started { get; private set; }

        /// <summary>Thrown by the start when it is set.</summary>
        public Exception? Failure { get; set; }

        /// <summary>False: the start answers with a series that was there before, which has the seed 1.</summary>
        public bool Creates { get; set; } = true;

        public (long Id, int? Threads)? Resumed { get; private set; }

        public Task<StartedSeries> ExecuteAsync(StartSeriesCommand command, CancellationToken cancellationToken)
        {
            Started = command;
            return Failure is null
                ? Task.FromResult(new StartedSeries(7, Creates ? command.Seed : 1, Creates))
                : Task.FromException<StartedSeries>(Failure);
        }

        public Task ExecuteAsync(long id, int? threads, CancellationToken cancellationToken)
        {
            Resumed = (id, threads);
            return Task.CompletedTask;
        }
    }

    /// <summary>What Host writes to its log.</summary>
    internal sealed class CollectedLog : ILogEventSink
    {
        private readonly Lock gate = new();
        private readonly List<LogEvent> events = [];

        public LogEvent[] Events
        {
            get
            {
                lock (gate)
                {
                    return [.. events];
                }
            }
        }

        public void Emit(LogEvent logEvent)
        {
            lock (gate)
            {
                events.Add(logEvent);
            }
        }
    }
}
