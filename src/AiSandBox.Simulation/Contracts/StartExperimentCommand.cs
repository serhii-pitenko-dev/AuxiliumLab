namespace AiSandBox.Simulation.Contracts;

/// <param name="Variants">2 to 10, in their order. They differ only in the values of <paramref name="VaryingSettings"/>.</param>
/// <param name="VaryingSettings">At least one, each once, and each with a meaning in these trainings.</param>
/// <param name="Seed">Of every variant.</param>
/// <param name="Stages">Of every variant. Null: those that <see cref="ProposedStages"/> has for the first one.</param>
/// <param name="Name">
/// Unique among the experiments, ignoring case. The trainings are called <c>Name v1</c>, <c>Name v2</c> and so on. Null: made from
/// the settings that all variants have in common and the id.
/// </param>
/// <param name="RequestKey">
/// As in <see cref="StartTrainingCommand"/>, with the same limits, but the keys of trainings and experiments do not know each other.
/// </param>
public sealed record StartExperimentCommand(
    IReadOnlyList<ExperimentVariant> Variants,
    IReadOnlyList<VaryingSetting> VaryingSettings,
    long Seed,
    IReadOnlyList<TrainingStageSettings>? Stages = null,
    string? Name = null,
    string? RequestKey = null);

/// <param name="Settings">All of them, as in <see cref="StartTrainingCommand"/>.</param>
/// <param name="UseRadiusOfModel">See <see cref="StartTrainingCommand"/>.</param>
public sealed record ExperimentVariant(TrainingSettings Settings, bool UseRadiusOfModel = false);
