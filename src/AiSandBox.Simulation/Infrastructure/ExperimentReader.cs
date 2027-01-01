using AiSandBox.Simulation.Application.Commands.StartExperiment;
using AiSandBox.Simulation.Application.Queries.GetExperiment;
using AiSandBox.Simulation.Application.Queries.ListExperiments;
using AiSandBox.Simulation.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AiSandBox.Simulation.Infrastructure;

internal sealed class ExperimentReader(DatabaseReader database)
    : IStartedExperimentReader, IGetExperimentReader, IListExperimentsReader
{
    public Task<StartedExperiment?> FindStartedAsync(string requestKey, CancellationToken cancellationToken) =>
        database.ReadAsync(context => SelectStarted(context, requestKey).FirstOrDefaultAsync(cancellationToken));

    public Task<SavedExperiment?> FindAsync(long id, CancellationToken cancellationToken) =>
        database.ReadSnapshotAsync(
            async context => await context.Experiments.SingleOrDefaultAsync(item => item.Id == id, cancellationToken)
                is { } experiment
                ? new SavedExperiment(
                    experiment.Id,
                    experiment.Name,
                    experiment.VariantCount,
                    experiment.VaryingSettings,
                    experiment.Created,
                    await TrainingReader.ReadAsync(
                        context,
                        context.Trainings.Where(training => training.ExperimentId == id).OrderBy(training => training.Variant),
                        cancellationToken))
                : null,
            cancellationToken);

    public Task<ExperimentList> ListAsync(int skip, int take, CancellationToken cancellationToken) =>
        database.ReadSnapshotAsync(
            async context =>
            {
                var page = await context.Experiments
                    .OrderByDescending(experiment => experiment.Created)
                    .ThenByDescending(experiment => experiment.Id)
                    .Skip(skip)
                    .Take(take)
                    .Select(experiment => new
                    {
                        Experiment = experiment,
                        Queued = context.Trainings.Count(
                            training => training.ExperimentId == experiment.Id && training.State == TrainingState.Queued),
                        Running = context.Trainings.Count(
                            training => training.ExperimentId == experiment.Id && training.State == TrainingState.Running),
                        Completed = context.Trainings.Count(
                            training => training.ExperimentId == experiment.Id && training.State == TrainingState.Completed),
                        Failed = context.Trainings.Count(
                            training => training.ExperimentId == experiment.Id && training.State == TrainingState.Failed),
                    })
                    .ToListAsync(cancellationToken);
                return new ExperimentList(
                    [
                        .. page.Select(row => new ExperimentSummary(
                            row.Experiment.Id,
                            row.Experiment.Name,
                            row.Experiment.VaryingSettings,
                            row.Experiment.Created,
                            new ExperimentStatus(
                                row.Experiment.VariantCount, row.Queued, row.Running, row.Completed, row.Failed))),
                    ],
                    await context.Experiments.CountAsync(cancellationToken));
            },
            cancellationToken);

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
