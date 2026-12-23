using Microsoft.AspNetCore.Components;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <summary>
/// A part of the <see cref="EpisodePlayerView"/>. The player can change 50 times in a second and more, so every part listens to
/// it by itself and is drawn again only when what it shows has changed.
/// </summary>
public abstract class PlayerPart : ComponentBase, IDisposable
{
    private EpisodePlayer? followed;
    private object? shown;

    [Parameter, EditorRequired]
    public EpisodePlayer Player { get; set; } = null!;

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing && followed is not null)
        {
            followed.Changed -= OnChanged;
        }
    }

    /// <summary>Everything of the player that the part shows, as one value that can be compared.</summary>
    protected abstract object GetShown();

    /// <summary>After what the part shows has changed.</summary>
    protected virtual Task OnShownChangedAsync() => Task.CompletedTask;

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(followed, Player))
        {
            return;
        }

        if (followed is not null)
        {
            followed.Changed -= OnChanged;
        }

        followed = Player;
        followed.Changed += OnChanged;
        shown = GetShown();
    }

    private void OnChanged() => _ = InvokeAsync(async () =>
    {
        var now = GetShown();
        if (now.Equals(shown))
        {
            return;
        }

        shown = now;
        StateHasChanged();
        try
        {
            await OnShownChangedAsync();
        }
        catch (Exception exception)
        {
            await DispatchExceptionAsync(exception);
        }
    });
}
