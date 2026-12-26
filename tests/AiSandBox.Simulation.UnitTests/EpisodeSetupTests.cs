using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Limits of the settings and rules of a ready state. How worlds are written: <see cref="TextWorld"/>.</summary>
[TestClass]
public sealed class EpisodeSetupTests
{
    private const string ValidWorld = "..E/A#.";
    private static readonly MapSettings SmallMap = new() { Width = 3, Height = 2 };

    private readonly RecordingListener listener = new();

    public required TestContext TestContext { get; init; }

    public static IEnumerable<TestDataRow<WorldState>> InvalidStates
    {
        get
        {
            var actor = new GridObjectState(GridObjectKind.Actor, 1, new(0, 0));
            var exit = new GridObjectState(GridObjectKind.Exit, 2, new(2, 1));
            var block = new GridObjectState(GridObjectKind.Block, 3, new(1, 0));

            yield return Case("Width below the limit", new(1, 2, [actor, exit with { Position = new(0, 1) }]));
            yield return Case("Width above the limit", new(151, 2, [actor, exit]));
            yield return Case("Height below the limit", new(3, 0, [actor, exit]));
            yield return Case("Height above the limit", new(3, 101, [actor, exit]));
            yield return Case("No objects", new(3, 2, []));
            yield return Case("No list of objects", new(3, 2, null!));
            yield return Case("No actor", new(3, 2, [exit, block]));
            yield return Case("Two actors", new(3, 2, [actor, exit, actor with { Id = 4, Position = new(0, 1) }]));
            yield return Case("No exit", new(3, 2, [actor, block]));
            yield return Case("Two exits", new(3, 2, [actor, exit, exit with { Id = 4, Position = new(0, 1) }]));
            yield return Case("Repeated id", new(3, 2, [actor, exit, block with { Id = 2 }]));
            yield return Case("Id 0", new(3, 2, [actor with { Id = 0 }, exit, block]));
            yield return Case("Negative id", new(3, 2, [actor, exit, block with { Id = -3 }]));
            yield return Case("Kind 0", new(3, 2, [actor, exit, block with { Kind = 0 }]));
            yield return Case("Unknown kind", new(3, 2, [actor, exit, block with { Kind = (GridObjectKind)99 }]));
            yield return Case("Left of the grid", new(3, 2, [actor, exit, block with { Position = new(-1, 0) }]));
            yield return Case("Right of the grid", new(3, 2, [actor, exit, block with { Position = new(3, 0) }]));
            yield return Case("Below the grid", new(3, 2, [actor, exit, block with { Position = new(1, -1) }]));
            yield return Case("Above the grid", new(3, 2, [actor, exit, block with { Position = new(1, 2) }]));
            yield return Case("Two blocks in a cell", new(3, 2, [actor, exit, block, block with { Id = 4 }]));
            yield return Case("Actor in the cell of a block", new(3, 2, [actor, exit, block with { Position = new(0, 0) }]));
            yield return Case("Block on the exit", new(3, 2, [actor, exit, block with { Position = new(2, 1) }]));
            yield return Case("Actor on the exit", TextWorld.Parse("..X/.#."));
            yield return Case("Enemy on the exit", new(3, 2, [actor, exit, block with { Kind = GridObjectKind.Enemy, Position = new(2, 1) }]));
            yield return Case("Enemy on the actor", new(3, 2, [actor, exit, block with { Kind = GridObjectKind.Enemy, Position = new(0, 0) }]));
            yield return Case("Enemy on a block", new(3, 2, [actor, exit, block, block with { Id = 4, Kind = GridObjectKind.Enemy }]));
            yield return Case("Two enemies in a cell", new(3, 2,
            [
                actor, exit, block with { Kind = GridObjectKind.Enemy }, block with { Id = 4, Kind = GridObjectKind.Enemy },
            ]));
            yield return Case("51 enemies", TextWorldWithEnemies(51));
            yield return Case("Wall before the exit", TextWorld.Parse(".#E/A#."));
            yield return Case("Wall before the exit, also for a diagonal way", TextWorld.Parse(".#E/.#./A#."));

            static WorldState TextWorldWithEnemies(int count)
            {
                var free = TextWorld.Parse($"A{new string('.', 60)}E/{new string('.', 62)}");
                return free with
                {
                    Objects =
                    [
                        .. free.Objects,
                        .. Enumerable.Range(1, count).Select(x => new GridObjectState(GridObjectKind.Enemy, 10 + x, new(x, 1))),
                    ],
                };
            }

            static TestDataRow<WorldState> Case(string name, WorldState state) => new(state) { DisplayName = name };
        }
    }

    [TestMethod]
    public void DefaultsAreThoseOfTheSpec()
    {
        var map = new MapSettings();
        var setup = new EpisodeSetup { Seed = 1 };

        Assert.AreEqual((10, 10, 20), (map.Width, map.Height, map.BlockSharePercent));
        Assert.AreEqual(
            (200, 3, 5, BrainKind.Random), (setup.MaxTurns, setup.ActorSpeed, setup.VisionRadius, setup.ActorBrain));
    }

