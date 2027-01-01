using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.GetExperiment;

/// <summary>Spec 0022, requirement 19, from exact times: what is left of the running training and the times of the waiting ones.</summary>
internal static class TimeLeftOfExperiment
{
    /// <param name="trainings">All that are left of the experiment.</param>
    /// <param name="timesLeft">Of the same trainings. Null for those that do not run.</param>
    /// <returns>Null when none runs.</returns>
    public static ExperimentTimeLeft? Find(IReadOnlyList<SavedTraining> trainings, IReadOnlyList<TimeLeft?> timesLeft)
    {
        var (running, timeLeft) = trainings.Zip(timesLeft).FirstOrDefault(item => item.First.State == TrainingState.Running);
        if (running is null || timeLeft is null)
        {
            return null;
        }

        if (GetSecondsOfRunning(running, timeLeft) is not { } rest)
        {
            return new ExperimentTimeLeft(null);
        }

        // Those that ended early count too. Without one the running training has to do.
        var ofOne = trainings.Where(training => training.State == TrainingState.Completed)
            .Select(training => training.RunningTime.TotalSeconds)
            .DefaultIfEmpty(running.RunningTime.TotalSeconds + rest)
            .Average();
        return new ExperimentTimeLeft(rest + (trainings.Count(training => training.State == TrainingState.Queued) * ofOne));
    }

    /// <summary>Of the whole training, in its last stage that of the stage, and 0 while that one is finishing. Null: not known.</summary>
    private static double? GetSecondsOfRunning(SavedTraining training, TimeLeft left) =>
        training.Stages.Any(stage => stage.State == TrainingStageState.Waiting) ? left.TrainingSeconds
        : left.State == TimeLeftState.Finishing ? 0
        : left.StageSeconds;
}
