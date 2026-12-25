using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Commands.StartTraining;

/// <summary>Finds a repeated start without the lock of the commands.</summary>
internal interface IStartedTrainingReader
{
    /// <summary>The training that was started with this key, null when there is none.</summary>
    /// <exception cref="DatabaseLostException">The database failed.</exception>
    Task<StartedTraining?> FindStartedAsync(string requestKey, CancellationToken cancellationToken);
}
