namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// A recorded episode. The state after a step is the initial state with the changes of all steps up to it.
/// </summary>
/// <param name="VisionRadius">Of the hero in its series, see <see cref="SeriesSettings.VisionRadius"/>.</param>
/// <param name="EnemyVisionRadius">Of the enemies in its series, see <see cref="EnemySettings.VisionRadius"/>.</param>
public sealed record Recording(
    RecordingSummary Summary,
    int VisionRadius,
    int EnemyVisionRadius,
    WorldState InitialState,
    IReadOnlyList<EpisodeStep> Steps);
