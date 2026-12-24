using static AiSandBox.Simulation.Contracts.RolloutRules;

namespace AiSandBox.Simulation.Domain;

/// <summary>What a stage plays between two learnings.</summary>
/// <param name="Games">Games at the same time.</param>
/// <param name="StepsPerGame">Of every game. A rollout has always whole episodes of every game.</param>
internal readonly record struct RolloutSize(int Games, int StepsPerGame)
{
    /// <param name="longestEpisode">The most steps of an episode: turns x speed.</param>
    public static RolloutSize Calculate(int longestEpisode)
    {
        var stepsPerGame = Math.Max(EpisodesPerGame * longestEpisode, MinStepsPerGame);
        return new RolloutSize(Math.Clamp(Steps / stepsPerGame, MinGames, MaxGames), stepsPerGame);
    }
}
