using System.Net;
using System.Text.Json;
using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.IntegrationTests;

/// <summary>Spec 0009 with the real database: the saved radius, and recordings that are viewed with the one of their series.</summary>
[TestClass]
[DoNotParallelize]
public sealed class VisionTests
{
    /// <summary>
    /// The way of <see cref="Script"/> and what the actor sees with radius 2 in its last cell, the exit:
    /// <code>
    /// # # # . E      ? ? # . A
    /// A # . . .      ? ? ? . .
    /// . . . . .      ? ? ? ? .
    /// . # # # .      ? ? ? ? ?
    /// </code>
    /// </summary>
    private const string Map = """
        {"width":5,"height":4,"objects":[{"id":1,"kind":"actor","x":0,"y":2},{"id":2,"kind":"exit","x":4,"y":3},
        {"id":3,"kind":"block","x":3,"y":0},{"id":4,"kind":"block","x":1,"y":2},{"id":5,"kind":"block","x":2,"y":0},
        {"id":6,"kind":"block","x":2,"y":3},{"id":7,"kind":"block","x":0,"y":3},{"id":8,"kind":"block","x":1,"y":3},
        {"id":9,"kind":"block","x":1,"y":0}]
        """;

    private const string SeenFromTheExit = "1: 4-4; 2: 3-4; 3: 2-4";

    private static readonly ActorAction[] Script =
    [
        ActorAction.Right, ActorAction.Down, ActorAction.Right, ActorAction.UpRight, ActorAction.Right, ActorAction.UpRight,
    ];

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    [ClassInitialize]
    public static async Task StartServer(TestContext context) =>
        server = await PostgresServer.StartAsync(context.CancellationToken, canBeStopped: true);

    [ClassCleanup]
    public static async Task RemoveServer()
    {
        if (server is not null)
        {
            await server.DisposeAsync();
        }
    }

    [TestMethod]
    public async Task RecordingHasWhatTheBrainGotNext()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var seen = NoteWhatIsSeen(scenario);
        var limited = await RecordAsync(scenario, seed: 1, radius: 2);
        var own = await RecordAsync(scenario, seed: 2, radius: 0);
        var whole = await RecordAsync(scenario, seed: 3, radius: -1);

        Assert.HasCount(Script.Length, seen[1]);
        await AssertViewAsync(scenario, limited, [.. seen[1], SeenFromTheExit]);
        await AssertViewAsync(scenario, own, ["2: 0-0", "2: 0-0", "1: 0-0", "1: 1-1", "2: 2-2", "2: 3-3", "3: 4-4"]);
        Assert.AreSequenceEqual(["2: 0-0", "2: 0-0", "1: 0-0", "1: 1-1", "2: 2-2", "2: 3-3"], seen[2]);
        await AssertViewAsync(scenario, whole, new string?[Script.Length + 1]);
        Assert.IsTrue(seen[3].All(cells => cells == "0: 0-4; 1: 0-4; 2: 0-4; 3: 0-4"));

