using System.Net.Http.Json;
using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.IntegrationTests;

/// <summary>Recordings, series from a ready map and figures in the real Host with the real database and the Random brain.</summary>
[TestClass]
[DoNotParallelize]
public sealed class SeriesResultsTests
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
    public async Task RecordedEpisodeCanBeReadPlayedOnAndCounted()
    {
        const int episodes = 20;
        const long seed = 42;
        var database = await server.CreateMigratedDatabaseAsync(TestContext.CancellationToken);
        await using var host = await SeriesHost.StartReadyAsync(database, TestContext.CancellationToken);

        // Every episode of the first series is recorded.
        var first = await RunAsync(
            host, new StartSeriesDto { Episodes = episodes, Seed = seed, Recording = new RecordingSettingsDto() });
        Assert.AreEqual((episodes, "Generated"), (first.Recordings, first.MapSource.Kind));
        var list = await GetAsync<RecordingListDto>(host, $"/api/series/{first.Id}/recordings");
        Assert.AreEqual((episodes, 100, episodes), (list.Total, list.Maximum, list.Matching));
        Assert.AreSequenceEqual(Enumerable.Range(1, episodes), list.Items.Select(item => item.Episode));

        // The recording is the same as the episode run directly.
        var summary = list.Items.First(item => item.Steps > 1);
        var recording = await GetAsync<RecordingDto>(host, $"/api/series/{first.Id}/recordings/{summary.Episode}");
        var direct = new Listener();
        var result = await host.Services.GetRequiredService<IEpisodeRunner>().RunAsync(
            new EpisodeSetup { Seed = new EpisodeKey(seed, summary.Episode).Seed, Map = new MapSettings() },
            direct,
            TestContext.CancellationToken);
        Assert.AreEqual(summary, recording.Summary);
        Assert.AreEqual(
            (result.Outcome.ToString(), result.Turns, result.Steps, result.BlockedSteps, result.ShortestPath, result.Seed),
            (summary.Outcome, summary.Turns, summary.Steps, summary.BlockedSteps, summary.ShortestPath, summary.Seed));
        var body = recording.Body;
        Assert.AreEqual(
            (direct.InitialState!.Width, direct.InitialState.Height), (body.InitialState.Width, body.InitialState.Height));
        Assert.AreSequenceEqual(
            direct.InitialState.Objects.Select(item => (item.Id, ToText(item.Kind), item.Position)),
            body.InitialState.Objects!.Select(item => (item!.Id!.Value, item.Kind!, new Position(item.X!.Value, item.Y!.Value))));
        Assert.AreSequenceEqual(
            direct.Steps.Select(step => (step.Number, step.Turn, step.ActorId.Value, EveryMove.GetName(step.Action), ToText(step.Result))),
            body.Steps.Select(step => (step.Number, step.Turn, step.Actor, step.Action, step.Result)));
        Assert.AreSequenceEqual(
            direct.Steps.SelectMany(step => step.Changes, (step, change) => (step.Number, change)),
            body.Steps.SelectMany(
                step => step.Changes, (step, change) => (step.Number, new ObjectMove(change.Id, new Position(change.X, change.Y)))));

        // A series from its middle step: every episode starts from that state.
        var middle = summary.Steps / 2;
        var state = GetStateAfter(body, middle);
        var second = await RunAsync(host, new StartSeriesDto
        {
            Episodes = episodes,
            Seed = seed,
            Recording = new RecordingSettingsDto(),
            StartFrom = new StartFromDto { SeriesId = first.Id, Episode = summary.Episode, Step = middle },
        });
        Assert.AreEqual(new MapSourceDto("Recording", first.Id, summary.Episode, middle), second.MapSource);
        Assert.AreEqual((10, 10, null), (second.Width, second.Height, second.BlockSharePercent));
        Assert.AreEqual((episodes, 0), (second.Won + second.Lost, second.Failed));
        for (var number = 1; number <= episodes; number++)
        {
            var played = await GetAsync<RecordingDto>(host, $"/api/series/{second.Id}/recordings/{number}");
            Assert.AreSequenceEqual(state, played.Body.InitialState.Objects!);
            Assert.AreEqual((1, 1), (played.Body.Steps[0].Number, played.Body.Steps[0].Turn));
        }

        // The same map as JSON, taken from the API as it is.
        var map = (await GetAsync<RecordingDto>(host, $"/api/series/{second.Id}/recordings/1")).Body.InitialState;
        var third = await RunAsync(host, new StartSeriesDto { Episodes = episodes, Seed = seed + 1, Map = map });
        Assert.AreEqual(new MapSourceDto("Json"), third.MapSource);

        // The figures follow from the recordings, because every episode has one.
        var comparison = await GetAsync<SeriesComparisonDto>(
            host, $"/api/statistics?seriesId={second.Id}&seriesId={first.Id}");
        Assert.IsFalse(comparison.SameConditions);
        Assert.AreSequenceEqual([second.Id, first.Id], comparison.Series.Select(figures => figures.Series.Id));
        AssertFigures(list.Items, comparison.Series[1]);
        AssertFigures(
            (await GetAsync<RecordingListDto>(host, $"/api/series/{second.Id}/recordings")).Items, comparison.Series[0]);
        comparison = await GetAsync<SeriesComparisonDto>(
            host, $"/api/statistics?seriesId={second.Id}&seriesId={third.Id}");
        Assert.IsTrue(comparison.SameConditions);
    }

    private static void AssertFigures(IReadOnlyList<RecordingSummaryDto> results, SeriesFiguresDto figures)
    {
        const double tolerance = 1e-9;
        var won = results.Where(item => item.Outcome == "ExitReached").ToArray();
        Assert.AreEqual((won.Length, results.Count - won.Length), (figures.Series.Won, figures.Series.Lost));
        Assert.AreEqual((double)won.Length / results.Count, figures.SuccessRate);
        Assert.AreEqual(new LossCountDto("TurnLimitReached", results.Count - won.Length), figures.Losses.Single(loss => loss.Outcome == "TurnLimitReached"));
        Assert.AreEqual(
            (double)results.Sum(item => item.BlockedSteps) / results.Sum(item => item.Steps), figures.BlockedStepShare);

        // The seeds are fixed, so there are always won episodes.
        Assert.IsNotEmpty(won);
        Assert.AreEqual(won.Average(item => item.Steps), figures.WonSteps!.Average, tolerance);
        Assert.AreEqual(
            (won.Min(item => item.Steps), won.Max(item => item.Steps)), (figures.WonSteps.Min, figures.WonSteps.Max));
        Assert.AreEqual(won.Average(item => item.Turns), figures.WonTurns!.Average, tolerance);
        Assert.AreEqual(
            won.Average(item => (double)item.Steps / item.ShortestPath!.Value), figures.PathRatio!.Value, tolerance);
    }

    /// <summary>The initial state with all changes up to the step.</summary>
    private static MapObjectDto?[] GetStateAfter(RecordingBodyDto body, int step)
    {
        var objects = body.InitialState.Objects!.ToArray();
        foreach (var change in body.Steps.Take(step).SelectMany(item => item.Changes))
        {
            var index = Array.FindIndex(objects, item => item!.Id == change.Id);
            objects[index] = objects[index]! with { X = change.X, Y = change.Y };
        }

        return objects;
    }

    private static string ToText<T>(T value)
        where T : struct, Enum => value.ToString().ToLowerInvariant();

    private async Task<SeriesDto> RunAsync(SeriesHost host, StartSeriesDto series)
    {
        var started = await host.StartSeriesAsync(series, TestContext.CancellationToken);
        return await host.WaitForStateAsync(started.Id, "Completed", TestContext.CancellationToken);
    }

    private async Task<T> GetAsync<T>(SeriesHost host, string path) =>
        (await host.Client.GetFromJsonAsync<T>(path, TestContext.CancellationToken))!;

    private sealed class Listener : IEpisodeListener
    {
        public WorldState? InitialState { get; private set; }

        public List<EpisodeStep> Steps { get; } = [];

        public ValueTask OnStartedAsync(WorldState initialState)
        {
            InitialState = initialState;
            return ValueTask.CompletedTask;
        }

        public ValueTask OnStepAsync(EpisodeStep episodeStep)
        {
            Steps.Add(episodeStep);
            return ValueTask.CompletedTask;
        }
    }
}
