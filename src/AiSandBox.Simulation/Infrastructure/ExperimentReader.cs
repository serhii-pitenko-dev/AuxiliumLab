using AiSandBox.Simulation.Application.Commands.StartExperiment;
using AiSandBox.Simulation.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AiSandBox.Simulation.Infrastructure;

internal sealed class ExperimentReader(DatabaseReader database) : IStartedExperimentReader
{
    public Task<StartedExperiment?> FindStartedAsync(string requestKey, CancellationToken cancellationToken) =>
        database.ReadAsync(context => SelectStarted(context, requestKey).FirstOrDefaultAsync(cancellationToken));

    /// <summary>
    /// One row for each training that is left, all equal. An experiment always has one, and one statement sees both at the same
    /// moment.
    /// </summary>
    internal static IQueryable<StartedExperiment> SelectStarted(SimulationDbContext context, string requestKey) =>
        from experiment in context.Experiments
        join training in context.Trainings on experiment.Id equals training.ExperimentId
        where experiment.RequestKey == requestKey
        orderby training.Id
        select new StartedExperiment(experiment.Id, experiment.Name, training.Seed, false);
}
