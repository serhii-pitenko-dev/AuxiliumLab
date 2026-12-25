using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// The reward of every step in one stage. A step pays the penalty for each step of the turn that it uses up, so an episode
/// without the exit always sums up to the whole penalty, also when the actor only stays.
/// </summary>
/// <param name="longestEpisode">The most steps of an episode in this stage: turns x speed.</param>
internal sealed class TrainingReward(decimal exitReward, decimal penalty, int longestEpisode)
{
    private readonly double exitReward = (double)exitReward;
    private readonly double penaltyPerStep = (double)penalty / longestEpisode;

    /// <param name="action">Of the step.</param>
    /// <param name="stepsLeftInTurn">Before the step, with this one.</param>
    /// <param name="exitReached">The step has reached the exit.</param>
    public float Calculate(ActorAction action, int stepsLeftInTurn, bool exitReached)
    {
        var usedSteps = action == ActorAction.Stay ? stepsLeftInTurn : 1;
        return (float)((usedSteps * penaltyPerStep) + (exitReached ? exitReward : 0));
    }
}
