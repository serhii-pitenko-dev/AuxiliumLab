using System.Net;
using System.Text.Json;
using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.IntegrationTests;

/// <summary>Diagonal moves (feature 0011) from the start of a series over the real database to the answers of the API.</summary>
[TestClass]
[DoNotParallelize]
public sealed class DiagonalMovementTests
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

    /// <summary>The second episode has no diagonal step.</summary>
    [TestMethod]
    public async Task RecordingWithEveryActionIsSavedInVersion3AndAnsweredWithTheNames()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        scenario.Brain.Plays = (key, step) => key.Number == 1
            ? EveryMove.Steps[step - 1].Action
            : step == 4 ? ActorAction.Up : ActorAction.Right;

        var id = (await scenario.RunSeriesAsync(new StartSeriesDto
        {
            Episodes = 2,
            Seed = 1,
            Recording = new RecordingSettingsDto(),
            Map = CreateMap(EveryMove.Width, EveryMove.Height, exitX: 3, exitY: 1),
        })).Id;

        Assert.AreSequenceEqual(
            ["1 3", "2 3"],
            await scenario.QueryAsync("SELECT concat_ws(' ', number, format_version) FROM simulation.recordings ORDER BY number"));
        var names = EveryMove.Steps.Select(step => step.Name).ToArray();
        Assert.AreSequenceEqual(names, await scenario.QueryAsync(
            """
            SELECT step.value ->> 'action'
            FROM simulation.recordings, jsonb_array_elements(body -> 'steps') WITH ORDINALITY step (value, place)
            WHERE number = 1 ORDER BY place
            """));
        var recording = await scenario.ReadAsync<RecordingDto>($"/series/{id}/recordings/1");
        Assert.AreEqual(
            ("ExitReached", names.Length, EveryMove.Blocked),
            (recording.Summary.Outcome, recording.Summary.Steps, recording.Summary.BlockedSteps));
        Assert.AreSequenceEqual(
            EveryMove.Steps.Select(step => (step.Name, step.Result)),
            recording.Body.Steps.Select(step => (step.Action, step.Result)));
        var viewed = await scenario.ReadAsync<PagedListDto<ViewedStepDto>>($"/series/{id}/recordings/1/steps");
        Assert.AreSequenceEqual(
            EveryMove.Steps.Select(step => (step.Name, step.Result)), viewed.Items.Select(step => (step.Action, step.Result)));
        for (var step = 1; step <= names.Length; step++)
        {
            var actor = (await scenario.ReadAsync<MapDto>($"/series/{id}/recordings/1/state?step={step}"))
                .Objects!.Single(item => item!.Kind == "actor")!;
            Assert.AreEqual((EveryMove.Steps[step - 1].X, EveryMove.Steps[step - 1].Y), (actor.X!.Value, actor.Y!.Value), $"{step}");
        }
    }

    /// <summary>The actor goes right, up and up-right: 3 steps on a path of 2.</summary>
    [TestMethod]
    public async Task ShortestPathWithDiagonalsIsUsedByTheFiguresTheFilterAndTheNextSeries()
    {
        ActorAction[] actions = [ActorAction.Right, ActorAction.Up, ActorAction.UpRight];
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        scenario.Brain.Plays = (key, step) => key.SeriesSeed == 3 ? ActorAction.UpRight : actions[step - 1];

        var recorded = await RunAsync(pathTo: 1.5m, seed: 1);
        var other = await RunAsync(pathTo: 1.49m, seed: 2);

        Assert.AreSequenceEqual(
            ["1 1 3 2", "2 1 3 2"],
            await scenario.QueryAsync(
                """
                SELECT concat_ws(' ', series_id, outcome, steps, shortest_path) FROM simulation.episode_results ORDER BY series_id
                """));
        foreach (var (id, matching) in new[] { (recorded, 1), (other, 0) })
        {
            var figures = await scenario.ReadAsync<SeriesComparisonDto>($"/statistics?seriesId={id}");
            Assert.AreEqual(1.5, figures.Series.Single().PathRatio);
            var list = await scenario.ReadAsync<RecordingListDto>($"/series/{id}/recordings");
            Assert.AreEqual((matching, matching), (list.Total, list.Matching), $"Series {id}");
        }

        var next = await scenario.RunSeriesAsync(new StartSeriesDto
        {
            Episodes = 1,
            Seed = 3,
            Recording = new RecordingSettingsDto(),
            StartFrom = new StartFromDto { SeriesId = recorded, Episode = 1, Step = 2 },
        });
        var played = await scenario.ReadAsync<RecordingDto>($"/series/{next.Id}/recordings/1");
        var actor = played.Body.InitialState.Objects!.Single(item => item!.Kind == "actor")!;
        Assert.AreEqual((1, 1), (actor.X!.Value, actor.Y!.Value));
        Assert.AreEqual(("ExitReached", 1, 1), (played.Summary.Outcome, played.Summary.Steps, played.Summary.ShortestPath));

        async Task<long> RunAsync(decimal pathTo, long seed) => (await scenario.RunSeriesAsync(new StartSeriesDto
        {
            Episodes = 1,
            Seed = seed,
            Recording = new RecordingSettingsDto { PathTo = pathTo },
            Map = CreateMap(3, 3, exitX: 2, exitY: 2),
        })).Id;
    }

    [TestMethod]
    public async Task ReadyMapWithOnlyADiagonalWayIsAcceptedAndOneWithoutAWayIsNot()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        scenario.Brain.Plays = (_, _) => ActorAction.UpRight;
        var diagonal = CreateMap(3, 3, 2, 2, (1, 0), (0, 1), (2, 1), (1, 2));

        var series = await scenario.RunSeriesAsync(new StartSeriesDto { Episodes = 1, Seed = 1, MaxTurns = 1, Map = diagonal });
        var refused = await scenario.PostAsync(
            "/series", new StartSeriesDto { Episodes = 1, Seed = 1, Map = CreateMap(3, 3, 2, 2, (1, 0), (1, 1), (1, 2)) });

        Assert.AreEqual((1, 0), (series.Won, series.Failed));
        Assert.AreEqual((HttpStatusCode.BadRequest, "InvalidEpisodeSetup"), (refused.Status, refused.Code), refused.Text);
        Assert.Contains(
            "no path", JsonElement.Parse(refused.Text).GetProperty("errors").GetProperty("map")[0].GetString()!);
        Assert.AreSequenceEqual(["1"], await scenario.QueryAsync("SELECT count(*)::text FROM simulation.series"));
    }

    /// <summary>The actor is in (0, 0) and has the id 1, the exit 2, the blocks 3 and up.</summary>
    private static MapDto CreateMap(int width, int height, int exitX, int exitY, params (int X, int Y)[] blocks) => new()
    {
        Width = width,
        Height = height,
        Objects =
        [
            new MapObjectDto { Id = 1, Kind = "actor", X = 0, Y = 0 },
            new MapObjectDto { Id = 2, Kind = "exit", X = exitX, Y = exitY },
            .. blocks.Select((block, index) => new MapObjectDto { Id = 3 + index, Kind = "block", X = block.X, Y = block.Y }),
        ],
    };
}
