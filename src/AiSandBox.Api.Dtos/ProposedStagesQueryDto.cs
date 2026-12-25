namespace AiSandBox.Api.Dtos;

/// <summary>For which map stages are proposed. All three are required.</summary>
public sealed record ProposedStagesQueryDto
{
    /// <summary>10 to 150.</summary>
    public int? Width { get; init; }

    /// <summary>10 to 100.</summary>
    public int? Height { get; init; }

    /// <summary>The number of steps in a turn. It limits the turns of a stage.</summary>
    public int? ActorSpeed { get; init; }
}
