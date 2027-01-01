using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application;

/// <summary>A training of an experiment at one moment.</summary>
internal sealed record VariantState(long TrainingId, TrainingState State);
