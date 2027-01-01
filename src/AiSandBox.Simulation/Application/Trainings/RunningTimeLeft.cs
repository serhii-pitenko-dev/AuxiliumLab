using AiSandBox.Simulation.Application.Queries;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Trainings;

/// <summary>
/// The time left of the training that runs, in memory only. Written by its run, read by queries at any time: every value is
/// replaced as a whole. At most one training runs at a time.
/// </summary>
internal sealed class RunningTimeLeft
{
    private volatile Published? last;

    public void Publish(long trainingId, int stage, TimeLeft timeLeft) => last = new Published(trainingId, stage, timeLeft);

    /// <summary>The run has ended.</summary>
    public void Clear() => last = null;

    /// <summary>
    /// Null when the training is not running. The training was read at another moment: what was published for a stage that is not
    /// the running one in it does not belong to it.
    /// </summary>
    public TimeLeft? Find(SavedTraining training)
    {
        if (training.State != TrainingState.Running)
        {
            return null;
        }

        var stage = training.Stages.FirstOrDefault(item => item.State == TrainingStageState.Running)?.Number;
        return last is { } published && published.TrainingId == training.Id && published.Stage == stage
            ? published.TimeLeft
            : TimeLeft.NotKnown;
    }

    private sealed record Published(long TrainingId, int Stage, TimeLeft TimeLeft);
}
