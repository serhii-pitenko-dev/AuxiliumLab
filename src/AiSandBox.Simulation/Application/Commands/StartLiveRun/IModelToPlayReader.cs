using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.Application.Commands.StartLiveRun;

/// <summary>Reads a model without the lock of the commands: a live run has nothing to do with the queue.</summary>
internal interface IModelToPlayReader
{
    /// <summary>Null when there is no such model that can be chosen. Everything is from the same moment.</summary>
    /// <exception cref="DatabaseLostException">The database failed.</exception>
    Task<ModelToPlay?> FindModelToPlayAsync(long id, CancellationToken cancellationToken);
}

/// <param name="Saved">Null when the training should have it, but it is missing.</param>
internal sealed record ModelToPlay(string Name, int VisionRadius, SavedModel? Saved);
