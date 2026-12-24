namespace AiSandBox.Simulation.Contracts;

/// <summary>What can wait in the queue. Two with the same place run in the order of these numbers.</summary>
public enum QueueItemKind
{
    Series = 1,
    Training = 2,
}
