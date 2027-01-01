using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.ListExperiments;

internal interface IListExperimentsReader
{
    /// <summary>By creation, then id, both descending. Everything is from the same moment.</summary>
    /// <exception cref="DatabaseLostException">The database failed.</exception>
    Task<ExperimentList> ListAsync(int skip, int take, CancellationToken cancellationToken);
}
