using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Shell;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.UI.Web.UnitTests;

/// <summary>
/// The UI with a fake API and a fake clock. Dispose it with <c>await using</c>: services of MudBlazor can only be disposed
/// asynchronously.
/// </summary>
internal sealed class UiTestContext : BunitContext
{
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
    public IRenderedComponent<MainLayout> RenderPage<TPage>()
        where TPage : IComponent =>
        Render<MainLayout>(parameters => parameters.Add(
            layout => layout.Body,
            builder =>
            {
                builder.OpenComponent<TPage>(0);
                builder.CloseComponent();
            }));
}
