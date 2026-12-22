namespace AiSandBox.Api.Dtos;

/// <summary>
/// The state of the world: its size and all its objects. The same in an answer and in a request, so the initial state of a
/// recording can be sent as the map of a new series. An answer has every value; in a request each one is required.
/// </summary>
public sealed record MapDto
{
    public int? Width { get; init; }

    public int? Height { get; init; }

    public IReadOnlyList<MapObjectDto?>? Objects { get; init; }
}
