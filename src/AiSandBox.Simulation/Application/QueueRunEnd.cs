namespace AiSandBox.Simulation.Application;

/// <summary>How a run ended.</summary>
/// <param name="IsStillRunning">In the database: after a cancel or a shutdown the run does not save its end.</param>
internal record QueueRunEnd(bool IsStillRunning);
