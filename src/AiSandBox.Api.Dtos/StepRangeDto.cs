namespace AiSandBox.Api.Dtos;

/// <summary>Which steps are asked for: <see cref="From"/> to <see cref="From"/> + <see cref="Take"/> - 1.</summary>
public sealed record StepRangeDto
{
    /// <summary>At least 1. Omitted: 1.</summary>
    public int? From { get; init; }

    /// <summary>1 to 100. Omitted: 100.</summary>
    public int? Take { get; init; }
}
