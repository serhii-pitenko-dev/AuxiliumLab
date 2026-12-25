using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <param name="Id">Unique in the map.</param>
/// <param name="Kind">One of <see cref="MapObjectKinds"/>.</param>
/// <param name="Cell">Y grows from bottom to top.</param>
public sealed record MapObject(int Id, string Kind, PositionDto Cell);

/// <summary>
/// The state of the world after a step, what the actor sees then and what it has seen up to then: one object, so that they are
/// always of the same step. It does not change: a move gives another map, which shares everything that has not moved, so a
/// layer of the drawing knows that it can stay as it is.
/// </summary>
public sealed class EpisodeMap
{
    private EpisodeMap(
        int width,
        int height,
        IReadOnlyList<MapObject> things,
        IReadOnlyList<MapObject> actors,
        IReadOnlyList<CellRunDto>? visible,
        CellSet? explored)
    {
        Width = width;
        Height = height;
        Things = things;
        Actors = actors;
        Visible = visible;
        Explored = explored;
    }

    internal int Width { get; }

    internal int Height { get; }

    /// <summary>Everything except the actors: the blocks and the exit.</summary>
    internal IReadOnlyList<MapObject> Things { get; }

    internal IReadOnlyList<MapObject> Actors { get; }

    /// <summary>The cells that the actor sees, as Host has calculated them. Null: the whole map.</summary>
    internal IReadOnlyList<CellRunDto>? Visible { get; }

    /// <summary>
    /// All cells that the actor has seen up to this step, the visible ones included. Null: the whole map is visible.
    /// </summary>
    internal CellSet? Explored { get; }

    internal PositionDto? Exit => Things.FirstOrDefault(thing => thing.Kind == MapObjectKinds.Exit)?.Cell;

    /// <param name="map">An answer of Host, which has every value.</param>
    internal static EpisodeMap From(ViewedMapDto map)
    {
        var objects = map.Objects
            .Select(item => new MapObject(item.Id!.Value, item.Kind!, new PositionDto(item.X!.Value, item.Y!.Value)))
            .ToLookup(item => item.Kind == MapObjectKinds.Actor);
        return new EpisodeMap(
            map.Width,
            map.Height,
            [.. objects[false]],
            [.. objects[true]],
            map.Visible,
            map.Explored is null ? null : new CellSet(map.Width, map.Height).With(map.Explored));
    }

    /// <summary>The map after another step.</summary>
    /// <param name="moves">What has moved on the way to it, with the new cells. The last one of an object counts.</param>
    /// <param name="visible">What the actor sees after that step.</param>
    /// <param name="explored">What it has seen up to that step.</param>
    internal EpisodeMap Move(
        IEnumerable<(int Id, PositionDto To)> moves, IReadOnlyList<CellRunDto>? visible, CellSet? explored)
    {
        var cells = new Dictionary<int, PositionDto>();
        foreach (var (id, to) in moves)
        {
            cells[id] = to;
        }

        // There can be thousands of things, and they hardly ever move.
        var movedActors = Actors.Count(actor => cells.ContainsKey(actor.Id));
        return new EpisodeMap(
            Width,
            Height,
            movedActors == cells.Count ? Things : Move(Things, cells),
            movedActors == 0 ? Actors : Move(Actors, cells),
            visible,
            explored);
    }

    /// <summary>What is in a cell, from the bottom.</summary>
    internal IEnumerable<MapObject> GetObjectsIn(PositionDto cell) =>
        Things.Concat(Actors).Where(item => item.Cell == cell);

    internal bool IsVisible(PositionDto cell) =>
        Visible is null || Visible.Any(run => run.Y == cell.Y && run.From <= cell.X && cell.X <= run.To);

    private static MapObject[] Move(IReadOnlyList<MapObject> objects, Dictionary<int, PositionDto> cells) =>
        [.. objects.Select(item => cells.TryGetValue(item.Id, out var to) ? item with { Cell = to } : item)];
}
