using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.ListExperiments;

internal sealed class ListExperimentsHandler(IListExperimentsReader reader, SeriesDatabase database) : IListExperiments
{
    public Task<ExperimentList> ExecuteAsync(int skip, int take, CancellationToken cancellationToken) =>
        database.ReadAsync(token => reader.ListAsync(skip, take, token), cancellationToken);
}
