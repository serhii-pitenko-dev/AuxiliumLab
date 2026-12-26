using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.Host.UnitTests;

/// <summary>Spec 0014: whole episodes with the real brains of both sides.</summary>
[TestClass]
public sealed class EnemyBrainsTests
{
    private const int Seeds = 20;

    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task EveryPairOfBrainsPlaysTheSameEpisodesAgainAlsoInParallel()
    {
        await using var factory = new HostFactory();
        var runner = factory.Services.GetRequiredService<IEpisodeRunner>();
        foreach (var hero in new[] { BrainKind.Random, BrainKind.GoRight })
        {
            // As for the hero without the trained model, which needs a file.
            foreach (var enemy in SideBrains.Get(ActorSide.Enemy).Where(brain => brain != BrainKind.TrainedModel))
            {
                var first = new List<string>();
                for (var seed = 1; seed <= Seeds; seed++)
                {
                    first.Add(await PlayAsync(runner, hero, enemy, seed));
                }

                var second = await Task.WhenAll(Enumerable.Range(1, Seeds).Select(
                    seed => Task.Run(() => PlayAsync(runner, hero, enemy, seed))));

                Assert.AreSequenceEqual(first, second);
                Assert.IsTrue(
                    first.Any(episode => episode.Contains(nameof(EpisodeOutcome.Caught) + ",", StringComparison.Ordinal)),
                    $"{hero} against {enemy}");
            }
        }
    }

    private async Task<string> PlayAsync(IEpisodeRunner runner, BrainKind hero, BrainKind enemy, long seed)
    {
        var listener = new Listener();
        var result = await runner.RunAsync(
            new EpisodeSetup
            {
                Seed = seed,
                Map = new MapSettings { EnemyCount = 4 },
                ActorBrain = hero,
                Enemies = new EnemySettings { Brain = enemy },
            },
            listener,
            TestContext.CancellationToken);
        Assert.AreEqual(listener.Steps.Count, result.AllSteps);
        return $"{result}: {string.Join(' ', listener.Steps)}";
    }

    private sealed class Listener : IEpisodeListener
    {
        public List<string> Steps { get; } = [];

        public ValueTask OnStartedAsync(WorldState initialState) => ValueTask.CompletedTask;

        public ValueTask OnStepAsync(EpisodeStep episodeStep)
        {
            Steps.Add($"{episodeStep.Number}/{episodeStep.ActorId.Value}/{episodeStep.Action}/{episodeStep.Result}");
            return ValueTask.CompletedTask;
        }
    }
}
