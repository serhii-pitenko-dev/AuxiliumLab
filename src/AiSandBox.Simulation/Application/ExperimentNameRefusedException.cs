namespace AiSandBox.Simulation.Application;

/// <summary>
/// The save of a new experiment was refused, because another one was saved with its name after the start had looked. Nothing was
/// saved. Not a loss of the database, and it never leaves the start, which looks again.
/// </summary>
internal sealed class ExperimentNameRefusedException() : Exception("There is already an experiment with this name.");
