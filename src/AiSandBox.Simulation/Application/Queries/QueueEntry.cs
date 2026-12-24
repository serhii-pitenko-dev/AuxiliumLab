using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries;

/// <summary>A series or training that runs, is interrupted or waits.</summary>
/// <param name="Name">Null for a series.</param>
/// <param name="Position">In the one sequence of both.</param>
/// <param name="Holds">Null when it waits.</param>
internal sealed record QueueEntry(QueueItemKind Kind, long Id, string? Name, long Position, QueueHolderState? Holds);
