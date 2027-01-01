using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Sandbox.Run;
using AiSandBox.UI.Web.Shell;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace AiSandBox.UI.Web.UnitTests.Features.EpisodeForms;

/// <summary>The list of the presets with a button to delete each (spec 0021, requirement 8 and AC-10).</summary>
[TestClass]
public sealed class PresetFieldTests
{
    private readonly List<PresetDto> presets =
    [
        TestData.DefaultPreset,
        TestData.DefaultPreset with { Id = 2, Name = "Large", Width = 30 },
        TestData.DefaultPreset with { Id = 3, Name = "Wide", Width = 40 },
    ];

    [TestMethod]
    [DataRow("Enter")]
    [DataRow(" ")]
    [DataRow("ArrowDown")]
    public async Task ListIsOpenedAndClosedWithTheKeyboard(string key)
    {
        await using var context = CreateContext();
        var page = context.RenderPage<RunPage>();
        Assert.IsEmpty(page.FindAll(".preset-lines"));

        await page.GetInput("Preset").KeyDownAsync(new KeyboardEventArgs { Key = key });
        page.WaitForAssertion(() => Assert.HasCount(3, page.FindAll(".preset-lines li")));
        Assert.AreEqual("true", page.GetInput("Preset").GetAttribute("aria-expanded"));

        await page.Find(".preset-lines button").KeyDownAsync(new KeyboardEventArgs { Key = "Escape" });
        page.WaitForAssertion(() => Assert.IsEmpty(page.FindAll(".preset-lines")));
    }

    [TestMethod]
    public async Task NameChoosesThePresetAndClosesTheList()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<RunPage>();

        page.OpenPresets(page);
        page.Click("Large");

        page.WaitForAssertion(() => Assert.IsEmpty(page.FindAll(".preset-lines")));
        Assert.AreEqual(("Large", "30"), (page.GetValue("Preset"), page.GetValue("Width")));
    }

    [TestMethod]
    [DataRow("yes", "Wide")]
    [DataRow("no", "Delete preset Large")]
    [DataRow("refused", "Delete preset Large")]
    public async Task PresetThatIsNotChosenIsDeletedAndTheFocusIsInTheList(string answer, string focused)
    {
        await using var context = CreateContext();
        context.Api.DeletePreset = _ =>
        {
            if (answer == "refused")
            {
                throw new ApiException(ErrorCodes.Unexpected, 500);
            }

            presets.RemoveAt(1);
            return Task.CompletedTask;
        };
        var page = context.RenderPage<RunPage>();
        page.OpenPresets(page);
        // Read now: bUnit writes it only the first time that an element is drawn.
        var target = page.GetButton(focused).GetAttribute("blazor:elementreference");
        Assert.IsFalse(string.IsNullOrEmpty(target));

        page.Click("Delete preset Large");
        page.WaitForElement(".mud-dialog");
        Assert.IsFalse(context.Api.Calls.Contains("delete preset 2"));
        page.ClickDialog(answer == "no" ? "Back" : "Delete preset");

        page.WaitForAssertion(() => Assert.IsEmpty(page.FindAll(".mud-dialog")));
        page.WaitForAssertion(() => Assert.HasCount(answer == "yes" ? 2 : 3, page.FindAll(".preset-lines li")));
        Assert.AreEqual(answer != "no", context.Api.Calls.Contains("delete preset 2"));
        Assert.AreEqual(("Default", "10"), (page.GetValue("Preset"), page.GetValue("Width")));
        Assert.AreEqual(target, ((ElementReference)context.JSInterop.Invocations
            .Last(call => call.Identifier.EndsWith("domWrapper.focus", StringComparison.Ordinal)).Arguments[0]!).Id);
    }

    [TestMethod]
    public async Task LastPresetCannotBeDeleted()
    {
        presets.RemoveRange(1, 2);
        await using var context = CreateContext();
        var page = context.RenderPage<RunPage>();

        page.OpenPresets(page);

        Assert.IsTrue(page.GetButton("Delete preset Default").HasAttribute("disabled"));
    }

    private UiTestContext CreateContext()
    {
        var context = new UiTestContext();
        context.Api.Options = _ => Task.FromResult(TestData.Options);
        context.Api.Presets = _ => Task.FromResult<IReadOnlyList<PresetDto>>([.. presets]);
        return context;
    }
}
