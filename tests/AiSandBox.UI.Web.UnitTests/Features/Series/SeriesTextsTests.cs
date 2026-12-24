using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Series;
using AiSandBox.UI.Web.Features.Series.Executions;

namespace AiSandBox.UI.Web.UnitTests.Features.Series;

[TestClass]
public sealed class SeriesTextsTests
{
    [TestMethod]
    public void RecordingNamesOnlyTheGivenConditions()
    {
        Assert.AreEqual("No recording", SeriesTexts.GetRecording(null));
        Assert.AreEqual(
            "any outcome, at most 100 recordings", SeriesTexts.GetRecording(new RecordingSettingsDto { Maximum = 100 }));
        Assert.AreEqual(
            "exit reached, steps 5 to 1,000, path compared with the shortest from 1.25, at most 1,000 recordings",
            SeriesTexts.GetRecording(new RecordingSettingsDto
            {
                Outcome = "ExitReached",
                StepsFrom = 5,
                StepsTo = 1000,
                PathFrom = 1.25m,
                Maximum = 1000,
            }));
        Assert.AreEqual(
            "turn limit reached, steps up to 7",
            SeriesTexts.GetRecording(new RecordingSettingsDto { Outcome = "TurnLimitReached", StepsTo = 7 }));
    }

    [TestMethod]
    [DataRow(-1, "whole map")]
    [DataRow(0, "own cell only")]
    [DataRow(1, "1 cell")]
    [DataRow(5, "5 cells")]
    [DataRow(100, "100 cells")]
    public void VisionRadiusIsInWords(int radius, string expected)
    {
        var lines = SeriesTexts.GetSettings(TestData.CreateSeries(16, SeriesStates.Queued) with { VisionRadius = radius });

        Assert.AreEqual(expected, lines.Single(line => line.Label == "Vision radius").Value);
    }

    [TestMethod]
    public void MapSourceNamesTheStepOfARecording() =>
        Assert.AreEqual(
            "Series 5, episode 3, step 12 of its recording",
            SeriesTexts.GetMapSource(new MapSourceDto(MapSourceDto.Recording, 5, 3, 12)));

    [TestMethod]
    public void CardOfAFailedSeriesHasItsReasonAndLastError()
    {
        var series = TestData.CreateSeries(16, SeriesStates.Failed) with
        {
            BlockSharePercent = null,
            Ended = TestData.Now,
            FailureReason = "FailedEpisodesLimitReached",
            LastErrorCode = "InvalidDecision",
        };

        var lines = SeriesCardLines.Get(series, TimeZoneInfo.Utc).ToDictionary(line => line.Label, line => line.Value);

        Assert.AreEqual("—", lines["Block share"]);
        Assert.AreEqual("as in appsettings.json", lines["Threads"]);
        Assert.AreEqual("—", lines["First started"]);
        Assert.AreEqual("Dec 23, 2026 12:00:00", lines["Ended"]);
        Assert.AreEqual("Too many episodes failed.", lines["Failure reason"]);
        Assert.AreEqual("The brain gave a decision that is not valid. (InvalidDecision)", lines["Last error"]);
    }
}
