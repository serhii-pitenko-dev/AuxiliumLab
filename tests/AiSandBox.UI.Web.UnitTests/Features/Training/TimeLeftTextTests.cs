using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Training.Details;

namespace AiSandBox.UI.Web.UnitTests.Features.Training;

/// <summary>Spec 0021, requirement 9: the time left in words.</summary>
[TestClass]
public sealed class TimeLeftTextTests
{
    [TestMethod]
    [DataRow(0, "less than a minute")]
    [DataRow(59.99, "less than a minute")]
    [DataRow(60, "1 min")]
    [DataRow(89.9, "1 min")]
    [DataRow(90, "2 min")]
    [DataRow(3569, "59 min")]
    [DataRow(3570, "1 h")]
    [DataRow(3600, "1 h")]
    [DataRow(3749, "1 h")]
    [DataRow(3750, "1 h 5 min")]
    [DataRow(86_400, "1 d")]
    [DataRow(97_500, "1 d 3 h 5 min")]
    public void TimesAreRounded(double seconds, string expected) => Assert.AreEqual(expected, TimeLeftText.Round(seconds));

    /// <summary>The waiting stages have 10,000 and 500 episodes.</summary>
    [TestMethod]
    [DataRow("NotKnown", null, null, null, "not known yet", "not known yet", "not known yet", "not known yet")]
    [DataRow("Known", 720.0, 5970.0, 0.5, "about 12 min", "roughly 1 h 25 min", "roughly 4 min", "roughly 1 h 40 min")]
    [DataRow("Known", 30.0, 40.5, 0.001, "less than a minute", "roughly less than a minute", "roughly less than a minute",
        "roughly less than a minute")]
    [DataRow("Finishing", null, 5250.0, 0.5, "finishing", "roughly 1 h 25 min", "roughly 4 min", "roughly 1 h 30 min")]
    [DataRow("Finishing", null, null, null, "finishing", "not known yet", "not known yet", "not known yet")]
    public void EveryStageAndTheTrainingHaveTheirTime(
        string state, double? stage, double? whole, double? perEpisode, string running, string second, string third, string training)
    {
        var shown = Create(
            TrainingStates.Running,
            new TimeLeftDto(state, stage, whole, 34, 3, perEpisode),
            TestData.CreateStage(1, TrainingStageStates.Reached, 10_000, 0.9),
            TestData.CreateStage(2, TrainingStageStates.Running, 100, 0.5),
            TestData.CreateStage(3),
            TestData.CreateStage(4) with { EpisodesToPlay = 500 });

        Assert.AreSequenceEqual(["—", running, second, third], GetStages(shown));
        Assert.AreEqual($"Time left for the whole training: {training}.", TimeLeftText.GetTraining(shown));
    }

    [TestMethod]
    [DataRow("NotKnown", null, "not known yet")]
    [DataRow("Known", 720.0, "about 12 min")]
    [DataRow("Finishing", null, "finishing")]
    public void LastStageHasOnlyOneNumber(string state, double? stage, string expected)
    {
        var shown = Create(
            TrainingStates.Running,
            new TimeLeftDto(state, stage, null, 34, 3, 0.5),
            TestData.CreateStage(1, TrainingStageStates.Running, 100, 0.5));

        Assert.AreSequenceEqual([expected], GetStages(shown));
        Assert.AreEqual($"Time left for the whole training: {expected}.", TimeLeftText.GetTraining(shown));
        Assert.DoesNotContain("rough", TimeLeftText.GetHelp(shown).Explanation);
    }

    [TestMethod]
    [DataRow(TrainingStates.Queued)]
    [DataRow(TrainingStates.Completed)]
    [DataRow(TrainingStates.Failed)]
    public void NothingIsShownWhenTheTrainingIsNotRunning(string state)
    {
        var shown = Create(
            state, null, TestData.CreateStage(1, TrainingStageStates.Running, 100, 0.5), TestData.CreateStage(2));

        Assert.AreSequenceEqual(["—", "—"], GetStages(shown));
        Assert.IsNull(TimeLeftText.GetTraining(shown));
        Assert.AreEqual("Shown only while the training is running.", TimeLeftText.GetHelp(shown).Explanation);
    }

    private static TrainingDto Create(string state, TimeLeftDto? timeLeft, params TrainingStageDto[] stages) =>
        TestData.CreateTraining(1, state, stages) with { TimeLeft = timeLeft };

    private static IEnumerable<string> GetStages(TrainingDto training) =>
        training.Stages.Select(stage => TimeLeftText.GetStage(training, stage));
}
