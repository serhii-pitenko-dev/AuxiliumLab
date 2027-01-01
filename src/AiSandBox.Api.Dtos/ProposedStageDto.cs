namespace AiSandBox.Api.Dtos;

/// <summary>A stage that Host proposes for a new training. All its values can be changed before the start.</summary>
/// <param name="WithEnemies">Never in a training without enemies.</param>
/// <param name="EnemyCount">The number for a map of this size. 0 without enemies.</param>
public sealed record ProposedStageDto(int Width, int Height, int Episodes, int MaxTurns, bool WithEnemies, int EnemyCount);
