using System.Security.Cryptography;
using System.Text;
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

    /// <summary>
    /// Spec 0023, AC-22: asking for the probabilities changes no game, and only a side with a model has them. The stored hashes are
    /// of the episodes of commit 61cff9b, the last one before that feature. They are never written again from newer code.
    /// </summary>
    [TestMethod]
    [DataRow(BrainKind.TrainedModel, BrainKind.Chaser, "beb7d8ac04aaf845a58b330042b047dde66f27d1a251eda49e5f4d160074dd0f")]
    [DataRow(BrainKind.GoRight, BrainKind.TrainedModel, "be7b4375d2b3c901784e748b9a1e1bb9c6a0cbbe0727b636a9417cba9b630b66")]
    [DataRow(BrainKind.TrainedModel, BrainKind.TrainedModel, "ae78aee80bacb9eb41b12a13820ff01591880ab93ef3557aad2e121c4f47a3bc")]
    public async Task EpisodesAreTheSameWithProbabilities(BrainKind hero, BrainKind enemies, string before)
    {
        using var model = Load(ModelFiles.ReadOnnxOfVersion2(), 3, ModelInputVersion.WithEnemies);

        var without = await PlayAsync(model, threads: 4, enemies, hero);
        var with = await PlayAsync(model, threads: 4, enemies, hero, withProbabilities: true);

        Assert.AreSequenceEqual(without, with);
        Assert.AreEqual(before, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', with)))));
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
    private async Task<string[]> PlayAsync(
        ITrainedModel model,
        int threads,
        BrainKind? enemies = null,
        BrainKind hero = BrainKind.TrainedModel,
        bool withProbabilities = false)
    {
        var runner = services.GetRequiredService<IEpisodeRunner>();
        var episodes = new string[Episodes];
        await Parallel.ForAsync(
            0,
            Episodes,
            new ParallelOptions { MaxDegreeOfParallelism = threads, CancellationToken = TestContext.CancellationToken },
            async (number, cancellationToken) =>
            {
                var listener = new StepListener();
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
                    WithProbabilities = withProbabilities,
                };
                var result = await runner.RunAsync(setup, listener, cancellationToken);
                foreach (var step in listener.Steps)
                {
                    var brain = step.ActorId == listener.Hero ? hero : enemies;
                    Assert.AreEqual(withProbabilities && brain == BrainKind.TrainedModel, step.Probabilities is not null);
                }

                episodes[number] = $"{result}: {string.Join(' ', listener.Steps.Select(step => step.Action))}";
            });
        return episodes;
    }

    private sealed class StepListener : IEpisodeListener
    {
        public List<EpisodeStep> Steps { get; } = [];

        public ActorId Hero { get; private set; }

        public ValueTask OnStartedAsync(WorldState initialState)
        {
            Hero = new ActorId(initialState.Objects.Single(item => item.Kind == GridObjectKind.Actor).Id);
            return ValueTask.CompletedTask;
        }

        public ValueTask OnStepAsync(EpisodeStep episodeStep)
        {
            Steps.Add(episodeStep);
            return ValueTask.CompletedTask;
        }
    }
}
