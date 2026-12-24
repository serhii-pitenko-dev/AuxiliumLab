namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// A recorded episode. The state after a step is the initial state with the changes of all steps up to it.
/// </summary>
/// <param name="VisionRadius">Of its series, see <see cref="SeriesSettings.VisionRadius"/>.</param>
public sealed record Recording(
    RecordingSummary Summary,
    int VisionRadius,
    WorldState InitialState,
    IReadOnlyList<EpisodeStep> Steps);
