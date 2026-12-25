namespace AiSandBox.Api.Dtos;

/// <summary>A stage that Host proposes for a new training. All its values can be changed before the start.</summary>
public sealed record ProposedStageDto(int Width, int Height, int Episodes, int MaxTurns);
