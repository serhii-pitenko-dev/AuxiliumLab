namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <summary>
/// What the user wants to see. It belongs to the page, like <see cref="PlayerPace"/>, so a player that comes later shows the
/// same, except the chosen actor.
/// </summary>
public sealed class PlayerView
{
    /// <summary>The cells that the hero sees are tinted. No effect when it sees the whole map.</summary>
    internal bool IsVisionShown { get; set; } = true;

    /// <summary>The cells that at least one enemy sees are tinted. No effect when the enemies see the whole map.</summary>
    internal bool IsEnemyVisionShown { get; set; } = true;

    /// <summary>The cells that the hero has seen before are grey. No effect when it sees the whole map.</summary>
    internal bool IsExploredShown { get; set; } = true;

    /// <summary>
    /// The actor of the journal, the panel and the highlight on the map. Another episode begins with the hero again.
    /// </summary>
    internal ActorChoice ChosenActor { get; set; } = ActorChoice.Hero;
}
