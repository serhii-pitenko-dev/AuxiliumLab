namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <summary>
/// How fast episodes are played. It belongs to the page: a player that comes later, also after a time without one, goes on with
/// what the user has chosen.
/// </summary>
public sealed class PlayerPace
{
    /// <summary>1 to 50.</summary>
    internal int StepsPerSecond { get; set; } = 5;

    /// <summary>0 to 10 seconds, with 1 decimal in the field.</summary>
    internal decimal PauseBetweenTurns { get; set; } = 0.0m;

    /// <summary>As fast as possible. The other two are kept meanwhile.</summary>
    internal bool IsFastest { get; set; }

    internal void ApplyTo(EpisodePlayer player)
    {
        player.StepsPerSecond = IsFastest ? null : StepsPerSecond;
        player.PauseBetweenTurns = TimeSpan.FromSeconds((double)PauseBetweenTurns);
    }
}
