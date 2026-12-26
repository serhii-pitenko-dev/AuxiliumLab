using System.Globalization;
using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Series.Start;

namespace AiSandBox.UI.Web.UnitTests.Features.Series.Start;

[TestClass]
public sealed class RecordingFieldsTests
{
    private readonly RecordingFields fields = new(TestData.Options.Recording) { IsOn = true };

    [TestMethod]
    public void NothingIsRecordedByDefault() => Assert.IsNull(new RecordingFields(TestData.Options.Recording).ToDto());

    /// <summary>The API refuses a path condition together with a lost episode.</summary>
    [TestMethod]
    [DataRow(EpisodeOutcomes.TurnLimitReached)]
    [DataRow(EpisodeOutcomes.Caught)]
    public void PathIsNotSentWithALostEpisode(string outcome)
    {
        fields.PathFrom = 1.5m;
        fields.PathTo = 0;
        fields.StepsTo = 9;
        fields.Outcome = EpisodeOutcomes.ExitReached;
        Assert.AreEqual(1.5m, fields.ToDto()!.PathFrom);
        Assert.IsNotNull(fields.GetPathToError(fields.PathTo));

        fields.Outcome = outcome;

        Assert.AreEqual(
            new RecordingSettingsDto { Outcome = outcome, StepsTo = 9, Maximum = 100 },
            fields.ToDto());
        Assert.IsNull(fields.GetPathFromError(fields.PathFrom));
        Assert.IsNull(fields.GetPathToError(fields.PathTo));
    }

    [TestMethod]
    [DataRow("", null)]
    [DataRow("1", null)]
    [DataRow("1.25", null)]
    [DataRow("2.50", null)]
    [DataRow("1.234", "Must have at most 2 decimals.")]
    [DataRow("0.99", "Must be 1 to 1,000.")]
    [DataRow("1000.01", "Must be 1 to 1,000.")]
    [DataRow("2.51", "Must not be greater than the other end.")]
    public void PathHasLimitsDecimalsAndAnOrder(string from, string? expected)
    {
        fields.PathTo = 2.5m;
        decimal? value = from is "" ? null : decimal.Parse(from, CultureInfo.InvariantCulture);

        Assert.AreEqual(expected, fields.GetPathFromError(value));
    }
}
