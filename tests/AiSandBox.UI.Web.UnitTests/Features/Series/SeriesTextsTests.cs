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
            "any outcome, at most 100 recordings, with move probabilities",
            SeriesTexts.GetRecording(new RecordingSettingsDto { Maximum = 100, WithProbabilities = true }));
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

    /// <summary>Spec 0014. The number on a ready map is known, and it has no distance.</summary>
    [TestMethod]
    public void EnemiesAreInWords()
    {
        var series = TestData.CreateSeries(16, SeriesStates.Queued);
        Assert.AreEqual("none", Get(series));
        Assert.AreEqual("Random", SeriesTexts.GetBrains(series));

        series = series with { Enemies = TestData.NoEnemies with { Count = 3 } };
        Assert.AreEqual("3 enemies: distance at least 5, speed 2, vision 5 cells, Chaser", Get(series));
        Assert.AreEqual("Random against 3 x Chaser", SeriesTexts.GetBrains(series));

        series = series with { Enemies = new() { Way = null, Value = null, Count = 1, Distance = null, Speed = 1, VisionRadius = -1, Brain = "Random" } };
        Assert.AreEqual("1 enemy: speed 1, vision whole map, Random", Get(series));

        series = series with { Enemies = TestData.NoEnemies with { Way = "PercentOfCells", Value = 3, Count = 27 } };
        Assert.StartsWith("3% of cells (27 enemies): distance at least 5, ", Get(series));
        Assert.AreEqual("Random against 27 x Chaser", SeriesTexts.GetBrains(series));
        series = series with { Enemies = series.Enemies with { Way = "Per10x10BySide", Value = 0.25m, Count = 1 } };
        Assert.StartsWith("0.25 per 10x10 by side (1 enemy): ", Get(series));

        // A training: every stage has its own number.
        Assert.StartsWith("3 per 10x10 by area: distance", SeriesTexts.GetEnemies(
            TestData.NoEnemies with { Way = "Per10x10ByArea", Value = 3, Count = null }));
        Assert.AreEqual("none", SeriesTexts.GetEnemies(TestData.NoEnemies with { Way = "Per10x10ByArea", Value = 0, Count = null }));

        static string Get(SeriesDto series) => SeriesTexts.GetSettings(series).Single(line => line.Label == "Enemies").Value;
    }

    [TestMethod]
    public void OutcomeCaughtIsInWords()
    {
        Assert.AreEqual("caught", SeriesTexts.GetOutcome("Caught"));
        Assert.AreEqual("caught by enemy 2", SeriesTexts.GetOutcome("Caught", 2));
        Assert.AreEqual(
            "caught, steps of the hero up to 7",
            SeriesTexts.GetRecording(new RecordingSettingsDto { Outcome = "Caught", StepsTo = 7 }, hasEnemies: true));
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
