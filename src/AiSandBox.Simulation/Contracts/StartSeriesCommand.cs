namespace AiSandBox.Simulation.Contracts;

/// <param name="Settings">The same for all episodes.</param>
/// <param name="Seed">The seeds of all episodes are derived from it.</param>
/// <param name="Threads">
/// Episodes at the same time, 1 to <see cref="ProcessorCount"/>. Null: the configured number at the moment when the series
/// starts to run.
/// </param>
/// <param name="Recording">Null: nothing is recorded.</param>
/// <param name="StartFrom">
/// All episodes get the map as it was after this step. Exactly one source of the maps is given: this, <paramref name="Map"/>
/// or <see cref="SeriesSettings.Map"/>.
/// </param>
/// <param name="Map">All episodes get this map.</param>
/// <param name="RequestKey">
/// Tells a repeated start from a new one: as long as a series with this key exists, a start with it creates nothing. The rest
/// of the command is not compared. Null: always a new series. Its length is limited by <see cref="SeriesLimits"/>.
/// </param>
/// <param name="UseRadiusOfModel">
/// With a trained model: no vision radius was asked for, so <see cref="SeriesSettings.VisionRadius"/> is replaced.
/// </param>
/// <param name="UseRadiusOfEnemyModel">The same for the enemies.</param>
public sealed record StartSeriesCommand(
    SeriesSettings Settings,
    long Seed,
    int? Threads,
    RecordingSettings? Recording = null,
    RecordingStep? StartFrom = null,
    WorldState? Map = null,
    string? RequestKey = null,
    bool UseRadiusOfModel = false,
    bool UseRadiusOfEnemyModel = false);
