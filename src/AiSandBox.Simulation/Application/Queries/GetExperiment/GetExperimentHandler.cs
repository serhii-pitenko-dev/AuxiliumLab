using AiSandBox.Simulation.Application.Trainings;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.GetExperiment;

internal sealed class GetExperimentHandler(
    IGetExperimentReader reader, SeriesDatabase database, RunningTimeLeft timeLeft) : IGetExperiment
{
    public async Task<ExperimentProgress> ExecuteAsync(long id, CancellationToken cancellationToken)
    {
        var experiment = await database.ReadAsync(token => reader.FindAsync(id, token), cancellationToken)
            ?? throw new ExperimentNotFoundException(id);
        var trainings = experiment.Trainings;

        // Asked once for each: the value for the experiment is the one that its training shows.
        var timesLeft = trainings.Select(timeLeft.Find).ToList();
        return new ExperimentProgress
        {
            Id = experiment.Id,
            Name = experiment.Name,
            VaryingSettings = experiment.VaryingSettings,
            Created = experiment.Created,
            Status = new ExperimentStatus(
                experiment.VariantCount,
                Count(TrainingState.Queued),
                Count(TrainingState.Running),
                Count(TrainingState.Completed),
                Count(TrainingState.Failed)),
            TimeLeft = TimeLeftOfExperiment.Find(trainings, timesLeft),
            Variants =
            [
                .. trainings.Zip(
                    timesLeft,
                    (training, left) => new VariantProgress(training.Experiment!.Variant, training.ToProgress(left))),
            ],
        };

        int Count(TrainingState state) => trainings.Count(training => training.State == state);
    }
}
