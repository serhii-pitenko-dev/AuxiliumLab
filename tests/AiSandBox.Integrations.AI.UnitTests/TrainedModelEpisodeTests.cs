using AiSandBox.Decision;
using AiSandBox.Simulation;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.Integrations.AI.UnitTests;

/// <summary>A model of the real trainer in the real engine, put together by the modules as in Host. The trainer is off.</summary>
[TestClass]
public sealed class TrainedModelEpisodeTests
{
    private const int Episodes = 60;

    private readonly ServiceProvider services = CreateServices();

    public required TestContext TestContext { get; init; }

    [TestCleanup]
    public async Task DisposeServicesAsync() => await services.DisposeAsync();

    [TestMethod]
    [DataRow(5)]
    [DataRow(3)]
    public async Task EpisodesAreTheSameWithOneAndWithEightThreads(int visionRadius)
    {
        using var model = Load(ModelFiles.ReadOnnx(visionRadius), visionRadius);

        var one = await PlayAsync(model, threads: 1);
        var eight = await PlayAsync(model, threads: 8);

        Assert.AreSequenceEqual(one, eight);
        Assert.IsGreaterThan(Episodes / 2, one.Distinct().Count());
    }

    /// <summary>Spec 0014, AC-10 and AC-12: a model of before the enemies plays the hero against each brain of theirs.</summary>
    [TestMethod]
    [DataRow(BrainKind.Random)]
    [DataRow(BrainKind.Chaser)]
    public async Task EpisodesAgainstEnemiesAreTheSameAgainAlsoInParallel(BrainKind enemies)
    {
        using var model = Load(ModelFiles.ReadOnnx(5), 5);

        var one = await PlayAsync(model, threads: 1, enemies);
        var again = await PlayAsync(model, threads: 1, enemies);
        var eight = await PlayAsync(model, threads: 8, enemies);

        Assert.AreSequenceEqual(one, again);
        Assert.AreSequenceEqual(one, eight);
        Assert.IsTrue(one.Any(episode => episode.Contains("Outcome = Caught", StringComparison.Ordinal)));
        Assert.IsTrue(one.Any(episode => !episode.Contains("Outcome = Caught", StringComparison.Ordinal)));
    }

    /// <summary>Spec 0014, AC-10: a model that sees enemies.</summary>
    [TestMethod]
    public async Task EpisodesWithAModelOfVersion2AreTheSameAgainAlsoInParallel()
    {
        using var model = Load(ModelFiles.ReadOnnxOfVersion2(), 3, ModelInputVersion.WithEnemies);

        var one = await PlayAsync(model, threads: 1, BrainKind.Chaser);
        var eight = await PlayAsync(model, threads: 8, BrainKind.Chaser);

        Assert.AreSequenceEqual(one, eight);
        Assert.IsGreaterThan(Episodes / 2, one.Distinct().Count());
    }

    /// <summary>Spec 0014, AC-10: three enemies share one model, with a memory and random numbers of their own for each.</summary>
    [TestMethod]
    [DataRow(BrainKind.Random)]
    [DataRow(BrainKind.GoRight)]
    [DataRow(BrainKind.TrainedModel)]
    public async Task EpisodesWithAModelOfTheEnemiesAreTheSameAgainAlsoInParallel(BrainKind hero)
    {
        using var model = Load(ModelFiles.ReadOnnxOfVersion2(), 3, ModelInputVersion.WithEnemies);

        var one = await PlayAsync(model, threads: 1, BrainKind.TrainedModel, hero);
        var again = await PlayAsync(model, threads: 1, BrainKind.TrainedModel, hero);
        var eight = await PlayAsync(model, threads: 8, BrainKind.TrainedModel, hero);

        Assert.AreSequenceEqual(one, again);
        Assert.AreSequenceEqual(one, eight);
        Assert.IsGreaterThan(Episodes / 2, one.Distinct().Count());
    }

    [TestMethod]
    public void ModelThatDoesNotFitIsUnreadable()
    {
        var onnx = ModelFiles.ReadOnnx(3);
        AssertUnreadable(new TrainedModelFile(onnx, VisionRadius: 5, InputVersion: 1));
        AssertUnreadable(new TrainedModelFile(onnx, VisionRadius: 3, InputVersion: 2));
        AssertUnreadable(new TrainedModelFile(ModelFiles.ReadOnnxOfVersion2(), VisionRadius: 3, InputVersion: 1));

        // The middle of the file is in the weights. With these bits a 32-bit number is NaN, wherever it begins.
        onnx.AsSpan(onnx.Length / 2, 8).Fill(0xFF);
        AssertUnreadable(new TrainedModelFile(onnx, VisionRadius: 3, InputVersion: 1));
    }

    private static ServiceProvider CreateServices()
    {
        var configuration = new ConfigurationBuilder().Build();
        return new ServiceCollection()
            .AddLogging()
            .AddSimulation(configuration)
            .AddDecision(configuration)
            .AddIntegrationsAI(configuration)
            .BuildServiceProvider();
    }

    private ITrainedModel Load(byte[] onnx, int visionRadius, int inputVersion = ModelInputVersion.WithoutEnemies) =>
        services.GetRequiredService<ITrainedModelLoader>().Load(new TrainedModelFile(onnx, visionRadius, inputVersion));

    private void AssertUnreadable(TrainedModelFile file) => Assert.ThrowsExactly<ModelUnreadableException>(
        () => services.GetRequiredService<ITrainedModelLoader>().Load(file).Dispose());

    /// <summary>Returns the result and all actions of every episode, in the order of their numbers.</summary>
    private async Task<string[]> PlayAsync(ITrainedModel model, int threads, BrainKind? enemies = null, BrainKind hero = BrainKind.TrainedModel)
    {
        var runner = services.GetRequiredService<IEpisodeRunner>();
        var episodes = new string[Episodes];
        await Parallel.ForAsync(
            0,
            Episodes,
            new ParallelOptions { MaxDegreeOfParallelism = threads, CancellationToken = TestContext.CancellationToken },
            async (number, cancellationToken) =>
            {
                var listener = new ActionListener();
                var setup = new EpisodeSetup
                {
                    Seed = number,
                    Map = new MapSettings { Width = 15, Height = 10, EnemyCount = enemies is null ? 0 : 3 },
                    MaxTurns = 40,
                    VisionRadius = model.VisionRadius,
                    ActorBrain = hero,
                    Model = hero == BrainKind.TrainedModel ? model : null,
                    Enemies = new EnemySettings
                    {
                        Brain = enemies ?? BrainKind.Chaser,
                        VisionRadius = enemies == BrainKind.TrainedModel ? model.VisionRadius : 5,
                    },
                    EnemyModel = enemies == BrainKind.TrainedModel ? model : null,
                };
                var result = await runner.RunAsync(setup, listener, cancellationToken);
                episodes[number] = $"{result}: {string.Join(' ', listener.Actions)}";
            });
        return episodes;
    }

    private sealed class ActionListener : IEpisodeListener
    {
        public List<ActorAction> Actions { get; } = [];

        public ValueTask OnStartedAsync(WorldState initialState) => ValueTask.CompletedTask;

        public ValueTask OnStepAsync(EpisodeStep episodeStep)
        {
            Actions.Add(episodeStep.Action);
            return ValueTask.CompletedTask;
        }
    }
}
