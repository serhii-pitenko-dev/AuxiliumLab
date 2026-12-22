using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Host.UnitTests;

/// <summary>Host's log file with the committed logging configuration.</summary>
[TestClass]
public sealed partial class LoggingTests
{
    private const string LevelKey = "Serilog:MinimumLevel:Override:AiSandBox";
    private const string RequestLineCategory = "Serilog.AspNetCore.RequestLoggingMiddleware";
    private const string OwnCategory = "AiSandBox.LoggingTests";
    private const string FrameworkCategory = "Microsoft.LoggingTests";
    private const string ThirdPartyCategory = "ThirdParty.LoggingTests";
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(20);

    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task UnexpectedExceptionIsLoggedTwiceWithTheTraceIdOfTheRequest()
    {
        var traceId = ActivityTraceId.CreateRandom().ToHexString();
        await using var factory = new HostFactory();
        await using var throwingFactory = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddControllers().AddApplicationPart(typeof(ThrowingController).Assembly)));
        using var client = throwingFactory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/throwing/other-exception?message=planned-failure");
        request.Headers.Add("traceparent", $"00-{traceId}-{ActivitySpanId.CreateRandom().ToHexString()}-01");

        using var response = await client.SendAsync(request, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.InternalServerError, response.StatusCode);
        // The request line is the last event of a request.
        var log = await WaitForRequestLineAsync(factory.LogFolder, "/api/throwing/other-exception");
        var errors = log.Where(entry => entry.Level == "ERR").ToArray();
        Assert.HasCount(2, errors);
        foreach (var error in errors)
        {
            Assert.AreEqual(traceId, error.TraceId);
            Assert.AreEqual(DateTimeOffset.Now.Offset, error.Timestamp.Offset);
            Assert.IsLessThan(TimeSpan.FromMinutes(5), (DateTimeOffset.Now - error.Timestamp).Duration());
            using var properties = JsonDocument.Parse(error.Properties);
            Assert.AreEqual(JsonValueKind.Object, properties.RootElement.ValueKind);
        }

        var handlerError = errors.Single(entry => entry.Category != RequestLineCategory);
        Assert.StartsWith("AiSandBox.", handlerError.Category);
        Assert.Contains("System.InvalidOperationException: planned-failure", handlerError.Exception);
        Assert.Contains($"   at {typeof(ThrowingController).FullName}.", handlerError.Exception);
        var requestLine = errors.Single(entry => entry.Category == RequestLineCategory);
        Assert.Contains("responded 500", requestLine.Message);
    }

    [TestMethod]
    public async Task CommittedLevelsKeepInformationOfOurCodeAndWarningsOfOthers()
    {
        await using var factory = new HostFactory();
        using var client = factory.CreateClient();

        WriteAllLevels(factory.Services);
        using var response = await client.GetAsync("/api/health", TestContext.CancellationToken);

        var log = await WaitForRequestLineAsync(factory.LogFolder, "/api/health");
        AssertLevels(log, OwnCategory, "INF", "WRN");
        AssertLevels(log, FrameworkCategory, "WRN");
        AssertLevels(log, ThirdPartyCategory, "WRN");
        Assert.Contains(
            entry => entry.Category == "Microsoft.Hosting.Lifetime"
                && entry.Level == "INF"
                && entry.Message.StartsWith("Application started", StringComparison.Ordinal),
            log);
    }

    /// <summary>EF Core logs every failed try of an unreachable database; our own message reports the loss once.</summary>
    [TestMethod]
    public async Task ErrorsOfEfCoreAreNotLogged()
    {
        await using var factory = new HostFactory();
        var loggers = factory.Services.GetRequiredService<ILoggerFactory>();

        Assert.IsFalse(loggers.CreateLogger("Microsoft.EntityFrameworkCore.Query").IsEnabled(LogLevel.Error));
        Assert.IsTrue(loggers.CreateLogger(OwnCategory).IsEnabled(LogLevel.Error));
        Assert.IsTrue(loggers.CreateLogger(FrameworkCategory).IsEnabled(LogLevel.Error));
    }

    [TestMethod]
    public async Task DebugOfOurCodeIsInTheFileAndNotOnTheConsole()
    {
        using var console = new ConsoleCapture();
        await using (var factory = new HostFactory())
        await using (var debugFactory = WithSetting(factory, LevelKey, "Debug"))
        {
            using var client = debugFactory.CreateClient();

            WriteAllLevels(debugFactory.Services);

            var log = ReadLog(factory.LogFolder);
            AssertLevels(log, OwnCategory, "DBG", "INF", "WRN");
            AssertLevels(log, FrameworkCategory, "WRN");
            AssertLevels(log, ThirdPartyCategory, "WRN");
        }

        // Read after Host has stopped: nothing writes to the console any more.
        var output = console.GetText();
        Assert.Contains($"Information {OwnCategory}", output);
        Assert.DoesNotContain($"Debug {OwnCategory}", output);
    }

    [TestMethod]
    public async Task LevelChangedInAppSettingsTakesEffectWhileHostRuns()
    {
        var committedSettings = await ReadCommittedSettingsAsync();
        await using var factory = new HostFactory();
        // In the log folder, so that it is deleted with it.
        var contentRoot = Directory.CreateDirectory(Path.Combine(factory.LogFolder, "content")).FullName;
        var settingsPath = Path.Combine(contentRoot, "appsettings.json");
        const string committedLevel = "\"AiSandBox\": \"Information\"";
        Assert.Contains(committedLevel, committedSettings);
        await File.WriteAllTextAsync(settingsPath, committedSettings, TestContext.CancellationToken);
        await using var runningFactory = factory.WithWebHostBuilder(builder => builder.UseContentRoot(contentRoot));
        using var client = runningFactory.CreateClient();
        var loggers = runningFactory.Services.GetRequiredService<ILoggerFactory>();
        var logger = loggers.CreateLogger(OwnCategory);
        var frameworkLogger = loggers.CreateLogger(FrameworkCategory);

        await WritePhaseAsync("before");
        await ChangeSettingsAsync(
            committedSettings.Replace(committedLevel, "\"AiSandBox\": \"Debug\"", StringComparison.Ordinal),
            debugEnabled: true);
        await WritePhaseAsync("during");
        await ChangeSettingsAsync(committedSettings, debugEnabled: false);
        await WritePhaseAsync("after");

        var log = ReadLog(factory.LogFolder);
        string[] expected =
        [
            "INF Information before", "DBG Debug during", "INF Information during", "INF Information after",
        ];
        CollectionAssert.AreEqual(
            expected,
            log.Where(entry => entry.Category == OwnCategory).Select(entry => $"{entry.Level} {entry.Message}").ToArray());
        Assert.DoesNotContain(
            entry => entry.Level == "DBG" && entry.Category.StartsWith("Microsoft.", StringComparison.Ordinal),
            log);

        async Task WritePhaseAsync(string phase)
        {
            Write(logger, LogLevel.Debug, "Debug", phase);
            Write(logger, LogLevel.Information, "Information", phase);
            Write(frameworkLogger, LogLevel.Debug, "Debug", phase);
            // The framework writes its own Debug messages for a request.
            using var response = await client.GetAsync("/api/health", TestContext.CancellationToken);
        }

        async Task ChangeSettingsAsync(string settings, bool debugEnabled)
        {
            await File.WriteAllTextAsync(settingsPath, settings, TestContext.CancellationToken);
            await WaitUntilAsync(
                () => logger.IsEnabled(LogLevel.Debug) == debugEnabled,
                () => $"The level did not change, Debug should be enabled: {debugEnabled}.");
        }
    }

    [TestMethod]
    public async Task HostServesRequestsWhenLogFolderCannotBeCreated()
    {
        using var console = new ConsoleCapture();
        await using (var factory = new HostFactory())
        {
            var file = Path.Combine(factory.LogFolder, "file");
            await File.WriteAllTextAsync(file, "", TestContext.CancellationToken);
            await using var blockedFactory =
                WithSetting(factory, "Serilog:WriteTo:File:Args:path", Path.Combine(file, "logs", "host-.log"));
            using var client = blockedFactory.CreateClient();

            using var response = await client.GetAsync("/api/health", TestContext.CancellationToken);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
            var logger = blockedFactory.Services.GetRequiredService<ILoggerFactory>().CreateLogger(OwnCategory);
            Write(logger, LogLevel.Information, "Information", "without a file");
            // Host really had no log file.
            CollectionAssert.AreEqual(new[] { file }, Directory.GetFileSystemEntries(factory.LogFolder));
        }

        Assert.Contains("Information without a file", console.GetText());
    }

    private static WebApplicationFactory<Program> WithSetting(HostFactory factory, string key, string value) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration(configuration =>
            configuration.AddInMemoryCollection([new(key, value)])));

    private async Task<string> ReadCommittedSettingsAsync()
    {
        await using var factory = new HostFactory();
        var contentRoot = factory.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
        return await File.ReadAllTextAsync(Path.Combine(contentRoot, "appsettings.json"), TestContext.CancellationToken);
    }

    [LoggerMessage("{Kind} {Source}")]
    private static partial void Write(ILogger logger, LogLevel level, string kind, string source);

    private static void WriteAllLevels(IServiceProvider services)
    {
        var loggers = services.GetRequiredService<ILoggerFactory>();
        foreach (var category in new[] { OwnCategory, FrameworkCategory, ThirdPartyCategory })
        {
            var logger = loggers.CreateLogger(category);
            Write(logger, LogLevel.Debug, "Debug", category);
            Write(logger, LogLevel.Information, "Information", category);
            Write(logger, LogLevel.Warning, "Warning", category);
        }
    }

    private static void AssertLevels(IEnumerable<LogEntry> log, string category, params string[] expected) =>
        CollectionAssert.AreEqual(
            expected,
            log.Where(entry => entry.Category == category).Select(entry => entry.Level).ToArray(),
            $"Levels of {category}");

    /// <summary>The request line is written after the client has the response.</summary>
    private async Task<IReadOnlyList<LogEntry>> WaitForRequestLineAsync(string folder, string path)
    {
        IReadOnlyList<LogEntry> log = [];
        await WaitUntilAsync(
            () =>
            {
                log = ReadLog(folder);
                return log.Any(entry => entry.Category == RequestLineCategory
                    && entry.Message.StartsWith($"HTTP GET {path} responded ", StringComparison.Ordinal));
            },
            () => $"No request line of {path} among: {string.Join(Environment.NewLine, log)}");
        return log;
    }

    private async Task WaitUntilAsync(Func<bool> condition, Func<string> describe)
    {
        var elapsed = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.IsLessThan(WaitLimit, elapsed.Elapsed, describe());
            await Task.Delay(PollInterval, TestContext.CancellationToken);
        }
    }

    private static List<LogEntry> ReadLog(string folder)
    {
        var entries = new List<LogEntry>();
        // More than one file only when a test runs over midnight.
        foreach (var path in Directory.GetFiles(folder, "host-*.log").Order(StringComparer.Ordinal))
        {
            // Host still has the file open.
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream);
            while (reader.ReadLine() is { } line)
            {
                var match = EntryPattern().Match(line);
                if (match.Success)
                {
                    entries.Add(new LogEntry(
                        DateTimeOffset.Parse(match.Groups["timestamp"].Value, CultureInfo.InvariantCulture),
                        match.Groups["level"].Value,
                        match.Groups["trace"].Value,
                        match.Groups["category"].Value,
                        match.Groups["message"].Value,
                        match.Groups["properties"].Value,
                        Exception: ""));
                }
                else if (entries.Count > 0)
                {
                    entries[^1] = entries[^1] with { Exception = entries[^1].Exception + line + Environment.NewLine };
                }
            }
        }

        return entries;
    }

    [GeneratedRegex(
        @"^(?<timestamp>\d{4}-\d\d-\d\d \d\d:\d\d:\d\d\.\d{3} [+-]\d\d:\d\d) \[(?<level>[A-Z]{3})\] \[(?<trace>[0-9a-f]*)\] "
        + @"(?<category>\S+) (?<message>.*?) (?<properties>\{.*\})$")]
    private static partial Regex EntryPattern();

    private sealed record LogEntry(
        DateTimeOffset Timestamp,
        string Level,
        string TraceId,
        string Category,
        string Message,
        string Properties,
        string Exception);

    /// <summary>Collects the console output of the process and restores the console on disposal.</summary>
    private sealed class ConsoleCapture : IDisposable
    {
        private readonly TextWriter original = Console.Out;
        private readonly StringWriter text = new();

        public ConsoleCapture() => Console.SetOut(TextWriter.Synchronized(text));

        public string GetText() => text.ToString();

        public void Dispose()
        {
            Console.SetOut(original);
            text.Dispose();
        }
    }
}
