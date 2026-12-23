namespace AiSandBox.Api.Dtos;

/// <summary>Which state of the map is asked for.</summary>
public sealed record MapAfterStepDto
{
    /// <summary>The number of the step, 0 for the initial state. Required.</summary>
    public int? Step { get; init; }
}
