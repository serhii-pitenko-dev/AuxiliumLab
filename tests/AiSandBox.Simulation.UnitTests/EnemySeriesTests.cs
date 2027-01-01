using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Live runs and series with enemies, from the start to what is saved and read.</summary>
[TestClass]
public sealed class EnemySeriesTests
{
    private const long Seed = 42;

    private static readonly EnemySettings Enemies = new() { Speed = 1, VisionRadius = 2, Brain = BrainKind.Random };

    /// <summary>Two enemies; the second one is next to the way of the hero.</summary>
    private static readonly WorldState Map = TextWorld.Parse("A.2./1..E");

    /// <summary>In the first episode the hero goes into the cell that enemy 2 has entered, in the others nobody moves.</summary>
    [TestMethod]
    public async Task CaughtIsSavedFilteredAndCannotStartASeries()
    {
        await using var host = await StartHostAsync();
        host.Brain.Plays = (key, step) => (key.Number, step) switch
        {
            (1, 3) => ActorAction.Left,
            (1, 4) => ActorAction.Right,
            _ => ActorAction.Stay,
        };

        var id = await host.StartAsync(Command(episodes: 3) with
        {
            Map = Map, Recording = new RecordingSettings { Outcome = EpisodeOutcome.Caught, StepsTo = 2 },
        });
        await host.Store.UntilStateAsync(id, SeriesState.Completed);

        var series = await host.GetAsync(id);
        Assert.AreEqual((0, 3, 2), (series.Won, series.Lost, series.ReadyMap!.EnemyCount));
        Assert.AreEqual(Enemies, series.Settings.Enemies);
        Assert.AreSequenceEqual(
            [(EpisodeOutcome.Caught, 2, 2, 2, 4), (EpisodeOutcome.TurnLimitReached, null, 2, 2, 6), (EpisodeOutcome.TurnLimitReached, null, 2, 2, 6)],
            host.Store.GetResults(id).Select(result =>
                (result.Outcome, result.CaughtBy, result.Turns, result.Steps, result.AllSteps)));
        var summary = (await host.ListRecordingsAsync(id, 0, 10)).Items.Single();
        Assert.AreEqual((1, 2, 2, 4), (summary.Episode, summary.CaughtBy, summary.Steps, summary.AllSteps));
        var recording = await host.GetRecordingAsync(id, 1);
        Assert.AreEqual((TextWorld.Describe(Map), 4, 2), (TextWorld.Describe(recording.InitialState), recording.Steps.Count, recording.EnemyVisionRadius));
        Assert.AreEqual(4, (await host.GetRecordingStepsAsync(id, 1)).Total);

        // After the step that catches the hero no episode can start, after the one before it can.
        var refused = await Assert.ThrowsExactlyAsync<InvalidEpisodeSetupException>(() => StartFromAsync(step: 4));
        Assert.AreEqual(nameof(StartSeriesCommand.StartFrom), refused.Setting);
        host.Brain.Plays = (_, _) => ActorAction.Stay;
        var next = await StartFromAsync(step: 3);
        await host.Store.UntilStateAsync(next, SeriesState.Completed);
        Assert.AreEqual("4x2: Actor 1 at (0, 1), Exit 2 at (3, 0), Enemy 101 at (0, 0), Enemy 102 at (1, 1)",
            TextWorld.Describe((await host.GetRecordingAsync(next, 1)).InitialState));

        // The last step of a turn limit is a state like every other.
        var last = await host.StartAsync(Command(episodes: 1) with { Seed = Seed + 2, StartFrom = new RecordingStep(next, 1, 6) });
        await host.Store.UntilStateAsync(last, SeriesState.Completed);

        Task<long> StartFromAsync(int step) => host.StartAsync(
            Command(episodes: 1) with { Seed = Seed + 1, StartFrom = new RecordingStep(id, 1, step), Recording = new RecordingSettings() });
    }

    [TestMethod]
    public async Task LiveRunCountsBothKindsOfStepsAndIsSavedWithItsEnemies()
    {
        await using var host = await StartHostAsync();
        host.Brain.Plays = (_, _) => ActorAction.Stay;
        var settings = new LiveRunSettings
        {
            Map = new MapSettings { EnemyCount = 3, EnemyDistance = 4 }, MaxTurns = 2, Enemies = Enemies,
            EnemyAmount = EnemyAmount.Fixed(3),
        };

        var id = host.StartLiveRun(settings, Seed);
        var ended = await host.UntilLiveRunEndedAsync(id);

        Assert.AreEqual((settings, 2, 8, null), (ended.Settings, ended.Steps, ended.AllSteps, ended.CaughtBy));
        var played = host.GetLiveRunSteps(id);
        Assert.AreEqual((8, 8), (played.Total, played.Items.Count));

        var saved = await host.SaveLiveRunAsync(id);
        await host.Store.UntilStateAsync(saved.Id, SeriesState.Completed);
        var series = await host.GetAsync(saved.Id);
        Assert.AreEqual((settings.Map, Enemies), (series.Settings.Map, series.Settings.Enemies));
        Assert.AreEqual(
            TextWorld.Describe(host.GetLiveRunState(id, 0).State),
            TextWorld.Describe((await host.GetRecordingAsync(saved.Id, 1)).InitialState));
    }

