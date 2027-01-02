using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Shell;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace AiSandBox.UI.Web.UnitTests.Shell;

[TestClass]
public sealed class MainLayoutTests
{
    [TestMethod]
    public async Task BarIsShownWhileTheServerIsUnavailable()
    {
        await using var context = new UiTestContext();
        var layout = context.RenderPage<NotFoundPage>();
        var availability = context.Services.GetRequiredService<ServerAvailability>();
        Assert.DoesNotContain(ServerAvailability.UnavailableText, layout.Markup);

        await layout.InvokeAsync(() => availability.ReportUnavailable());
        layout.WaitForAssertion(() => Assert.Contains(ServerAvailability.UnavailableText, layout.Markup));

        await layout.InvokeAsync(() => availability.ReportAvailable());
        layout.WaitForAssertion(() => Assert.IsEmpty(layout.FindAll(".unavailable-bar")));
    }

    /// <summary>Spec 0013, requirement 18.</summary>
    [TestMethod]
    public async Task TrainingIsInTheMenuBetweenSeriesAndStatistics()
    {
        await using var context = new UiTestContext();
        var layout = context.RenderPage<NotFoundPage>();
        var menus = layout.FindComponent<TopMenu>().FindComponents<MudMenu>();
        Assert.AreSequenceEqual(["Sandbox", "Series", "Training", "Statistics"], menus.Select(menu => menu.Instance.Label));

        await menus[2].Find("button").ClickAsync();

        layout.WaitForAssertion(() => Assert.AreSequenceEqual(
            [("New training", Routes.StartTraining), ("Trainings", Routes.Trainings), ("Experiments", Routes.Experiments)],
            layout.FindAll(".mud-popover-open a").Select(item => (item.TextContent.Trim(), item.GetAttribute("href")))));
    }

    [TestMethod]
    public async Task OnlyErrorsAndWarningsAreKeptAndOpeningTheBellReadsThem()
    {
        await using var context = new UiTestContext();
        var layout = context.RenderPage<NotFoundPage>();
        var notifications = context.Services.GetRequiredService<Notifications>();

        await layout.InvokeAsync(() =>
        {
            notifications.Success("All is well.");
            notifications.Warning("Take care.");
            notifications.Error(new ApiException(ErrorCodes.RecordingUnreadable, 500, "trace"));
        });

        layout.WaitForAssertion(() => Assert.HasCount(3, layout.FindComponents<NotificationMessage>()));
        CollectionAssert.AreEqual(
            new List<string> { ErrorTexts.Get(ErrorCodes.RecordingUnreadable), "Take care." },
            context.History.Entries.Select(entry => entry.Text).ToList());
        Assert.AreEqual(2, layout.FindComponent<MudBadge>().Instance.Content);

        await layout.Find("[aria-label='Errors and warnings']").ClickAsync();

        Assert.IsTrue(layout.FindComponent<NotificationDrawer>().Instance.Open);
        Assert.AreEqual(0, context.History.Unread);
        Assert.HasCount(2, context.History.Entries);
    }

    [TestMethod]
    public async Task HistoryKeepsTheLastHundredWithoutSuccessesUntilItIsCleared()
    {
        await using var context = new UiTestContext();
        var layout = context.RenderPage<NotFoundPage>();
        var notifications = context.Services.GetRequiredService<Notifications>();
        await layout.InvokeAsync(() =>
        {
            for (var number = 1; number <= 105; number++)
            {
                if (number % 40 == 1)
                {
                    notifications.Success($"Success {number}");
                }

                if (number % 2 == 0)
                {
                    notifications.Warning($"Entry {number}");
                }
                else
                {
                    notifications.Error(new ApiException(ErrorCodes.Unexpected, 500), text: $"Entry {number}");
                }
            }
        });

        Assert.AreSequenceEqual(
            Enumerable.Range(6, 100).Reverse().Select(number => $"Entry {number}"),
            context.History.Entries.Select(entry => entry.Text));
        layout.WaitForAssertion(() => Assert.AreEqual(105, layout.FindComponent<MudBadge>().Instance.Content));
        await layout.Find("[aria-label='Errors and warnings']").ClickAsync();
        layout.WaitForAssertion(() => Assert.IsFalse(layout.FindComponent<MudBadge>().Instance.Visible));
        await layout.InvokeAsync(() => notifications.Warning("One more."));
        layout.WaitForAssertion(() => Assert.AreEqual(1, layout.FindComponent<MudBadge>().Instance.Content));

        var drawer = layout.FindComponent<NotificationDrawer>();
        Assert.HasCount(100, drawer.FindAll(".mud-alert"));
        await drawer.FindAll("button").Single(button => button.TextContent.Trim() == "Clear").ClickAsync();

        Assert.IsEmpty(context.History.Entries);
        layout.WaitForAssertion(() => Assert.Contains("There are none.", drawer.Markup));
        Assert.IsFalse(layout.FindComponent<MudBadge>().Instance.Visible);
    }
}
