using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.Host.UnitTests;

/// <summary>Spec 0012: whole episodes with the real GoRight brain on the maps of <see cref="BrainCases"/>.</summary>
[TestClass]
public sealed class GoRightCasesTests
{
    public required TestContext TestContext { get; init; }

    [TestMethod]
    [DataRow(1)]
    [DataRow(3)]
    public async Task StepsOfEveryCaseAreThoseOfTheList(int speed)
    {
        Assert.HasCount(26, BrainCases.All);
        await using var factory = new HostFactory();
        var runner = factory.Services.GetRequiredService<IEpisodeRunner>();
        var differences = new List<string>();
        foreach (var item in BrainCases.All)
        {
            foreach (var (side, seed, expected) in new[]
            {
                ("up", BrainCase.SeedOfUp, item.Up), ("down", BrainCase.SeedOfDown, item.Down),
            })
            {
                var listener = new Listener();
                var result = await runner.RunAsync(
                    new EpisodeSetup
                    {
                        Seed = seed,
                        InitialState = item.State,
                        ActorSpeed = speed,
                        VisionRadius = item.Radius,
                        ActorBrain = BrainKind.GoRight,
                    },
                    listener,
                    TestContext.CancellationToken);

                var wanted = Describe(EpisodeOutcome.ExitReached, item.ShortestPath, expected.Blocked, expected.Actions);
                var actual = Describe(result.Outcome, result.ShortestPath, result.BlockedSteps, listener.Actions);
                if (wanted != actual)
                {
                    differences.Add($"{item.Name}, {side}\n  expected {wanted}\n  actual   {actual}");
                }
            }
        }

        Assert.IsEmpty(differences, string.Join('\n', differences));
    }

    private static string Describe(EpisodeOutcome outcome, int shortestPath, int blocked, IEnumerable<ActorAction> actions) =>
        $"{outcome}, shortest path {shortestPath}, blocked {blocked}: {string.Join(' ', actions)}";

    private sealed class Listener : IEpisodeListener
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
