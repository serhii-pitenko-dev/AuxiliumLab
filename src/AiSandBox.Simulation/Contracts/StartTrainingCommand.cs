namespace AiSandBox.Simulation.Contracts;

/// <param name="Seed">The seeds of all episodes are derived from it.</param>
/// <param name="Stages">
/// 1 to 10, played in this order. Sizes can be repeated. Null: those that <see cref="ProposedStages"/> has for the default
/// size and the settings.
/// </param>
/// <param name="Name">Unique, ignoring case. Null: made from the main settings and the id.</param>
/// <param name="RequestKey">As in <see cref="StartSeriesCommand"/>. Its length is limited by <see cref="TrainingLimits"/>.</param>
/// <param name="UseRadiusOfModel">
/// The opponent plays with a saved model and no vision radius was asked for it, so its radius in the settings is replaced.
/// </param>
public sealed record StartTrainingCommand(
    TrainingSettings Settings,
    long Seed,
    IReadOnlyList<TrainingStageSettings>? Stages = null,
    string? Name = null,
    string? RequestKey = null,
    bool UseRadiusOfModel = false);
