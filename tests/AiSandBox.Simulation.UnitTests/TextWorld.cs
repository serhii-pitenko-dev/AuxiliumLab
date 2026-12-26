using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>
/// Worlds written as text, one character per cell, rows divided by '/' and the top row first: "..E/A#." has the actor in
/// (0, 0). A: actor, E: exit, X: both of them in one cell, #: block, .: empty. 1 to 9: enemies.
/// </summary>
internal static class TextWorld
{
    private const int FirstEnemyId = 101;

    /// <summary>The actor gets the id 1, the exit 2, the blocks 3 and up in reading order, enemy n the id 100 + n.</summary>
    public static WorldState Parse(string text)
    {
        var rows = text.Split('/');
        var objects = new List<GridObjectState>();
        var blockId = 3;
        for (var row = 0; row < rows.Length; row++)
        {
            for (var x = 0; x < rows[row].Length; x++)
            {
                var position = new Position(x, rows.Length - 1 - row);
                var cell = rows[row][x];
                if (cell is 'A' or 'X')
                {
                    objects.Add(new(GridObjectKind.Actor, 1, position));
                }

                if (cell is 'E' or 'X')
                {
                    objects.Add(new(GridObjectKind.Exit, 2, position));
                }

                if (cell is >= '1' and <= '9')
                {
                    objects.Add(new(GridObjectKind.Enemy, FirstEnemyId + (cell - '1'), position));
                }

                if (cell is '#')
                {
                    objects.Add(new(GridObjectKind.Block, blockId++, position));
                }
            }
        }

        return new WorldState(rows[0].Length, rows.Length, objects.AsReadOnly());
    }

    /// <summary>What a brain that sees the whole map sees. Fails when a cell is not listed exactly once.</summary>
    public static string Draw(Observation observation)
    {
        var cells = observation.VisibleCells.ToDictionary(cell => cell.Position, cell => cell.Objects);
        Assert.HasCount(observation.GridWidth * observation.GridHeight, cells);
        var rows = Enumerable.Range(0, observation.GridHeight).Reverse().Select(y => string.Concat(
            Enumerable.Range(0, observation.GridWidth).Select(x => Draw(cells[new Position(x, y)]))));
        return string.Join('/', rows);
    }

    /// <summary>The state after a step, from the state before it and the changes of the step.</summary>
    public static WorldState Apply(WorldState state, EpisodeStep step)
    {
        var objects = state.Objects.ToList();
        foreach (var change in step.Changes)
        {
            var index = objects.FindIndex(item => item.Id == change.ObjectId);
            objects[index] = objects[index] with { Position = change.Position };
        }

        return state with { Objects = objects };
    }

    /// <summary>The content of a state: equal for equal states, in whatever order their objects are.</summary>
    public static string Describe(WorldState state) =>
        $"{state.Width}x{state.Height}: " + string.Join(", ", state.Objects
            .OrderBy(item => item.Id)
            .Select(item => $"{item.Kind} {item.Id} at {Describe(item.Position)}"));

    /// <summary>Number, turn, actor, action, result and changes.</summary>
    public static string Describe(EpisodeStep step) => string.Join(' ',
    [
        $"{step.Number} {step.Turn} actor {step.ActorId.Value} {step.Action} {step.Result}",
        .. step.Changes.Select(change => $"{change.ObjectId} to {Describe(change.Position)}"),
    ]);

    private static string Describe(Position position) => $"({position.X}, {position.Y})";

    private static char Draw(IReadOnlyList<VisibleObject> cell) => cell is [{ Kind: GridObjectKind.Enemy } enemy]
        ? (char)('1' + (enemy.Id!.Value.Value - FirstEnemyId))
        : string.Join(' ', cell.Select(item => item.Kind).Order()) switch
        {
            "" => '.',
            "Block" => '#',
            "Exit" => 'E',
            "Actor" => 'A',
            "Exit Actor" => 'X',
            var other => throw new ArgumentException($"Unexpected cell: {other}.", nameof(cell)),
        };
}
