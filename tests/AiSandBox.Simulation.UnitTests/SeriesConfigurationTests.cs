using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Infrastructure;

namespace AiSandBox.Simulation.UnitTests;

[TestClass]
public sealed class SeriesConfigurationTests
{
    [TestMethod]
    [DataRow(null, 12, false)]
    [DataRow("", 12, false)]
    [DataRow("4", 4, false)]
    [DataRow("0", 0, false, DisplayName = "Lifted by the caller, together with the upper limit")]
    [DataRow("many", 12, true)]
    [DataRow("2.5", 12, true)]
    [DataRow("99999999999", 12, true)]
    public void ThreadsAreReadOrDefault(string? value, int used, bool notANumber) => Assert.AreEqual(
        new SeriesSetting("Series:Threads", used, notANumber ? value : null),
        With("Series:Threads", value).GetThreads());

    [TestMethod]
    [DataRow(null, 10, null, null)]
    [DataRow("3", 3, null, null)]
    [DataRow("0", 1, null, 0)]
    [DataRow("-5", 1, null, -5)]
    [DataRow("many", 10, "many", null)]
    public void FailedEpisodesLimitIsReadOrDefault(string? value, int used, string? notANumber, int? tooLow) =>
        Assert.AreEqual(
            new SeriesSetting("Series:FailedEpisodesLimit", used, notANumber, tooLow),
            With("Series:FailedEpisodesLimit", value).GetFailedEpisodesLimit());

    [TestMethod]
    public void ChangedValueIsReadByTheNextCall()
    {
        var values = new Dictionary<string, string?> { ["Series:Threads"] = "4" };
        var configuration = new SeriesConfiguration(new TestConfiguration(values));
        Assert.AreEqual(4, configuration.GetThreads().Used);

        values["Series:Threads"] = "5";

        Assert.AreEqual(5, configuration.GetThreads().Used);
    }

    private static SeriesConfiguration With(string key, string? value) =>
        new(new TestConfiguration(new Dictionary<string, string?> { [key] = value }));
}
