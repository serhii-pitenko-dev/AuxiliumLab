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

    [TestMethod]
    [DataRow("NotKnown", null, null, "Time left: this stage not known yet, the whole training not known yet.", "Time left: not known yet.")]
    [DataRow("Known", 720.0, 5100.0, "Time left: this stage about 12 min, the whole training roughly 1 h 25 min.", "Time left: about 12 min.")]
    [DataRow("Known", 30.0, 40.0, "Time left: this stage less than a minute, the whole training roughly less than a minute.",
        "Time left: less than a minute.")]
    [DataRow("Finishing", null, 240.0, "Time left: this stage finishing, the whole training roughly 4 min.", "Time left: finishing.")]
    [DataRow("Finishing", null, null, "Time left: this stage finishing, the whole training not known yet.", "Time left: finishing.")]
    public void LastStageHasOnlyOneNumber(string state, double? stage, double? whole, string withWaiting, string last)
    {
        var running = TestData.CreateStage(1, TrainingStageStates.Running, 100, 0.5);

        Assert.AreEqual(withWaiting, GetText(whole, running, TestData.CreateStage(2)));
        Assert.AreEqual(last, GetText(null, running));

        string? GetText(double? training, params TrainingStageDto[] stages) => TimeLeftText.Create(
            TestData.CreateTraining(1, TrainingStates.Running, stages) with
            {
                TimeLeft = new TimeLeftDto(state, stage, training, 34, 3),
            })?.Text;
    }

    [TestMethod]
    public void NothingIsShownWhenTheTrainingIsNotRunning() => Assert.IsNull(TimeLeftText.Create(
        TestData.CreateTraining(1, TrainingStates.Failed, TestData.CreateStage(1, TrainingStageStates.Running, 100, 0.5))));
}
