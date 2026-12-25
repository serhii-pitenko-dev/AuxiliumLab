namespace AiSandBox.Simulation.Contracts;

/// <param name="Seed">The seeds of all episodes are derived from it.</param>
/// <param name="Stages">
/// Exactly one for every side from 10 up to <see cref="TrainingSettings.LargestMap"/>, in this order. Null: the defaults.
/// </param>
/// <param name="Name">Unique, ignoring case. Null: made from the main settings and the id.</param>
/// <param name="RequestKey">As in <see cref="StartSeriesCommand"/>. Its length is limited by <see cref="TrainingLimits"/>.</param>
public sealed record StartTrainingCommand(
    TrainingSettings Settings,
    long Seed,
    IReadOnlyList<TrainingStageSettings>? Stages = null,
    string? Name = null,
    string? RequestKey = null);
