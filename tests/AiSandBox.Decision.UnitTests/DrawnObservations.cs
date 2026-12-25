using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.UnitTests;

/// <summary>
/// Observations written as text, the rows divided by '/' and the top row first. A: the hero, 1 to 9: enemies, E: exit,
/// #: block, .: free, ?: not visible.
/// </summary>
internal static class DrawnObservations
{
    /// <summary>What the hero sees. Its id is 1.</summary>
    public static Observation OfHero(string text, int stepsLeft = 3, StepResult? previous = null) =>
        Parse(text, 'A', stepsLeft, previous);

    /// <summary>What enemy 1 sees. The id of enemy n is 100 + n.</summary>
    public static Observation OfEnemy(string text, int stepsLeft = 3, StepResult? previous = null) =>
        Parse(text, '1', stepsLeft, previous);

    public static ActorId GetId(char sign) => new(sign == 'A' ? 1 : 100 + (sign - '0'));

    private static Observation Parse(string text, char observer, int stepsLeft, StepResult? previous)
    {
        var rows = text.Split('/');
        var cells = new List<VisibleCell>();
        Position? position = null;
        for (var y = 0; y < rows.Length; y++)
        {
            for (var x = 0; x < rows[0].Length; x++)
            {
                var sign = rows[rows.Length - 1 - y][x];
                var cell = new Position(x, y);
                position = sign == observer ? cell : position;
                if (sign != '?')
                {
                    cells.Add(new VisibleCell(cell, GetObjects(sign)));
                }
            }
        }

        return new Observation(GetId(observer), position!.Value, stepsLeft, previous, rows[0].Length, rows.Length, cells);
    }

    private static VisibleObject[] GetObjects(char sign) => sign switch
    {
        '.' => [],
        '#' => [new VisibleObject(GridObjectKind.Block, Transparent: false, Passable: false)],
        'E' => [new VisibleObject(GridObjectKind.Exit, Transparent: true, Passable: true)],
        'A' => [new VisibleObject(GridObjectKind.Actor, Transparent: true, Passable: false, GetId(sign))],
        _ => [new VisibleObject(GridObjectKind.Enemy, Transparent: true, Passable: false, GetId(sign))],
    };
}
