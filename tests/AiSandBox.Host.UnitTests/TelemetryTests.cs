using System.Collections;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace AiSandBox.Host.UnitTests;

[TestClass]
public sealed class TelemetryTests
{
    private const string EndpointKey = "OTEL_EXPORTER_OTLP_ENDPOINT";
    private const string ProtocolKey = "OTEL_EXPORTER_OTLP_PROTOCOL";
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(20);

    public required TestContext TestContext { get; init; }

    // Not parallel: telemetry listeners are process-wide and would also see requests of other test hosts.
    [TestMethod]
    [DoNotParallelize]
    public async Task HealthRequestIsTracedAndMeasuredByHostRegistration()
    {
        var activities = new SynchronizedItems<Activity>();
        var metrics = new SynchronizedItems<MetricSnapshot>();
        await using var factory = new HostFactory();
        await using var observedFactory = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            // These only extend the providers Host registers; without Host's registration there is no provider.
            services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddInMemoryExporter(activities));
            services.ConfigureOpenTelemetryMeterProvider(metering => metering.AddInMemoryExporter(metrics));
        }));
        using var client = observedFactory.CreateClient();

        using var response = await client.GetAsync("/api/health", TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var tracerProvider = observedFactory.Services.GetService<TracerProvider>();
        var meterProvider = observedFactory.Services.GetService<MeterProvider>();
        Assert.IsNotNull(tracerProvider, "Host registers no tracing.");
        Assert.IsNotNull(meterProvider, "Host registers no metrics.");

        // The test server returns the response before the server activity ends.
        await WaitUntilAsync(
            () =>
            {
                tracerProvider.ForceFlush();
                meterProvider.ForceFlush();
                return activities.Snapshot().Any(IsHealthRequest)
                    && metrics.Snapshot().Any(metric => metric.Name == "http.server.request.duration");
            },
            () => $"Exported activities: [{string.Join(", ", activities.Snapshot().Select(a => a.DisplayName))}], "
                + $"metrics: [{string.Join(", ", metrics.Snapshot().Select(m => m.Name).Distinct())}].");
    }

    [TestMethod]
    [DoNotParallelize]
    public async Task ShutdownExportsTraceToConfiguredEndpoint()
    {
        await using var receiver = OtlpReceiver.Start();
        await using (var factory = new HostFactory())
        await using (var exportingFactory = factory.WithWebHostBuilder(builder => builder
            .UseSetting(EndpointKey, receiver.Endpoint)
            .UseSetting(ProtocolKey, "http/protobuf")
            // Any free port. UseKestrel(0) is not enough here: Kestrel still took its default port 5000.
            .UseSetting(WebHostDefaults.ServerUrlsKey, "http://127.0.0.1:0")))
        {
            // Kestrel waits for the active request on shutdown; the in-memory server does not, and the trace is lost.
            exportingFactory.UseKestrel();
            using var client = exportingFactory.CreateClient();
            using var response = await client.GetAsync("/api/health", TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        }

        // Disposing the factory can return before the last export ends.
        await WaitUntilAsync(receiver.HasHealthTrace, receiver.Describe);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task HealthIsServedWithoutReachableEndpoint(bool endpointIsSet)
    {
        await using var factory = new HostFactory();
        // Host treats a blank endpoint as unset; setting it overrides the variable of the machine that runs the test.
        var endpoint = endpointIsSet ? $"http://127.0.0.1:{GetClosedPort()}" : "";
        await using var configuredFactory = factory.WithWebHostBuilder(builder => builder.UseSetting(EndpointKey, endpoint));
        using var client = configuredFactory.CreateClient();
        Assert.AreEqual(endpoint, configuredFactory.Services.GetRequiredService<IConfiguration>()[EndpointKey]);

        using var response = await client.GetAsync("/api/health", TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    private static bool IsHealthRequest(Activity activity) =>
        activity.Source.Name == "Microsoft.AspNetCore"
        && activity.Kind == ActivityKind.Server
        && activity.GetTagItem("url.path") is "/api/health";

    private async Task WaitUntilAsync(Func<bool> condition, Func<string> describe)
    {
        var elapsed = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.IsLessThan(WaitLimit, elapsed.Elapsed, describe());
            await Task.Delay(PollInterval, TestContext.CancellationToken);
        }
    }

    private static int GetClosedPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    /// <summary>
    /// Local OTLP over HTTP endpoint. It uses HttpListener, not ASP.NET Core: Host's process-wide telemetry would also
    /// trace the requests of a second ASP.NET Core server.
    /// </summary>
    private sealed class OtlpReceiver : IAsyncDisposable
    {
        private readonly HttpListener listener = new();
        private readonly SynchronizedItems<(string Path, byte[] Body)> requests = new();
        private readonly Task loop;

        private OtlpReceiver(string endpoint)
        {
            Endpoint = endpoint;
            listener.Prefixes.Add(endpoint + "/");
            listener.Start();
            loop = ReceiveAsync();
        }

        public string Endpoint { get; }

        public static OtlpReceiver Start() => new($"http://localhost:{GetClosedPort()}");

        // url.path is set on server spans only, so the test client's own span does not count.
        public bool HasHealthTrace() => requests.Snapshot().Any(request =>
            request.Path == "/v1/traces"
            && request.Body.AsSpan().IndexOf("url.path"u8) >= 0
            && request.Body.AsSpan().IndexOf("/api/health"u8) >= 0);

        public string Describe() =>
            $"Received: [{string.Join(", ", requests.Snapshot().Select(r => $"{r.Path} {r.Body.Length} bytes"))}].";

        public async ValueTask DisposeAsync()
        {
            listener.Close();
            await loop;
        }

        private async Task ReceiveAsync()
        {
            while (true)
            {
                HttpListenerContext context;
                try
                {
                    context = await listener.GetContextAsync();
                }
                catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException)
                {
                    return; // The receiver was disposed.
                }

                using var body = new MemoryStream();
                await context.Request.InputStream.CopyToAsync(body);
                requests.Add((context.Request.Url!.AbsolutePath, body.ToArray()));
                context.Response.ContentType = "application/x-protobuf";
                context.Response.Close();
            }
        }
    }

    /// <summary>The exporters add items on other threads while the test reads them.</summary>
    private sealed class SynchronizedItems<T> : ICollection<T>
    {
        private readonly Lock gate = new();
        private readonly List<T> items = [];

        public int Count { get { lock (gate) { return items.Count; } } }

        public bool IsReadOnly => false;

        public T[] Snapshot() { lock (gate) { return [.. items]; } }

        public void Add(T item) { lock (gate) { items.Add(item); } }

        public void Clear() { lock (gate) { items.Clear(); } }

        public bool Contains(T item) { lock (gate) { return items.Contains(item); } }

        public void CopyTo(T[] array, int arrayIndex) { lock (gate) { items.CopyTo(array, arrayIndex); } }

        public bool Remove(T item) { lock (gate) { return items.Remove(item); } }

        public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)Snapshot()).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
