namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// How long a running training will still take, at the speed of its latest learnings. Not saved: after a restart of Host it is not
/// known.
/// </summary>
/// <param name="State">Of the running stage.</param>
/// <param name="StageSeconds">Of the running stage, not rounded. Only when it is known.</param>
/// <param name="TrainingSeconds">
/// The same with all waiting stages, as if their episodes were as long as those of now. Null when the speed is not known, and when
/// no stage is waiting.
/// </param>
/// <param name="Episodes">The ended ones that the speed is calculated from. 0 when it is not known.</param>
/// <param name="Learnings">In the same time.</param>
/// <param name="SecondsPerEpisode">The speed itself, for the waiting stages one by one. Null when it is not known.</param>
public sealed record TimeLeft(
    TimeLeftState State,
    double? StageSeconds,
    double? TrainingSeconds,
    long Episodes,
    int Learnings,
    double? SecondsPerEpisode)
{
    public static TimeLeft NotKnown { get; } = new(TimeLeftState.NotKnown, null, null, 0, 0, null);
}

public enum TimeLeftState
{
    /// <summary>The stage has too few learnings or ended episodes.</summary>
    NotKnown,

    /// <summary>The stage has its episodes, but has not ended yet.</summary>
    Finishing,

    Known,
}
