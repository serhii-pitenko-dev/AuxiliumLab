using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Commands.StartExperiment;

/// <summary>Finds a repeated start without the lock of the commands.</summary>
internal interface IStartedExperimentReader
{
    /// <summary>As <see cref="ISeriesUnitOfWork.FindStartedExperimentAsync"/>.</summary>
    /// <exception cref="DatabaseLostException">The database failed.</exception>
    Task<StartedExperiment?> FindStartedAsync(string requestKey, CancellationToken cancellationToken);
}