    [TestMethod]
    [DataRow("Width", 1)]
    [DataRow("Width", 151)]
    [DataRow("Height", 0)]
    [DataRow("Height", 101)]
    [DataRow("BlockSharePercent", -1)]
    [DataRow("BlockSharePercent", 51)]
    [DataRow("EnemyCount", -1)]
    [DataRow("EnemyCount", 51)]
    [DataRow("EnemyDistance", 0)]
    [DataRow("EnemyDistance", 101)]
    public async Task MapSettingOutsideItsLimitsIsRejected(string setting, int value) =>
        await AssertRejectedAsync(new EpisodeSetup { Seed = 1, Map = With(new MapSettings(), setting, value) }, setting);

    [TestMethod]
    [DataRow("MaxTurns", 0)]
    [DataRow("MaxTurns", 10_001)]
    [DataRow("ActorSpeed", 0)]
    [DataRow("ActorSpeed", 11)]
    [DataRow("VisionRadius", -2)]
    [DataRow("VisionRadius", 101)]
    [DataRow("ActorBrain", 0)]
    [DataRow("ActorBrain", 99)]
    [DataRow("ActorBrain", (int)BrainKind.Chaser)]
    [DataRow("Enemies.Speed", 0)]
    [DataRow("Enemies.Speed", 11)]
    [DataRow("Enemies.VisionRadius", -2)]
    [DataRow("Enemies.VisionRadius", 101)]
    [DataRow("Enemies.Brain", 0)]
    [DataRow("Enemies.Brain", (int)BrainKind.GoRight)]
    public async Task EpisodeSettingOutsideItsLimitsIsRejectedForBothSources(string setting, int value)
    {
        var generated = new EpisodeSetup { Seed = 1, Map = SmallMap };
        var ready = new EpisodeSetup { Seed = 1, InitialState = TextWorld.Parse(ValidWorld) };

        await AssertRejectedAsync(With(generated, setting, value), setting);
        await AssertRejectedAsync(With(ready, setting, value), setting);
    }

    [TestMethod]
    public async Task ModelIsGivenExactlyWithItsBrainAndItsRadius()
    {
        using var model = new FakeModel { VisionRadius = 5 };
        var random = new EpisodeSetup { Seed = 1, Map = SmallMap };
        var trained = random with { ActorBrain = BrainKind.TrainedModel, Model = model, VisionRadius = 5, MaxTurns = 1 };

        await AssertRejectedAsync(trained with { Model = null }, "Model");
        await AssertRejectedAsync(random with { Model = model }, "Model");
        await AssertRejectedAsync(trained with { VisionRadius = 4 }, "VisionRadius");

        var decisions = await RunStayingAsync(trained);
        Assert.AreSame(model, decisions.Setups.Single().Actors.Single().Model);
        Assert.IsFalse(model.IsDisposed);
    }

    [TestMethod]
    public async Task ModelOfTheEnemiesIsGivenExactlyWithItsBrainAndItsRadius()
    {
        using var model = new FakeModel { VisionRadius = 5 };
        var chaser = new EpisodeSetup { Seed = 1, InitialState = TextWorld.Parse("A1.E"), MaxTurns = 1 };
        var trained = chaser with
        {
            Enemies = new EnemySettings { Brain = BrainKind.TrainedModel, VisionRadius = 5 }, EnemyModel = model,
        };

        await AssertRejectedAsync(trained with { EnemyModel = null }, "EnemyModel");
        await AssertRejectedAsync(chaser with { EnemyModel = model }, "EnemyModel");
        await AssertRejectedAsync(
            trained with { Enemies = trained.Enemies with { VisionRadius = 4 } }, "Enemies.VisionRadius");

        var decisions = await RunStayingAsync(trained);
        var (hero, enemy) = (decisions.Setups.Single().Actors[0], decisions.Setups.Single().Actors[1]);
        Assert.IsNull(hero.Model);
        Assert.AreSame(model, enemy.Model);
    }

    [TestMethod]
    public async Task BothSourcesOrNoneAreRejected()
    {
        await AssertRejectedAsync(new EpisodeSetup { Seed = 1 }, "Map");
        await AssertRejectedAsync(
            new EpisodeSetup { Seed = 1, Map = SmallMap, InitialState = TextWorld.Parse(ValidWorld) }, "Map");
    }

    [TestMethod]
    [DataRow(2, 1, 0)]
    [DataRow(2, 100, 50)]
    [DataRow(100, 1, 0)]
    public async Task LimitsOfTheMapAreAccepted(int width, int height, int blockSharePercent)
    {
        var map = new MapSettings { Width = width, Height = height, BlockSharePercent = blockSharePercent };

        await RunStayingAsync(new EpisodeSetup { Seed = 1, Map = map, MaxTurns = 1 });

        var state = listener.InitialStates.Single();
        Assert.AreEqual((width, height), (state.Width, state.Height));
    }

