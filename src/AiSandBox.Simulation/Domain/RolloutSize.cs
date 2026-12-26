using static AiSandBox.Simulation.Contracts.RolloutRules;

namespace AiSandBox.Simulation.Domain;

/// <summary>What a stage plays between two learnings.</summary>
/// <param name="Games">Games at the same time.</param>
/// <param name="StepsPerGame">
/// Of every game: a rollout has always whole episodes of every game. Null in a training with enemies, whose rollouts are counted
/// in decisions.
/// </param>
internal readonly record struct RolloutSize(int Games, int? StepsPerGame)
{
    /// <summary>Of every stage of a training with enemies.</summary>
    public static readonly RolloutSize WithEnemies = new(GamesWithEnemies, null);

    /// <param name="longestEpisode">The most steps of an episode: turns x speed.</param>
    public static RolloutSize Calculate(int longestEpisode)
    {
        var stepsPerGame = Math.Max(EpisodesPerGame * longestEpisode, MinStepsPerGame);
        return new RolloutSize(Math.Clamp(Steps / stepsPerGame, MinGames, MaxGames), stepsPerGame);
    }
}
