using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// The rewards of one side in one stage. A step pays the penalty for each step of the turn that it uses up, so an actor that plays
/// a whole episode up to the turn limit always sums up to the whole penalty, also when it only stays. The end of the episode is
/// added to the last decision of every actor, whoever has made the last step. A hit into a wall has a price of its own, for the
/// decision that made it.
/// </summary>
internal sealed class TrainingReward
{
    private readonly double penaltyPerStep;
    private readonly double exit;
    private readonly double caught;
    private readonly double caughtByIt;
    private readonly double wallPenalty;

    /// <param name="exit">The hero has reached the exit.</param>
    /// <param name="caught">The hero was caught.</param>
    /// <param name="catchBonus">Added for the actor that has caught it.</param>
    /// <param name="penalty">For all steps of an episode.</param>
    /// <param name="wallPenalty">For every single hit into a wall.</param>
    /// <param name="longestEpisode">The most steps of the actor in an episode of this stage: turns x its speed.</param>
    private TrainingReward(
        decimal exit, decimal caught, decimal catchBonus, decimal penalty, decimal wallPenalty, int longestEpisode)
    {
        this.exit = (double)exit;
        this.caught = (double)caught;
        caughtByIt = (double)(caught + catchBonus);
        penaltyPerStep = (double)penalty / longestEpisode;
        this.wallPenalty = (double)wallPenalty;
    }

    /// <param name="side">One that learns.</param>
    /// <param name="settings">Valid ones.</param>
    /// <param name="maxTurns">Of the stage.</param>
    public static TrainingReward Create(ActorSide side, TrainingSettings settings, int maxTurns)
    {
        var longestEpisode = maxTurns * settings.GetSpeed(side);
        if (side == ActorSide.Hero)
        {
            // Without enemies the hero is never caught.
            return new TrainingReward(
                settings.ExitReward!.Value,
                settings.CaughtPenalty ?? 0,
                catchBonus: 0,
                settings.Penalty!.Value,
                settings.WallPenalty!.Value,
                longestEpisode);
        }

        var rewards = settings.EnemyRewards!;
        return new TrainingReward(
            rewards.ExitPenalty, rewards.CatchReward, rewards.CatchBonus, rewards.Penalty, rewards.WallPenalty, longestEpisode);
    }

    /// <summary>Everything that belongs to one decision.</summary>
    /// <param name="actor">Who has decided.</param>
    /// <param name="action">What it has decided.</param>
    /// <param name="stepsLeftInTurn">Before the step of the decision, with this one.</param>
    /// <param name="hitWall">Its step was a hit into a wall.</param>
    /// <param name="end">The result when the episode has ended since then. Null when the actor decides again.</param>
    public float Calculate(ActorId actor, ActorAction action, int stepsLeftInTurn, bool hitWall, EpisodeResult? end)
    {
        var usedSteps = action == ActorAction.Stay ? stepsLeftInTurn : 1;
        var reward = (usedSteps * penaltyPerStep) + GetEnd(actor, end);
        return (float)(hitWall ? reward + wallPenalty : reward);
    }

    private double GetEnd(ActorId actor, EpisodeResult? end) => end switch
    {
        null or { Outcome: EpisodeOutcome.TurnLimitReached } => 0,
        { Outcome: EpisodeOutcome.ExitReached } => exit,
        { Outcome: EpisodeOutcome.Caught } => end.CaughtBy == actor ? caughtByIt : caught,
        _ => throw new ArgumentOutOfRangeException(nameof(end), end.Outcome, "Unknown outcome."),
    };
}
