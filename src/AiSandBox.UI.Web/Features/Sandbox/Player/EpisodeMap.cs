using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <param name="Id">Unique in the map.</param>
/// <param name="Kind">One of <see cref="MapObjectKinds"/>.</param>
/// <param name="Cell">Y grows from bottom to top.</param>
public sealed record MapObject(int Id, string Kind, PositionDto Cell);

/// <summary>
/// The state of the world after a step, what the hero sees then and what it has seen up to then, and what the enemies see: one
/// object, so that they are always of the same step. It does not change: a move gives another map, which shares everything that has not moved, so a
/// layer of the drawing knows that it can stay as it is.
/// </summary>
public sealed class EpisodeMap
{
    private EpisodeMap(
        int width,
        int height,
        IReadOnlyList<MapObject> things,
        IReadOnlyList<MapObject> actors,
        IReadOnlyList<MapObject> enemies,
        IReadOnlyList<CellRunDto>? visible,
        CellSet? explored,
        EnemyViewDto? enemyView)
    {
        Width = width;
        Height = height;
        Things = things;
        Actors = actors;
        Enemies = enemies;
        Visible = visible;
        Explored = explored;
        EnemyView = enemyView;
    }

    internal int Width { get; }

    internal int Height { get; }

    /// <summary>Everything except the actors: the blocks and the exit.</summary>
    internal IReadOnlyList<MapObject> Things { get; }

    /// <summary>The hero.</summary>
    internal IReadOnlyList<MapObject> Actors { get; }

    /// <summary>By id, so the number of an enemy is its place, from 1.</summary>
    internal IReadOnlyList<MapObject> Enemies { get; }

    internal bool HasEnemies => Enemies.Count > 0;

    /// <summary>The cells that the hero sees, as Host has calculated them. Null: the whole map.</summary>
    internal IReadOnlyList<CellRunDto>? Visible { get; }

    /// <summary>
    /// All cells that the hero has seen up to this step, the visible ones included. Null: the whole map is visible.
    /// </summary>
    internal CellSet? Explored { get; }

    /// <summary>What all enemies together see. Null without enemies.</summary>
    internal EnemyViewDto? EnemyView { get; }

    internal PositionDto? Exit => Things.FirstOrDefault(thing => thing.Kind == MapObjectKinds.Exit)?.Cell;

    /// <param name="map">An answer of Host, which has every value.</param>
    internal static EpisodeMap From(ViewedMapDto map)
    {
        var objects = map.Objects
            .Select(item => new MapObject(item.Id!.Value, item.Kind!, new PositionDto(item.X!.Value, item.Y!.Value)))
            .ToLookup(item => item.Kind is MapObjectKinds.Actor or MapObjectKinds.Enemy ? item.Kind : null);
        return new EpisodeMap(
            map.Width,
            map.Height,
            [.. objects[null]],
            [.. objects[MapObjectKinds.Actor]],
            [.. objects[MapObjectKinds.Enemy].OrderBy(enemy => enemy.Id)],
            map.Visible,
            map.Explored is null ? null : new CellSet(map.Width, map.Height).With(map.Explored),
            map.EnemyView);
    }

    /// <summary>The map after another step.</summary>
    /// <param name="moves">What has moved on the way to it, with the new cells. The last one of an object counts.</param>
    /// <param name="visible">What the hero sees after that step.</param>
    /// <param name="explored">What it has seen up to that step.</param>
    /// <param name="enemyView">What the enemies see after that step.</param>
    internal EpisodeMap Move(
        IEnumerable<(int Id, PositionDto To)> moves,
        IReadOnlyList<CellRunDto>? visible,
        CellSet? explored,
        EnemyViewDto? enemyView = null)
    {
        var cells = new Dictionary<int, PositionDto>();
        foreach (var (id, to) in moves)
        {
            cells[id] = to;
        }

        // There can be thousands of things, and they hardly ever move.
        var movedActors = Actors.Count(actor => cells.ContainsKey(actor.Id));
        var movedEnemies = Enemies.Count(enemy => cells.ContainsKey(enemy.Id));
        return new EpisodeMap(
            Width,
            Height,
            movedActors + movedEnemies == cells.Count ? Things : Move(Things, cells),
            movedActors == 0 ? Actors : Move(Actors, cells),
            movedEnemies == 0 ? Enemies : Move(Enemies, cells),
            Keep(Visible, visible),
            explored,
            enemyView is null ? null : enemyView with { Cells = Keep(EnemyView?.Cells, enemyView.Cells)! });
    }

    /// <summary>What is in a cell, from the bottom.</summary>
    internal IEnumerable<MapObject> GetObjectsIn(PositionDto cell) =>
        Things.Concat(Enemies).Concat(Actors).Where(item => item.Cell == cell);

    /// <summary>The hero sees it.</summary>
    internal bool IsVisible(PositionDto cell) => Visible is null || Has(Visible, cell);

    internal bool IsSeenByAnEnemy(PositionDto cell) =>
        EnemyView is { } view && (view.SeesWholeMap || Has(view.Cells, cell));

    /// <summary>Null for <see cref="ActorChoice.All"/>, or when it is not on the map.</summary>
    internal MapObject? Find(ActorChoice choice) =>
        choice == ActorChoice.Hero ? (Actors is [{ } hero, ..] ? hero : null)
        : choice.EnemyNumber is { } number && number <= Enemies.Count ? Enemies[number - 1]
        : null;

    /// <summary>The actor in a cell, null when there is none. The enemy when it has caught the hero there.</summary>
    internal ActorChoice? FindActorIn(PositionDto cell)
    {
        for (var index = 0; index < Enemies.Count; index++)
        {
            if (Enemies[index].Cell == cell)
            {
                return ActorChoice.Enemy(index + 1);
            }
        }

        return Actors.Any(hero => hero.Cell == cell) ? ActorChoice.Hero : null;
    }

    /// <summary>From 1. Null when it is no enemy.</summary>
    internal int? GetEnemyNumber(int actor)
    {
        for (var index = 0; index < Enemies.Count; index++)
        {
            if (Enemies[index].Id == actor)
            {
                return index + 1;
            }
        }

        return null;
    }

    /// <summary>
    /// The same list when the cells are the same. The answers have a list for every step, and most steps are those of one actor,
    /// after which the others see what they saw before.
    /// </summary>
    private static IReadOnlyList<CellRunDto>? Keep(IReadOnlyList<CellRunDto>? shown, IReadOnlyList<CellRunDto>? next) =>
        shown is not null && next is not null && shown.SequenceEqual(next) ? shown : next;

    private static bool Has(IReadOnlyList<CellRunDto> runs, PositionDto cell) =>
        runs.Any(run => run.Y == cell.Y && run.From <= cell.X && cell.X <= run.To);

    private static MapObject[] Move(IReadOnlyList<MapObject> objects, Dictionary<int, PositionDto> cells) =>
        [.. objects.Select(item => cells.TryGetValue(item.Id, out var to) ? item with { Cell = to } : item)];
}
