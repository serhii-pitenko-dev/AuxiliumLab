namespace AiSandBox.Api.Dtos;

/// <summary>
/// How a stage gets its rollout. Steps per game: <see cref="EpisodesPerGame"/> x the longest episode, at least
/// <see cref="MinStepsPerGame"/>. Games: <see cref="Steps"/> / steps per game, rounded down, <see cref="MinGames"/> to
/// <see cref="MaxGames"/>.
/// </summary>
public sealed record RolloutRulesDto(int EpisodesPerGame, int MinStepsPerGame, int Steps, int MinGames, int MaxGames);
