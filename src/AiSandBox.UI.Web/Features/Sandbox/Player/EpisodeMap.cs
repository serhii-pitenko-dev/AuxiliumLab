using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <param name="Id">Unique in the map.</param>
/// <param name="Kind">One of <see cref="MapObjectKinds"/>.</param>
/// <param name="Cell">Y grows from bottom to top.</param>
public sealed record MapObject(int Id, string Kind, PositionDto Cell);

/// <summary>
/// The state of the world after a step. It does not change: a move gives another map, which shares everything that has not
/// moved, so a layer of the drawing knows that it can stay as it is.
/// </summary>
public sealed class EpisodeMap
{
    private EpisodeMap(int width, int height, IReadOnlyList<MapObject> things, IReadOnlyList<MapObject> actors)
    {
        Width = width;
        Height = height;
        Things = things;
        Actors = actors;
    }

    internal int Width { get; }

    internal int Height { get; }

    /// <summary>Everything except the actors: the blocks and the exit.</summary>
    internal IReadOnlyList<MapObject> Things { get; }

    internal IReadOnlyList<MapObject> Actors { get; }

    internal PositionDto? Exit => Things.FirstOrDefault(thing => thing.Kind == MapObjectKinds.Exit)?.Cell;

    /// <param name="map">An answer of Host, which has every value.</param>
    internal static EpisodeMap From(MapDto map)
    {
        var objects = map.Objects!
            .Select(item => new MapObject(item!.Id!.Value, item.Kind!, new PositionDto(item.X!.Value, item.Y!.Value)))
            .ToLookup(item => item.Kind == MapObjectKinds.Actor);
        return new EpisodeMap(map.Width!.Value, map.Height!.Value, [.. objects[false]], [.. objects[true]]);
    }

    internal EpisodeMap Move(int id, PositionDto to) =>
        Actors.Any(actor => actor.Id == id)
            ? new EpisodeMap(Width, Height, Things, Move(Actors, id, to))
            : new EpisodeMap(Width, Height, Move(Things, id, to), Actors);

    /// <summary>What is in a cell, from the bottom.</summary>
    internal IEnumerable<MapObject> GetObjectsIn(PositionDto cell) =>
        Things.Concat(Actors).Where(item => item.Cell == cell);

    private static MapObject[] Move(IReadOnlyList<MapObject> objects, int id, PositionDto to) =>
        [.. objects.Select(item => item.Id == id ? item with { Cell = to } : item)];
}
