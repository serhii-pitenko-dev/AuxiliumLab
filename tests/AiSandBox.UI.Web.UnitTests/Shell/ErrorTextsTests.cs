using System.Reflection;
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
    }
}