        // What is stored and given as a whole does not have it. The request of the map had the field.
        var recording = await scenario.ReadAsync<JsonElement>($"/series/{limited}/recordings/1");
        Assert.DoesNotContain("visible", recording.GetRawText());
        Assert.IsTrue(JsonElement.DeepEquals(
            JsonElement.Parse(Map + "}"), recording.GetProperty("body").GetProperty("initialState")));
        Assert.AreSequenceEqual(
            ["3"], await scenario.QueryAsync("SELECT DISTINCT format_version::text FROM simulation.recordings"));
        foreach (var body in await scenario.QueryAsync(
            "SELECT body::text FROM simulation.recordings UNION ALL SELECT body::text FROM simulation.ready_maps"))
        {
            Assert.DoesNotContain("visible", body);
        }
    }

    [TestMethod]
    public async Task EachRecordingIsViewedWithTheRadiusOfItsSeriesAlsoWithoutTheDatabase()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var seen = NoteWhatIsSeen(scenario);
        var limited = await RecordAsync(scenario, seed: 1, radius: 2);
        var whole = await RecordAsync(scenario, seed: 2, radius: -1);
        string?[] expected = [.. seen[1], SeenFromTheExit];
        for (var turn = 0; turn < 3; turn++)
        {
            await AssertViewAsync(scenario, whole, new string?[expected.Length]);
            await AssertViewAsync(scenario, limited, expected);
        }

        await server.StopAsync(TestContext.CancellationToken);
        try
        {
            await AssertViewAsync(scenario, limited, expected);
            Assert.AreEqual(
                (HttpStatusCode.ServiceUnavailable, "DatabaseNotReady"),
                await scenario.SendForCodeAsync(HttpMethod.Get, $"/{whole}/recordings/1/state?step=0"));
        }
        finally
        {
            await server.StartAgainAsync(TestContext.CancellationToken);
        }
    }

    /// <summary>0 is not a missing value: neither a restart nor a resume makes the default of it.</summary>
    [TestMethod]
    public async Task RadiusZeroIsZeroWhenItIsReadAgain()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var (status, text, _) = await scenario.PostAsync("/presets", new SavePresetDto { Name = "blind", VisionRadius = 0 });
        Assert.AreEqual(HttpStatusCode.Created, status, text);
        const long seed = 500;
        var counts = new List<int>();
        scenario.Brain.Observes = (_, observation) =>
        {
            lock (counts)
            {
                counts.Add(observation.VisibleCells.Count);
            }
        };
        scenario.Brain.Holds = key => key.Number > 2;
        var id = (await scenario.StartSeriesAsync(
            new StartSeriesDto { Episodes = 4, Seed = seed, Threads = 1, VisionRadius = 0, MaxTurns = 2 })).Id;
        await scenario.Host.WaitForSeriesAsync(id, series => series.Done == 2, TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{id}/stop"));

        await scenario.RestartAsync();

        Assert.AreEqual(0, (await scenario.GetAsync(id)).VisionRadius);
        Assert.AreEqual(0, (await ReadPresetsAsync())["blind"]);
        Assert.AreEqual(5, (await ReadPresetsAsync())["Default"]);
        scenario.Brain.Release();
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{id}/resume"));
        var completed = await scenario.WaitForStateAsync(id, "Completed");
        Assert.AreEqual((0, 4), (completed.VisionRadius, completed.Done));
        Assert.IsTrue(scenario.Brain.Started.Any(key => key.Number == 4));
        Assert.AreSequenceEqual([1], counts.Distinct());

        async Task<Dictionary<string, int>> ReadPresetsAsync() =>
            (await scenario.ReadAsync<PresetDto[]>("/presets")).ToDictionary(preset => preset.Name, preset => preset.VisionRadius);
    }

    /// <summary>Only the map comes from the recording.</summary>
    [TestMethod]
    [DataRow("", 5)]
    [DataRow(",\"visionRadius\":null", 5)]
    [DataRow(",\"visionRadius\":0", 0)]
    public async Task SeriesFromARecordingHasTheRadiusOfItsOwnRequest(string field, int radius)
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var source = await RecordAsync(scenario, seed: 1, radius: 7);
        Assert.AreEqual(7, (await scenario.GetAsync(source)).VisionRadius);
        scenario.Brain.Know(2, 1);

        var (status, body) = await scenario.PostSeriesAsync(
            $$"""{"episodes":1,"seed":2,"startFrom":{"seriesId":{{source}},"episode":1,"step":2}{{field}}}""");

        Assert.AreEqual(HttpStatusCode.Created, status, body);
        var series = await scenario.WaitForStateAsync(JsonElement.Parse(body).GetProperty("id").GetInt64(), "Completed");
        Assert.AreEqual((radius, "Recording"), (series.VisionRadius, series.MapSource.Kind));
    }

    /// <summary>By the seed of the series: the runs of the cells that the brain got before each step.</summary>
    private static Dictionary<long, List<string>> NoteWhatIsSeen(SeriesScenario scenario)
    {
        var seen = new Dictionary<long, List<string>>();
        scenario.Brain.Observes = (key, observation) =>
        {
            lock (seen)
            {
                seen.TryAdd(key.SeriesSeed, []);
                seen[key.SeriesSeed].Add(Describe([.. observation.VisibleCells.Select(cell => cell.Position)]));
            }
        };
        return seen;
    }

    /// <summary>A completed series whose only episode plays the script on the map.</summary>
    private static async Task<long> RecordAsync(SeriesScenario scenario, long seed, int radius)
    {
        scenario.Brain.Know(seed, 1);
        scenario.Brain.Plays = (_, step) => step <= Script.Length ? Script[step - 1] : null;
        var map = Map + ""","visible":[{"y":0,"from":0,"to":4}]}""";
        var (status, body) = await scenario.PostSeriesAsync(
            $$"""{"episodes":1,"seed":{{seed}},"visionRadius":{{radius}},"recording":{},"map":{{map}} }""");
        Assert.AreEqual(HttpStatusCode.Created, status, body);
        var series = await scenario.WaitForStateAsync(JsonElement.Parse(body).GetProperty("id").GetInt64(), "Completed");
        Assert.AreEqual((1, 1, radius), (series.Won, series.Recordings, series.VisionRadius));
        return series.Id;
    }

    /// <param name="expected">What is seen at the start and after each step.</param>
    private static async Task AssertViewAsync(SeriesScenario scenario, long id, string?[] expected)
    {
        var path = $"/series/{id}/recordings/1";
        var steps = (await scenario.ReadAsync<JsonElement>($"{path}/steps")).GetProperty("items").EnumerateArray();
        Assert.AreSequenceEqual(expected[1..], steps.Select(step => Describe(step.GetProperty("visible"))));
        for (var step = 0; step < expected.Length; step++)
        {
            var state = await scenario.ReadAsync<JsonElement>($"{path}/state?step={step}");
            Assert.AreEqual(expected[step], Describe(state.GetProperty("visible")), $"State {step}");
        }
    }

    private static string? Describe(JsonElement visible) => visible.ValueKind == JsonValueKind.Null
        ? null
        : string.Join("; ", visible.EnumerateArray().Select(run =>
            $"{run.GetProperty("y").GetInt32()}: {run.GetProperty("from").GetInt32()}-{run.GetProperty("to").GetInt32()}"));

    /// <summary>The runs of these cells, made here: by row and column, neighbours joined.</summary>
    private static string Describe(HashSet<Position> cells) => string.Join("; ",
        from cell in cells
        where !cells.Contains(new Position(cell.X - 1, cell.Y))
        orderby cell.Y, cell.X
        select $"{cell.Y}: {cell.X}-{Enumerable.Range(cell.X, 101).First(x => !cells.Contains(new Position(x + 1, cell.Y)))}");
}
