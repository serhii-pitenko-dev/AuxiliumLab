using System.Reflection;
using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Training.Start;
using AngleSharp.Dom;
using Bunit;

namespace AiSandBox.UI.Web.UnitTests.Features.EpisodeForms;

/// <summary>Spec 0021, requirements 33 to 35.</summary>
[TestClass]
public sealed class SettingTextsTests
{
    [TestMethod]
    public void EverySettingHasALabelAndAnExplanation()
    {
        var settings = typeof(SettingTexts).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.FieldType == typeof(SettingText)).Select(field => (field.Name, Text: (SettingText)field.GetValue(null)!))
            .ToArray();

        Assert.IsNotEmpty(settings);
        foreach (var (name, text) in settings)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(text.Label), name);
            Assert.EndsWith(".", text.Explanation, name);
        }
    }

    [TestMethod]
    public void ThresholdNamesTheNumberFromTheOptions() =>
        Assert.Contains("(at most 2,500)", SettingTexts.GetThreshold("Threshold", 2_500).Explanation);

    [TestMethod]
    public void UnknownLearningParameterHasNoExplanation()
    {
        Assert.AreEqual("gamma", SettingTexts.FindLearningParameter("gamma")!.Label);
        Assert.IsNull(SettingTexts.FindLearningParameter("new_parameter"));
    }

    [TestMethod]
    public void UnknownVaryingSettingKeepsItsName()
    {
        Assert.AreEqual("NewSetting", SettingTexts.GetVaryingLabel("NewSetting"));
        Assert.IsNull(SettingTexts.FindVarying("NewSetting"));
    }

    [TestMethod]
    public void NamesOfTheCodeAreWordsAndOthersStayAsTheyAre()
    {
        Assert.AreEqual("Both in turns", NameTexts.GetMode("BothInTurns"));
        Assert.AreEqual("Both in turns (one learns, the other waits)", NameTexts.GetModeInList("BothInTurns"));
        Assert.AreEqual("Go right", NameTexts.GetBrain("GoRight"));
        Assert.AreEqual("My model", NameTexts.GetBrain("My model"));
        Assert.AreEqual("My model", NameTexts.GetBrainInList("My model"));
        foreach (var way in Enum.GetValues<EnemyWay>())
        {
            Assert.AreNotEqual($"{way}", NameTexts.GetWay(way));
            Assert.StartsWith($"{NameTexts.GetWay(way)} (", NameTexts.GetWayInList(way));
        }
    }

    /// <summary>A disabled field gets no focus, so something else has to have it.</summary>
    [TestMethod]
    public async Task LockedFieldCanBeReachedByTheKeyboard()
    {
        await using var context = new UiTestContext();
        context.Api.Options = _ => Task.FromResult(TestData.Options);
        var page = context.RenderPage<StartTrainingPage>();
        Assert.IsEmpty(page.FindAll(".setting-locked"));
        context.Api.StartTraining = (_, _, _) => new TaskCompletionSource<TrainingStartedDto>().Task;

        page.Click("Start");

        page.WaitForAssertion(() => Assert.IsTrue(page.GetInput("Vision radius").IsDisabled()));
        var place = page.Find(".setting-locked[aria-label='Vision radius']");
        Assert.AreEqual("0", place.GetAttribute("tabindex"));
        Assert.AreEqual(SettingTexts.VisionRadius.Explanation, page.GetExplanation(place));
    }
}
