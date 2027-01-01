using System.Reflection;
using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.UnitTests.Shell;

[TestClass]
public sealed class ErrorTextsTests
{
    [TestMethod]
    public void EveryCodeHasItsOwnText()
    {
        string[] codes =
        [
            .. typeof(ErrorCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(field => field.IsLiteral)
                .Select(field => (string)field.GetRawConstantValue()!),
            ApiException.NoAnswer,
        ];

        string[] texts = [.. codes.Select(ErrorTexts.Get)];

        Assert.IsGreaterThan(10, codes.Length);
        CollectionAssert.AllItemsAreUnique(texts);
        CollectionAssert.DoesNotContain(texts, ErrorTexts.Unknown);
    }

    [TestMethod]
    public void ModelInUseNamesItsUsers()
    {
        var text = ErrorTexts.Get(ErrorCodes.ModelInUse);

        Assert.AreEqual(text, ErrorTexts.Get(new ApiException(ErrorCodes.ModelInUse, 409)));
        Assert.AreEqual(
            $"{text} Used by: series 16; presets Mine, Big; training Next.",
            ErrorTexts.Get(new ApiException(ErrorCodes.ModelInUse, 409)
            {
                SeriesIds = [16], PresetNames = ["Mine", "Big"], TrainingNames = ["Next"],
            }));
    }

    /// <summary>Spec 0022, requirement 13.</summary>
    [TestMethod]
    [DataRow(ErrorCodes.ExperimentInUse)]
    [DataRow(ErrorCodes.ExperimentPartlyDeleted)]
    public void EveryVariantInUseIsNamedWithItsUsers(string code) =>
        Assert.AreEqual(
            $"{ErrorTexts.Get(code)} Exits v1 is used by: series 3, 5; preset Large. Mine is used by: trainings Next, Last.",
            ErrorTexts.Get(new ApiException(code, 409)
            {
                Variants =
                [
                    new VariantInUseDto(12, 1, "Exits v1", [3, 5], ["Large"], []),
                    new VariantInUseDto(14, 3, "Mine", [], [], ["Next", "Last"]),
                ],
            }));

    /// <summary>Spec 0022, requirement 10.</summary>
    [TestMethod]
    [DataRow("Exits", false, "Another experiment has the name Exits already.")]
    [DataRow("Exits v2", true, "A training has the name Exits v2 already.")]
    public void TakenNameOfAnExperimentIsNamed(string name, bool isOfTraining, string expected) =>
        Assert.AreEqual(expected, ErrorTexts.Get(new ApiException(ErrorCodes.ExperimentNameTaken, 409)
        {
            TakenExperimentName = new TakenExperimentName(name, isOfTraining),
        }));

    [TestMethod]
    public void UnknownCodeGetsTheGeneralText() =>
        Assert.AreEqual(ErrorTexts.Unknown, ErrorTexts.Get("SomethingNew"));

    [TestMethod]
    public void EveryCauseOfALiveRunThatIsGoneIsNamed() =>
        Assert.AreEqual(
            "The live run is gone: it was cancelled, replaced, not read for a while, or Host was restarted.",
            ErrorTexts.Get(ErrorCodes.LiveRunNotFound));

    [TestMethod]
    public void OutcomeOfACommandIsSaid()
    {
        Assert.Contains("Nothing changed", ErrorTexts.Get(ErrorCodes.DatabaseNotReady));
        Assert.StartsWith("Could not confirm", ErrorTexts.Get(ErrorCodes.DatabaseLost));
        Assert.StartsWith("Could not confirm", ErrorTexts.Get(ApiException.NoAnswer));
        Assert.StartsWith("Could not confirm", ErrorTexts.UnconfirmedExperimentStart);
    }
}
