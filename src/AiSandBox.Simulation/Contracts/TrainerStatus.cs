namespace AiSandBox.Simulation.Contracts;

/// <param name="IsBusy">It works on a training, or still ends the work on one. False when it cannot be reached.</param>
public sealed record TrainerStatus(bool IsReachable, bool IsBusy);