    [TestMethod]
    [DataRow(1, 1)]
    [DataRow(10_000, 10)]
    public async Task LimitsOfTurnsAndSpeedAreAccepted(int maxTurns, int speed)
    {
        var setup = new EpisodeSetup { Seed = 1, Map = SmallMap, MaxTurns = maxTurns, ActorSpeed = speed };

        var decisions = await RunStayingAsync(setup);

        Assert.HasCount(maxTurns, listener.Steps);
        Assert.AreEqual(speed, decisions.Observations[0].StepsLeftInTurn);
    }

    [TestMethod]
    [DynamicData(nameof(InvalidStates))]
    public async Task InvalidReadyStateIsRejected(WorldState state) =>
        await AssertRejectedAsync(new EpisodeSetup { Seed = 1, InitialState = state }, "InitialState");

    [TestMethod]
    [DataRow("AE", DisplayName = "Smallest size")]
    [DataRow(".#.../.E.A./#..#.", DisplayName = "Actor right of the exit, both in middle columns")]
    [DataRow("..#../..A../..E..", DisplayName = "Actor and exit in one column")]
    [DataRow("#E/A#", DisplayName = "Only a diagonal way to the exit")]
    [DataRow("A1.E", DisplayName = "Enemy in the only corridor")]
    [DataRow("A...E/...##/...#1", DisplayName = "Enemy that is walled in")]
    public async Task ValidReadyStateIsPlayedWithItsLayout(string world)
    {
        var state = TextWorld.Parse(world);

        var decisions = await RunStayingAsync(
            new EpisodeSetup { Seed = 1, InitialState = state, MaxTurns = 1, VisionRadius = EpisodeLimits.WholeMapVision });

        Assert.AreEqual(TextWorld.Describe(state), TextWorld.Describe(listener.InitialStates.Single()));
        Assert.AreEqual(world, TextWorld.Draw(decisions.Observations[0]));
    }

    [TestMethod]
    public async Task ReadyStateOfTheLargestSizeIsAccepted()
    {
        var state = new WorldState(100, 100, [new(GridObjectKind.Actor, 1, new(99, 99)), new(GridObjectKind.Exit, 2, new(0, 0))]);

        await RunStayingAsync(new EpisodeSetup { Seed = 1, InitialState = state, MaxTurns = 1 });

        Assert.HasCount(1, listener.Steps);
    }

    private static MapSettings With(MapSettings map, string setting, int value) => setting switch
    {
        "Width" => map with { Width = value },
        "Height" => map with { Height = value },
        "BlockSharePercent" => map with { BlockSharePercent = value },
        "EnemyCount" => map with { EnemyCount = value },
        "EnemyDistance" => map with { EnemyDistance = value },
        _ => throw new ArgumentOutOfRangeException(nameof(setting), setting, "Unknown setting."),
    };

    private static EpisodeSetup With(EpisodeSetup setup, string setting, int value) => setting switch
    {
        "MaxTurns" => setup with { MaxTurns = value },
        "ActorSpeed" => setup with { ActorSpeed = value },
        "VisionRadius" => setup with { VisionRadius = value },
        "ActorBrain" => setup with { ActorBrain = (BrainKind)value },
        "Enemies.Speed" => setup with { Enemies = setup.Enemies with { Speed = value } },
        "Enemies.VisionRadius" => setup with { Enemies = setup.Enemies with { VisionRadius = value } },
        "Enemies.Brain" => setup with { Enemies = setup.Enemies with { Brain = (BrainKind)value } },
        _ => throw new ArgumentOutOfRangeException(nameof(setting), setting, "Unknown setting."),
    };

    private async Task<ScriptedDecisionService> RunStayingAsync(EpisodeSetup setup)
    {
        var actors = 1 + (setup.InitialState?.Objects.Count(item => item.Kind == GridObjectKind.Enemy) ?? 0);
        var decisions = new ScriptedDecisionService([.. Enumerable.Repeat(ActorAction.Stay, setup.MaxTurns * actors)]);
        await Episodes.RunAsync(decisions, setup, listener, TestContext.CancellationToken);
        return decisions;
    }

    /// <summary>A typed error that names the setting, and nothing was run.</summary>
    private async Task AssertRejectedAsync(EpisodeSetup setup, string setting)
    {
        var decisions = new ScriptedDecisionService();

        var exception = await Assert.ThrowsExactlyAsync<InvalidEpisodeSetupException>(
            () => Episodes.RunAsync(decisions, setup, listener, TestContext.CancellationToken));

        Assert.AreEqual(setting, exception.Setting);
        Assert.Contains(setting, exception.Message);
        Assert.AreEqual(ErrorCodes.InvalidEpisodeSetup, exception.Code);
        Assert.IsEmpty(decisions.Setups);
        Assert.IsEmpty(listener.InitialStates);
        Assert.IsEmpty(listener.Steps);
    }

    private sealed class FakeModel : ITrainedModel
    {
        public required int VisionRadius { get; init; }

        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }
}
