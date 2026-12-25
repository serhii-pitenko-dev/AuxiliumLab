namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <summary>
/// What the user wants to see on the map. It belongs to the page, like <see cref="PlayerPace"/>, so a player that comes later
/// shows the same.
/// </summary>
public sealed class PlayerView
{
    /// <summary>The cells that the actor sees are tinted. No effect when it sees the whole map.</summary>
    internal bool IsVisionShown { get; set; } = true;

    /// <summary>The cells that the actor has seen before are grey. No effect when it sees the whole map.</summary>
    internal bool IsExploredShown { get; set; } = true;
}
