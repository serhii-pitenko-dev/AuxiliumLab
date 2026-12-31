namespace AiSandBox.Api.Dtos;

/// <summary>How long a running training will still take, at the speed of its latest learnings.</summary>
/// <param name="State">
/// Of the running stage. NotKnown: it has too few learnings or ended episodes. Finishing: it has its episodes, but has not ended
/// yet. Known.
/// </param>
/// <param name="StageSeconds">Of the running stage, not rounded. Only when it is known.</param>
/// <param name="TrainingSeconds">
/// Roughly, with all waiting stages. Null when the speed is not known, and when no stage is waiting.
/// </param>
/// <param name="Episodes">The ended ones that the speed is calculated from. 0 when it is not known.</param>
/// <param name="Learnings">In the same time.</param>
/// <param name="SecondsPerEpisode">The speed itself, not rounded. Null when it is not known.</param>
public sealed record TimeLeftDto(
    string State,
    double? StageSeconds,
    double? TrainingSeconds,
    long Episodes,
    int Learnings,
    double? SecondsPerEpisode);
