using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.Heavy.IntegrationTests;

/// <summary>
/// Spec 0012, AC-13. Needs no database. It is here because it takes more than a minute, which is too long for the unit tests
/// that run after every change: every step searches 10,000 cells. Both episodes run at the same time.
/// </summary>
[TestClass]
public sealed class GoRightLongWayTests
{
    public required TestContext TestContext { get; init; }

    /// <summary>A wall under the upper row has its only door at the left, and the actor sees only its own cell.</summary>
    [TestMethod]
    public async Task LongestWayNeedsMoreThanTheTurnLimit()
    {
        await using var factory = new HostFactory();
        var runner = factory.Services.GetRequiredService<IEpisodeRunner>();
        var wall = Enumerable.Range(1, 99).Select(x => new GridObjectState(GridObjectKind.Block, 2 + x, new Position(x, 98)));
        var setup = new EpisodeSetup
        {
            Seed = 1,
            InitialState = new WorldState(100, 100,
            [
                new(GridObjectKind.Actor, 1, new Position(0, 0)), new(GridObjectKind.Exit, 2, new Position(99, 99)), .. wall,
            ]),
            MaxTurns = 10_000,
            VisionRadius = 0,
            ActorBrain = BrainKind.GoRight,
        };

        var results = await Task.WhenAll(Enumerable.Range(1, 2).Select(speed => Task.Run(
            () => runner.RunAsync(setup with { ActorSpeed = speed }, new NoListener(), TestContext.CancellationToken),
            TestContext.CancellationToken)));

        Assert.AreEqual(
            (EpisodeOutcome.TurnLimitReached, 10_000), (results[0].Outcome, results[0].Steps), $"Speed 1: {results[0]}");
        Assert.AreEqual(
            (EpisodeOutcome.ExitReached, 9_898, 19_796, 99),
            (results[1].Outcome, results[1].Turns, results[1].Steps, results[1].BlockedSteps),
            $"Speed 2: {results[1]}");
    }

    private sealed class NoListener : IEpisodeListener
    {
        public ValueTask OnStartedAsync(WorldState initialState) => ValueTask.CompletedTask;

        public ValueTask OnStepAsync(EpisodeStep episodeStep) => ValueTask.CompletedTask;
    }
}
