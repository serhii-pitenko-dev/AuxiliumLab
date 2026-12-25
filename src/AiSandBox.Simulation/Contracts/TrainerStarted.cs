namespace AiSandBox.Simulation.Contracts;

/// <param name="LearningParameters">Those really used, by the names of the library. Without the size of the rollouts.</param>
/// <param name="Versions">Of Python and the libraries, by the names of their packages.</param>
public sealed record TrainerStarted(
    IReadOnlyDictionary<string, string> LearningParameters,
    IReadOnlyDictionary<string, string> Versions);
