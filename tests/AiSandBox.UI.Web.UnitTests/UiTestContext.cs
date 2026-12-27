using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Shell;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;

namespace AiSandBox.UI.Web.UnitTests;

/// <summary>
/// The UI with a fake API and a fake clock. Dispose it with <c>await using</c>: services of MudBlazor can only be disposed
/// asynchronously.
/// </summary>
internal sealed class UiTestContext : BunitContext
{
    /// <summary>The brains in an open list.</summary>
    public const string RandomInList = "Random (every step by chance)";

    /// <inheritdoc cref="RandomInList"/>
    public const string GoRightInList = "Go right (looks for the exit on the right)";

    /// <inheritdoc cref="RandomInList"/>
    public const string ChaserInList = "Chaser (goes to the hero when it sees it)";

    public UiTestContext()
    {
        Services.AddSingleton<TimeProvider>(Clock);
        Services.AddSingleton<IApiClient>(Api);
        Services.AddUi();
        // The scripts of MudBlazor are not there.
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    public FakeTimeProvider Clock { get; } = new(TestData.Now);

    public FakeApi Api { get; } = new();

    public NotificationHistory History => Services.GetRequiredService<NotificationHistory>();

    /// <summary>The page in the layout, which has the providers of dialogs, popovers and messages.</summary>
    /// <param name="values">The parameters from the address of the page.</param>
    public IRenderedComponent<MainLayout> RenderPage<TPage>(params (string Name, object Value)[] values)
        where TPage : IComponent =>
        Render<MainLayout>(parameters => parameters.Add(
            layout => layout.Body,
            builder =>
            {
                builder.OpenComponent<TPage>(0);
                foreach (var (name, value) in values)
                {
                    builder.AddComponentParameter(1, name, value);
                }

                builder.CloseComponent();
            }));

    /// <summary>Opens the list of the field <i>Brain</i>, clicks one and returns the texts of all that were in the list.</summary>
    /// <param name="part">The part of the page with the field.</param>
    /// <param name="brain">The one to choose: the name in the code, or that of a model.</param>
    /// <param name="label">Of the field.</param>
    public static string[] ChooseBrain<T>(
        IRenderedComponent<MainLayout> page, IRenderedComponent<T> part, string brain, string label = "Brain")
        where T : class, IComponent
    {
        part.FindComponents<MudSelect<BrainChoice>>().Single(select => select.FindAll($"input[aria-label='{label}']").Count == 1)
            .Find("div.mud-input-control").MouseDown();
        var items = page.WaitForElements(".mud-popover-open .mud-list-item");
        var texts = items.Select(item => item.TextContent.Trim()).ToArray();
        items.Single(item => item.TextContent.Trim() == NameTexts.GetBrainInList(brain)).Click();
        return texts;
    }
}