    [TestMethod]
    public async Task LiveRunThatIsCaughtNamesTheEnemy()
    {
        await using var host = await StartHostAsync();
        for (var seed = 1; seed <= 200; seed++)
        {
            var random = new Random(seed);
            host.Brain.Plays = (_, _) => (ActorAction)random.Next(1, 10);
            var id = host.StartLiveRun(
                new LiveRunSettings { Map = new MapSettings { EnemyCount = 9, EnemyDistance = 1 }, Enemies = Enemies }, seed);
            var ended = await host.UntilLiveRunEndedAsync(id);
            Assert.AreEqual(ended.Outcome == EpisodeOutcome.Caught, ended.CaughtBy is not null);
            if (ended.CaughtBy is not { } number || number == 1)
            {
                continue;
            }

            var objects = host.GetLiveRunState(id, ended.AllSteps).State.Objects;
            var hero = objects.Single(item => item.Kind == GridObjectKind.Actor);
            var enemies = objects.Where(item => item.Kind == GridObjectKind.Enemy).OrderBy(item => item.Id).ToArray();
            Assert.AreEqual(hero.Position, enemies[number - 1].Position);
            return;
        }

        Assert.Fail("No enemy after the first one has caught the hero.");
    }

    /// <summary>Whatever was asked for: without enemies there is nothing that they could change.</summary>
    [TestMethod]
    public async Task WithoutEnemiesTheDefaultsAreKept()
    {
        await using var host = await StartHostAsync();
        var map = new MapSettings { EnemyDistance = 9 };
        host.Brain.Plays = (_, _) => ActorAction.Stay;

        var liveRun = host.StartLiveRun(new LiveRunSettings { Map = map, MaxTurns = 1, Enemies = Enemies }, Seed);
        var generated = await host.StartAsync(Command(episodes: 1) with { Settings = Command(1).Settings with { Map = map } });
        var ready = await host.StartAsync(Command(episodes: 1) with { Seed = Seed + 1, Map = TextWorld.Parse("A.E") });
        var preset = await host.SavePresetForAnswerAsync("a", new PresetSettings { Map = map, Enemies = Enemies });

        Assert.AreEqual((new MapSettings(), new EnemySettings()), (host.GetLiveRun(liveRun).Settings.Map, host.GetLiveRun(liveRun).Settings.Enemies));
        var series = (await host.GetAsync(generated)).Settings;
        Assert.AreEqual((new MapSettings(), new EnemySettings()), (series.Map, series.Enemies));
        Assert.AreEqual(new EnemySettings(), (await host.GetAsync(ready)).Settings.Enemies);
        Assert.AreEqual(new PresetSettings { EnemyAmount = EnemyAmount.Fixed(0) }, preset.Settings);
    }

    /// <summary>10,000 turns x (hero 10 + 1 enemy x 1) are more than 100,000 steps.</summary>
    [TestMethod]
    public async Task EnemiesOfAReadyMapCountForTheMostSteps()
    {
        await using var host = await StartHostAsync();
        var command = Command(episodes: 1);
        command = command with { Settings = command.Settings with { MaxTurns = 10_000, ActorSpeed = 10 } };

        var exception = await Assert.ThrowsExactlyAsync<InvalidEpisodeSetupException>(
            () => host.StartAsync(command with { Map = TextWorld.Parse("A.1E") }));

        Assert.AreEqual(nameof(SeriesSettings.MaxTurns), exception.Setting);
        host.Brain.Plays = (_, _) => ActorAction.Right;
        await host.StartAsync(command with { Map = TextWorld.Parse("A..E") });
    }

    private static async Task<SeriesTestHost> StartHostAsync()
    {
        var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        return host;
    }

    /// <summary>Without a source of the maps.</summary>
    private static StartSeriesCommand Command(int episodes) => new(
        new SeriesSettings { Episodes = episodes, Map = null, MaxTurns = 2, ActorSpeed = 1, Enemies = Enemies },
        Seed,
        Threads: 1,
        new RecordingSettings());
}
