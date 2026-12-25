using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Spec 0015, AC-4: generated maps of 150x100. The seeds are played at the same time, because one map takes long.</summary>
[TestClass]
public sealed class LargestMapTests
{
    private const int Width = 150;
    private const int Height = 100;
    private const int Seeds = 100;

    private static readonly (int X, int Y)[] Straight = [(0, 1), (0, -1), (-1, 0), (1, 0)];
    private static readonly (int X, int Y)[] All = [.. Straight, (-1, 1), (1, 1), (-1, -1), (1, -1)];

    public required TestContext TestContext { get; init; }

    /// <summary>The way that a map always has is one of straight moves; the shortest path can have diagonal ones.</summary>
    [TestMethod]
    [DataRow(0, 0)]
    [DataRow(20, 2999)]
    [DataRow(50, 7499)]
    public async Task EveryMapHasAWayAndTheShortestPathOfAnIndependentSearch(int share, int blocks)
    {
        await Parallel.ForAsync(1, Seeds + 1, TestContext.CancellationToken, async (seed, cancellationToken) =>
        {
            var listener = new RecordingListener();
            var setup = new EpisodeSetup
            {
                Seed = seed,
                Map = new MapSettings { Width = Width, Height = Height, BlockSharePercent = share },
                MaxTurns = 1,
            };
            var result = await Episodes.RunAsync(
                new ScriptedDecisionService(ActorAction.Stay), setup, listener, cancellationToken);

            var state = listener.InitialStates.Single();
            var map = $"{share}%, seed {seed}";
            Assert.AreEqual((Width, Height), (state.Width, state.Height), map);
            Assert.HasCount(blocks + 2, state.Objects, map);
            Assert.HasCount(blocks + 2, state.Objects.Select(item => item.Position).ToHashSet(), map);
            Assert.IsNotNull(CountMoves(state, Straight), map);
            Assert.AreEqual(CountMoves(state, All), result.ShortestPath, map);
        });
    }

    /// <summary>
    /// Written for this test: goes from the exit back to the actor, one wave of cells after another. Null: there is no way.
    /// </summary>
    private static int? CountMoves(WorldState state, (int X, int Y)[] moves)
    {
        var free = new bool[state.Width, state.Height];
        for (var x = 0; x < state.Width; x++)
        {
            for (var y = 0; y < state.Height; y++)
            {
                free[x, y] = true;
            }
        }

        foreach (var block in state.Objects.Where(item => item.Kind == GridObjectKind.Block))
        {
            free[block.Position.X, block.Position.Y] = false;
        }

        var actor = state.Objects.Single(item => item.Kind == GridObjectKind.Actor).Position;
        List<Position> wave = [state.Objects.Single(item => item.Kind == GridObjectKind.Exit).Position];
        for (var count = 0; wave.Count > 0; count++)
        {
            if (wave.Contains(actor))
            {
                return count;
            }

            var next = new List<Position>();
            foreach (var cell in wave)
            {
                foreach (var move in moves)
                {
                    var (x, y) = (cell.X + move.X, cell.Y + move.Y);
                    if (x >= 0 && x < state.Width && y >= 0 && y < state.Height && free[x, y])
                    {
                        free[x, y] = false;
                        next.Add(new Position(x, y));
                    }
                }
            }

            wave = next;
        }

        return null;
    }
}
