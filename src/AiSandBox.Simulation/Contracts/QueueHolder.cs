namespace AiSandBox.Simulation.Contracts;

/// <summary>What the queue waits for: the one that runs, or an interrupted series that waits for the user.</summary>
/// <param name="Name">Of a training. Null for a series, which has none.</param>
public sealed record QueueHolder(QueueItemKind Kind, long Id, string? Name, QueueHolderState State);
