using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.IntegrationTests;

/// <summary>Series in the real Host with the real database and the Random brain.</summary>
[TestClass]
[DoNotParallelize]
public sealed class SeriesTests
{
    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    [ClassInitialize]
    public static async Task StartServer(TestContext context) =>
        server = await PostgresServer.StartAsync(context.CancellationToken);

    [ClassCleanup]
    public static async Task RemoveServer()
    {
        if (server is not null)
        {
            await server.DisposeAsync();
        }
    }

    [TestMethod]
    public async Task SeriesRunsToItsEndWithTheResultsOfItsEpisodes()
    {
        const int episodes = 200;
        const long seed = long.MinValue;
        var database = await server.CreateMigratedDatabaseAsync(TestContext.CancellationToken);
        await using var host = await SeriesHost.StartReadyAsync(database, TestContext.CancellationToken);

        var started = await host.StartSeriesAsync(
            new StartSeriesDto { Episodes = episodes, Seed = seed }, TestContext.CancellationToken);
        var series = await host.WaitForStateAsync(started.Id, "Completed", TestContext.CancellationToken);

        Assert.AreEqual(seed, started.Seed);
        Assert.AreEqual(seed, series.Seed);
        Assert.AreEqual((episodes, 0, 0), (series.Done, series.Left, series.Failed));
        Assert.AreEqual(episodes, series.Won + series.Lost);

        var runner = host.Services.GetRequiredService<IEpisodeRunner>();
        var expected = new List<string>();
        for (var number = 1; number <= episodes; number++)
        {
            var setup = new EpisodeSetup { Seed = new EpisodeKey(seed, number).Seed, Map = new MapSettings() };
            var result = await runner.RunAsync(setup, new NoListener(), TestContext.CancellationToken);
            expected.Add($"{number}: {(int)result.Outcome} {result.Turns} {result.Steps} {result.BlockedSteps}");
        }

        var saved = await PostgresServer.QueryAsync(
            database,
            $"""
            SELECT format('%s: %s %s %s %s', number, outcome, turns, steps, blocked_steps)
            FROM simulation.episode_results WHERE series_id = {started.Id} ORDER BY number
            """,
            TestContext.CancellationToken);
        Assert.AreSequenceEqual(expected, saved);
    }

    private sealed class NoListener : IEpisodeListener
    {
        public ValueTask OnStartedAsync(WorldState initialState) => ValueTask.CompletedTask;

        public ValueTask OnStepAsync(EpisodeStep episodeStep) => ValueTask.CompletedTask;
    }
}
