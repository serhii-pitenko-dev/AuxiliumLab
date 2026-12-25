namespace AiSandBox.Api.Dtos;

/// <summary>An object of a <see cref="MapDto"/>. X grows from left to right, Y from bottom to top, both from 0.</summary>
public sealed record MapObjectDto
{
    /// <summary>At least 1 and unique in the map.</summary>
    public int? Id { get; init; }

    /// <summary>actor (the hero), exit, block or enemy.</summary>
    public string? Kind { get; init; }

    public int? X { get; init; }

    public int? Y { get; init; }
}
