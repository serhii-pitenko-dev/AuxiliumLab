using Microsoft.AspNetCore.Components;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <summary>
/// A layer of the <see cref="MapView"/>. It is drawn again only when it gets another object to show: the player gives the
/// same one for as long as nothing in it has changed.
/// </summary>
public abstract class MapLayer<TShown> : ComponentBase
    where TShown : class
{
    private (TShown? Shown, MapGeometry? Geometry) drawn;
    private bool hasChanged;

    [Parameter, EditorRequired]
    public TShown Shown { get; set; } = null!;

    [Parameter, EditorRequired]
    public MapGeometry Geometry { get; set; } = null!;

    protected override void OnParametersSet()
    {
        hasChanged = !ReferenceEquals(drawn.Shown, Shown) || !ReferenceEquals(drawn.Geometry, Geometry);
        drawn = (Shown, Geometry);
    }

    protected override bool ShouldRender() => hasChanged;
}
