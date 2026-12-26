namespace AiSandBox.Api.Dtos;

/// <summary>
/// How a stage gets its rollout. Steps per game: <see cref="EpisodesPerGame"/> x the longest episode, at least
/// <see cref="MinStepsPerGame"/>. Games: <see cref="Steps"/> / steps per game, rounded down, <see cref="MinGames"/> to
/// <see cref="MaxGames"/>. In a training with enemies every stage has <see cref="GamesWithEnemies"/> games, and a side learns
/// from at least <see cref="DecisionsWithEnemies"/> decisions of all its actors.
/// </summary>
public sealed record RolloutRulesDto(
    int EpisodesPerGame,
    int MinStepsPerGame,
    int Steps,
    int MinGames,
    int MaxGames,
    int GamesWithEnemies,
    int DecisionsWithEnemies);
