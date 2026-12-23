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
}
