namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <summary>
/// How fast episodes are played. It belongs to the page: a player that comes later, also after a time without one, goes on with
/// what the user has chosen. It gets only valid values.
/// </summary>
public sealed class PlayerPace
{
    /// <summary>
    /// The user has set a value, also when it is the same as before. Gets the name of the property. Whoever listens has to stop
    /// when it goes: the pace lives longer.
    /// </summary>
    internal event Action<string>? Changed;

    /// <summary>1 to 50.</summary>
    internal int StepsPerSecond
    {
        get;
        set
        {
            field = value;
            Changed?.Invoke(nameof(StepsPerSecond));
        }
    } = 5;

    /// <summary>0 to 10 seconds, with 1 decimal in the field.</summary>
    internal decimal PauseBetweenTurns
    {
        get;
        set
        {
            field = value;
            Changed?.Invoke(nameof(PauseBetweenTurns));
        }
    } = 0.0m;

    /// <summary>As fast as possible. The other two are kept meanwhile.</summary>
    internal bool IsFastest
    {
        get;
        set
        {
            field = value;
            Changed?.Invoke(nameof(IsFastest));
        }
    }

    internal void ApplyTo(EpisodePlayer player)
    {
        player.StepsPerSecond = IsFastest ? null : StepsPerSecond;
        player.PauseBetweenTurns = TimeSpan.FromSeconds((double)PauseBetweenTurns);
    }
}
