using AiSandBox.Simulation.Infrastructure;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.UnitTests;

[TestClass]
public sealed class SeriesConfigurationTests
{
    private readonly WarningCounter warnings = new();

    [TestMethod]
    [DataRow(null, 12, 0)]
    [DataRow("", 12, 0)]
    [DataRow("4", 4, 0)]
    [DataRow("0", 0, 0, DisplayName = "Lifted by the caller, together with the upper limit")]
    [DataRow("many", 12, 1)]
    [DataRow("2.5", 12, 1)]
    [DataRow("99999999999", 12, 1)]
    public void ThreadsAreReadOrDefault(string? value, int expected, int expectedWarnings)
    {
        Assert.AreEqual(expected, With("Series:Threads", value).GetThreads());
        Assert.AreEqual(expectedWarnings, warnings.Count);
    }

    [TestMethod]
    [DataRow(null, 10, 0)]
    [DataRow("3", 3, 0)]
    [DataRow("0", 1, 1)]
    [DataRow("-5", 1, 1)]
    [DataRow("many", 10, 1)]
    public void FailedEpisodesLimitIsReadOrDefault(string? value, int expected, int expectedWarnings)
    {
        Assert.AreEqual(expected, With("Series:FailedEpisodesLimit", value).GetFailedEpisodesLimit());
        Assert.AreEqual(expectedWarnings, warnings.Count);
    }

    [TestMethod]
    public void ChangedValueIsReadByTheNextCall()
    {
        var values = new Dictionary<string, string?> { ["Series:Threads"] = "4" };
        var configuration = new SeriesConfiguration(new TestConfiguration(values), warnings);
        Assert.AreEqual(4, configuration.GetThreads());

        values["Series:Threads"] = "5";

        Assert.AreEqual(5, configuration.GetThreads());
    }

    private SeriesConfiguration With(string key, string? value) =>
        new(new TestConfiguration(new Dictionary<string, string?> { [key] = value }), warnings);

    private sealed class WarningCounter : ILogger<SeriesConfiguration>
    {
        public int Count { get; private set; }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Assert.AreEqual(LogLevel.Warning, logLevel);
            Count++;
        }
    }
}
