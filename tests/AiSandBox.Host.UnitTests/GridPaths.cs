using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Host.UnitTests;

/// <summary>A path search with eight directions that shares nothing with the program, by waves over the whole grid.</summary>
internal static class GridPaths
{
    public const int NoWay = -1;

    /// <summary>For every cell, by <c>y * width + x</c>, the smallest number of moves to the goal, or <see cref="NoWay"/>.</summary>
    public static int[] FindMovesTo(Position goal, int width, int height, Func<int, bool> isBlock)
    {
        var moves = new int[width * height];
        Array.Fill(moves, NoWay);
        moves[(goal.Y * width) + goal.X] = 0;
        var found = true;
        for (var wave = 0; found; wave++)
        {
            found = false;
            for (var cell = 0; cell < moves.Length; cell++)
            {
                if (moves[cell] != NoWay || isBlock(cell))
                {
                    continue;
                }

                var (x, y) = (cell % width, cell / width);
                for (var other = 0; other < moves.Length && moves[cell] == NoWay; other++)
                {
                    if (moves[other] == wave && Math.Abs((other % width) - x) <= 1 && Math.Abs((other / width) - y) <= 1)
                    {
                        moves[cell] = wave + 1;
                        found = true;
                    }
                }
            }
        }

        return moves;
    }

    /// <summary>From the actor to the exit, or <see cref="NoWay"/>.</summary>
    public static int FindShortestPath(WorldState state)
    {
        var blocks = state.Objects.Where(item => item.Kind == GridObjectKind.Block)
            .Select(item => (item.Position.Y * state.Width) + item.Position.X)
            .ToHashSet();
        var actor = state.Objects.Single(item => item.Kind == GridObjectKind.Actor).Position;
        var exit = state.Objects.Single(item => item.Kind == GridObjectKind.Exit).Position;
        return FindMovesTo(exit, state.Width, state.Height, blocks.Contains)[(actor.Y * state.Width) + actor.X];
    }
}
