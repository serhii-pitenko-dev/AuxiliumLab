using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.UI.Web.UnitTests.Features.Statistics.Charts;

/// <summary>Spec 0022, requirement 20: several trainings from the address, and the number of a variant.</summary>
[TestClass]
public sealed class ChartsOfExperimentTests : ChartsPageTestBase
{
    private static readonly string[] Sides = ["hero", "enemies"];

    /// <summary>AC-23: a renamed variant has its saved number, also after a reload, which is a new visit of the same address.</summary>
    [TestMethod]
    public async Task VariantsAreShownInTheirOrderWithTheirSavedNumber()
    {
        AddVariant(21, 10, "Trial v2");
        AddVariant(12, 2, "Exits v2");
        AddTraining(5, TrainingStates.Completed, ChartData.Point(1, 5));
        for (var visit = 0; visit < 2; visit++)
        {
            await using var context = CreateContext();
            var page = Open(context, "?training=21&training=5&training=12");

            page.WaitForAssertion(() => Assert.HasCount(3, GetPaths(page)));
            string[] expected =
                ["Trial v2, variant 10, id 21, hero", "PPO 30x30 b20 r5 #5, id 5, hero", "Exits v2, variant 2, id 12, hero"];
            Assert.AreSequenceEqual(expected, GetTexts(page, ".chart-item"));

            // The three points lie on each other.
            await MoveAsync(page, 780, 156);
            page.WaitForAssertion(() => Assert.AreSequenceEqual(expected, GetTexts(page, ".chart-tooltip-name")));
        }
    }

    [TestMethod]
    public async Task TenVariantsWithBothSidesAreShownAndNoEleventh()
    {
        for (var variant = 1; variant <= 11; variant++)
        {
            AddVariant(100 + variant, variant, $"Exits v{variant}");
            Trainings[100 + variant] = Trainings[100 + variant] with
            {
                Sides = [ChartData.LearningSide(ActorSides.Hero), ChartData.LearningSide(ActorSides.Enemy)],
            };
        }

        await using var context = CreateContext();
        var page = Open(context, $"?{string.Join('&', Trainings.Keys.Select(id => $"training={id}"))}");

        page.WaitForAssertion(() => Assert.HasCount(20, page.FindAll(".chart-item")));
        Assert.Contains("10 of at most 10 trainings", page.Markup);
        Assert.AreSequenceEqual(
            Enumerable.Range(1, 10).SelectMany(variant => Sides.Select(
                side => $"Exits v{variant}, variant {variant}, id {100 + variant}, {side}")),
            GetTexts(page, ".chart-item"));
        Assert.DoesNotContain("training 111", context.Api.Calls);
    }

    [TestMethod]
    public async Task OneThatIsDeletedGivesOneMessageAndTheOthersAreThere()
    {
        AddVariant(11, 1, "Exits v1");
        AddVariant(13, 3, "Exits v3");
        await using var context = CreateContext();

        var page = Open(context, "?training=11&training=12&training=13");

        page.WaitForAssertion(() => Assert.HasCount(2, GetPaths(page)));
        Assert.AreEqual("Training 12 no longer exists. It is taken out of the charts.", context.History.Entries.Single().Text);
        await context.AdvanceAsync(page, 30);
        Assert.HasCount(1, context.History.Entries);
    }

    /// <summary>The same trainings in another order are another visit.</summary>
    [TestMethod]
    public async Task OtherAddressDropsWhatWasShown()
    {
        AddVariant(11, 1, "Exits v1");
        AddVariant(12, 2, "Exits v2");
        await using var context = CreateContext();
        var page = Open(context, "?training=11");
        page.WaitForAssertion(() => Assert.HasCount(1, GetPaths(page)));

        await page.InvokeAsync(
            () => context.Services.GetRequiredService<NavigationManager>().NavigateTo("/charts?training=12&training=11"));

        page.WaitForAssertion(() => Assert.AreSequenceEqual(
            ["Exits v2, variant 2, id 12, hero", "Exits v1, variant 1, id 11, hero"], GetTexts(page, ".chart-item")));
    }

    private void AddVariant(long id, int variant, string name)
    {
        AddTraining(id, TrainingStates.Completed, ChartData.Point(1, 5));
        Trainings[id] = Trainings[id] with { Name = name, Experiment = new TrainingExperimentDto(7, "Exits", variant) };
    }
}
