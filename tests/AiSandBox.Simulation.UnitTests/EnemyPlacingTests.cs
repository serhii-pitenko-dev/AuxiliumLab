using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Spec 0014, requirements 2 and 3: the enemies of a generated map and the number of the steps.</summary>
[TestClass]
public sealed class EnemyPlacingTests
{
    public required TestContext TestContext { get; init; }

    /// <summary>The objects come in the order of their ids, so a smaller map is the beginning of a larger one.</summary>
    [TestMethod]
    public void MoreEnemiesChangeNeitherTheMapNorTheFirstEnemies()
    {
        for (var seed = 1; seed <= 200; seed++)
        {
            var without = Generate(new MapSettings { EnemyDistance = 3 }, seed);
            var all = Generate(new MapSettings { EnemyCount = 50, EnemyDistance = 3 }, seed);

            Assert.AreEqual(Generate(new MapSettings(), seed).Objects.Count, without.Objects.Count);
            Assert.AreSequenceEqual(Enumerable.Range(1, all.Objects.Count), all.Objects.Select(item => item.Id));
            foreach (var count in new[] { 0, 1, 3 })
            {
                var some = Generate(new MapSettings { EnemyCount = count, EnemyDistance = 3 }, seed);
                Assert.HasCount(without.Objects.Count + count, some.Objects);
                Assert.AreSequenceEqual(all.Objects.Take(some.Objects.Count), some.Objects, $"Seed {seed}, {count} enemies");
            }
        }
    }

    [TestMethod]
    [DataRow(2, 1, 0, 1)]
    [DataRow(3, 1, 0, 1)]
    [DataRow(10, 10, 20, 5)]
    [DataRow(10, 10, 50, 1)]
    [DataRow(25, 12, 50, 5)]
    [DataRow(25, 12, 50, 23)]
    [DataRow(25, 12, 20, 100)]
    public void EnemiesKeepTheDistanceAndCanWalkToTheHero(int width, int height, int blocks, int distance)
    {
        for (var seed = 1; seed <= 25; seed++)
        {
            var state = Generate(
                new MapSettings
                {
                    Width = width, Height = height, BlockSharePercent = blocks, EnemyCount = 50, EnemyDistance = distance,
                },
                seed);
            var hero = state.Objects.Single(item => item.Kind == GridObjectKind.Actor).Position;
            Position[] enemies = [.. state.Objects.Where(item => item.Kind == GridObjectKind.Enemy).Select(item => item.Position)];
            var candidates = FindCellsWithAWayTo(hero, state)
                .Where(cell => Math.Max(Math.Abs(cell.X - hero.X), Math.Abs(cell.Y - hero.Y)) >= distance)
                .ToHashSet();

            Assert.HasCount(Math.Min(50, candidates.Count), enemies);
            Assert.HasCount(enemies.Length, enemies.ToHashSet());
            Assert.IsTrue(enemies.All(candidates.Contains), $"Seed {seed}");
        }
    }

    [TestMethod]
    [DataRow(48, true)]
    [DataRow(50, false)]
    public async Task AllActorsTogetherHaveALimitOfSteps(int enemies, bool accepted)
    {
        // 1,000 turns x (3 + 48 x 2) = 99,000. The set number counts: there is no room for so many on this map.
        var setup = new EpisodeSetup
        {
            Seed = 1, Map = new MapSettings { Width = 4, Height = 4, EnemyCount = enemies }, MaxTurns = 1000,
        };
        if (accepted)
        {
            Assert.AreEqual(setup, EpisodeSetupValidator.Validate(setup));
            return;
        }

        var exception = await Assert.ThrowsExactlyAsync<InvalidEpisodeSetupException>(() => Episodes.RunAsync(
            new ScriptedDecisionService(), setup, new RecordingListener(), TestContext.CancellationToken));
        Assert.AreEqual(nameof(EpisodeSetup.MaxTurns), exception.Setting);
    }

    [TestMethod]
    public void OnAReadyMapItsOwnEnemiesCount()
    {
        var setup = new EpisodeSetup
        {
            Seed = 1, InitialState = TextWorld.Parse("A.1.2.E"), MaxTurns = 5000, ActorSpeed = 10, Enemies = new() { Speed = 5 },
        };

        // 5,000 x (10 + 2 x 5) = 100,000.
        EpisodeSetupValidator.Validate(setup);
        Assert.ThrowsExactly<InvalidEpisodeSetupException>(() => EpisodeSetupValidator.Validate(setup with { MaxTurns = 5001 }));
        EpisodeSetupValidator.Validate(setup with { InitialState = TextWorld.Parse("A.....E"), MaxTurns = 10_000 });
    }

    private static WorldState Generate(MapSettings settings, long seed) => MapGenerator.Generate(settings, seed);

    /// <summary>Another way than the generator: from the hero on, ring by ring, over sets of positions.</summary>
    private static HashSet<Position> FindCellsWithAWayTo(Position hero, WorldState state)
    {
        var free = new HashSet<Position>(
            from x in Enumerable.Range(0, state.Width) from y in Enumerable.Range(0, state.Height) select new Position(x, y));
        free.ExceptWith(state.Objects
            .Where(item => item.Kind is GridObjectKind.Block or GridObjectKind.Exit)
            .Select(item => item.Position));
        var found = new HashSet<Position> { hero };
        for (var before = 0; before < found.Count;)
        {
            before = found.Count;
            found.UnionWith(free.Where(cell => found.Any(
                item => Math.Abs(item.X - cell.X) <= 1 && Math.Abs(item.Y - cell.Y) <= 1)).ToArray());
        }

        return found;
    }
}
