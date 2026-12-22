namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// A recorded episode. The state after a step is the initial state with the changes of all steps up to it.
/// </summary>
public sealed record Recording(
    RecordingSummary Summary,
    WorldState InitialState,
    IReadOnlyList<EpisodeStep> Steps);
