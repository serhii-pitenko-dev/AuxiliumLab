using System.Net;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using static AiSandBox.Host.UnitTests.SeriesApi;

namespace AiSandBox.Host.UnitTests;

/// <summary>The parts of a start that choose the recordings and the source of the maps, without a database.</summary>
[TestClass]
public sealed class SeriesMapsApiTests
{
    private const string Map = """
        {"width":3,"height":2,"objects":[
          {"id":1,"kind":"actor","x":0,"y":0},{"id":2,"kind":"exit","x":2,"y":0},{"id":3,"kind":"block","x":1,"y":1}]}
        """;

    public required TestContext TestContext { get; init; }

    [TestMethod]
    // Limits.
    [DataRow("""{"stepsFrom":0}""", "recording.stepsFrom")]
    [DataRow("""{"stepsFrom":100001}""", "recording.stepsFrom")]
    [DataRow("""{"stepsTo":0}""", "recording.stepsTo")]
    [DataRow("""{"stepsTo":100001}""", "recording.stepsTo")]
    [DataRow("""{"pathFrom":0.99}""", "recording.pathFrom")]
    [DataRow("""{"pathFrom":100000.01}""", "recording.pathFrom")]
    [DataRow("""{"pathTo":0.99}""", "recording.pathTo")]
    [DataRow("""{"pathTo":100000.01}""", "recording.pathTo")]
    [DataRow("""{"pathFrom":1.001}""", "recording.pathFrom")]
    [DataRow("""{"pathTo":1.999}""", "recording.pathTo")]
    [DataRow("""{"maximum":0}""", "recording.maximum")]
    [DataRow("""{"maximum":1001}""", "recording.maximum")]
    [DataRow("""{"outcome":"Lost"}""", "recording.outcome")]
    [DataRow("""{"outcome":"1"}""", "recording.outcome")]
    [DataRow("""{"outcome":""}""", "recording.outcome")]
    // Contradictions.
    [DataRow("""{"stepsFrom":6,"stepsTo":5}""", "recording.stepsFrom")]
    [DataRow("""{"pathFrom":1.51,"pathTo":1.5}""", "recording.pathFrom")]
    [DataRow("""{"outcome":"TurnLimitReached","pathFrom":1}""", "recording.outcome")]
    [DataRow("""{"outcome":"turnLimitReached","pathTo":2}""", "recording.outcome")]
    // Cannot be read.
    [DataRow("""{"stepsFrom":1.5}""", "recording.stepsFrom")]
    [DataRow("""{"pathTo":"far"}""", "recording.pathTo")]
    [DataRow("""{"pathTo":1e999}""", "recording.pathTo")]
    [DataRow("""{"withProbabilities":"yes"}""", "recording.withProbabilities")]
    [DataRow("5", "recording")]
    public async Task RecordingThatIsNotValidIsRejected(string recording, string field)
    {
        await using var host = new SeriesApi();

        await AssertInvalidStartAsync(host, $$"""{"episodes":1,"recording":{{recording}}}""", field);
    }

    [TestMethod]
    [DataRow("""{}""")]
    [DataRow("""{"stepsFrom":1,"stepsTo":100000,"pathFrom":1,"pathTo":100000,"maximum":1}""")]
    [DataRow("""{"stepsFrom":5,"stepsTo":5,"pathFrom":1.5,"pathTo":1.50,"maximum":1000}""")]
    [DataRow("""{"outcome":"exitReached","pathFrom":1.250}""")]
    [DataRow("""{"outcome":"TurnLimitReached","stepsFrom":100000}""")]
    public async Task RecordingWithItsLimitsIsAccepted(string recording)
    {
        await using var host = new SeriesApi();

        await StartAsync(host, $$"""{"episodes":1,"recording":{{recording}}}""");

        Assert.IsNotNull(host.Commands.Started?.Recording);
    }

    [TestMethod]
    public async Task RecordingIsPassedOn()
    {
        await using var host = new SeriesApi();

        await StartAsync(host, """
            {"episodes":1,"recording":{"outcome":"EXITREACHED","stepsFrom":2,"stepsTo":3,"pathFrom":1.25,"pathTo":4,"maximum":5,"withProbabilities":true}}
            """);
        Assert.AreEqual(
            new RecordingSettings
            {
                Outcome = EpisodeOutcome.ExitReached,
                StepsFrom = 2,
                StepsTo = 3,
                PathFrom = 1.25m,
                PathTo = 4,
                Maximum = 5,
                WithProbabilities = true,
            },
            host.Commands.Started?.Recording);

        await StartAsync(host, """{"episodes":1,"recording":{}}""");
        Assert.AreEqual(new RecordingSettings(), host.Commands.Started?.Recording);

        await StartAsync(host, """{"episodes":1,"recording":null,"startFrom":null,"map":null}""");
        Assert.AreEqual(
            new StartSeriesCommand(new SeriesSettings { Episodes = 1, EnemyAmount = EnemyAmount.Fixed(0) }, host.Commands.Started!.Seed, null),
            host.Commands.Started);
    }

    [TestMethod]
    // Missing.
    [DataRow("{}", "startFrom.episode", "startFrom.seriesId", "startFrom.step")]
    [DataRow("""{"episode":1,"step":0}""", "startFrom.seriesId")]
    [DataRow("""{"seriesId":1,"step":0}""", "startFrom.episode")]
    [DataRow("""{"seriesId":1,"episode":1}""", "startFrom.step")]
    [DataRow("""{"seriesId":1,"episode":1,"step":null}""", "startFrom.step")]
    // Not valid.
    [DataRow("""{"seriesId":1,"episode":1,"step":-1}""", "startFrom.step")]
    [DataRow("""{"seriesId":1,"episode":1,"step":"last"}""", "startFrom.step")]
    [DataRow("7", "startFrom")]
    public async Task StepThatIsNotValidIsRejected(string startFrom, params string[] fields)
    {
        await using var host = new SeriesApi();

        await AssertInvalidStartAsync(host, $$"""{"episodes":1,"startFrom":{{startFrom}}}""", fields);
    }

    [TestMethod]
    // Missing.
    [DataRow("{}", "map.height", "map.objects", "map.width")]
    [DataRow("""{"height":1,"objects":[]}""", "map.width")]
    [DataRow("""{"width":2,"objects":[]}""", "map.height")]
    [DataRow("""{"width":2,"height":1}""", "map.objects")]
    [DataRow("""{"width":2,"height":1,"objects":[{}]}""",
        "map.objects[0].id", "map.objects[0].kind", "map.objects[0].x", "map.objects[0].y")]
    [DataRow("""{"width":2,"height":1,"objects":[{"id":1,"kind":"exit","x":0,"y":0},{"id":2,"kind":"actor","x":0}]}""",
        "map.objects[1].y")]
    [DataRow("""{"width":2,"height":1,"objects":[null]}""", "map.objects[0]")]
    // Of several only the first one.
    [DataRow("""{"width":2,"height":1,"objects":[{"id":1,"kind":"exit","x":0,"y":0},{"id":2},{},null]}""",
        "map.objects[1].kind", "map.objects[1].x", "map.objects[1].y")]
    [DataRow("""{"width":2,"height":1,"objects":[null,{},null]}""", "map.objects[0]")]
    [DataRow("""{"width":2,"height":1,"objects":[5,"x",{"id":"y"}]}""", "map.objects[0]")]
    // Not valid.
    [DataRow("""{"width":2,"height":1,"objects":[{"id":1,"kind":"wall","x":0,"y":0}]}""", "map.objects[0].kind")]
    [DataRow("""{"width":2,"height":1,"objects":[{"id":1,"kind":"1","x":0,"y":0}]}""", "map.objects[0].kind")]
    [DataRow("""{"width":2,"height":1,"objects":[{"id":1,"kind":"exit","x":"left","y":0}]}""", "map.objects[0].x")]
    [DataRow("""{"width":2,"height":1,"objects":5}""", "map.objects")]
    public async Task MapThatIsNotCompleteIsRejected(string map, params string[] fields)
    {
        await using var host = new SeriesApi();

        await AssertInvalidStartAsync(host, $$"""{"episodes":1,"map":{{map}}}""", fields);
    }

    /// <summary>The largest grid has 10,000 cells.</summary>
    [TestMethod]
    [DataRow("null")]
    [DataRow("{}")]
    [DataRow("""{"id":1,"kind":"block","x":0,"y":0}""")]
    public async Task ListWithMoreObjectsThanAGridHasCellsIsOneError(string item)
    {
        await using var host = new SeriesApi();

        var messages = await host.AssertInvalidAsync(
            HttpMethod.Post,
            "/api/series",
            Json(ManyObjects(item, 15_001)),
            "ValidationFailed",
            ["map.objects"],
            TestContext.CancellationToken);

        Assert.AreSequenceEqual(["Must have at most 15000 objects."], messages);
        Assert.IsNull(host.Commands.Started);
    }

    [TestMethod]
    public async Task ListWithAsManyObjectsAsAGridHasCellsIsLookedAt()
    {
        await using var host = new SeriesApi();

        await AssertInvalidStartAsync(host, ManyObjects("null", 15_000), "map.objects[0]");
        await StartAsync(host, ManyObjects("""{"id":1,"kind":"block","x":0,"y":0}""", 15_000));

        Assert.HasCount(15_000, host.Commands.Started!.Map!.Objects);
    }

    [TestMethod]
    [DataRow("""
        "width":10
        """, "width")]
    [DataRow("""
        "height":10
        """, "height")]
    [DataRow("""
        "blockSharePercent":0
        """, "blockSharePercent")]
    [DataRow("""
        "width":10,"height":10,"blockSharePercent":20
        """, "blockSharePercent", "height", "width")]
    public async Task ReadyMapTogetherWithAValueOfAGeneratedOneIsRejected(string values, params string[] fields)
    {
        await using var host = new SeriesApi();

        await AssertInvalidStartAsync(host, $$"""{"episodes":1,"map":{{Map}},{{values}}}""", fields);
        await AssertInvalidStartAsync(
            host, $$"""{"episodes":1,"startFrom":{"seriesId":1,"episode":1,"step":0},{{values}}}""", fields);
    }

    [TestMethod]
    public async Task TwoReadyMapsAreRejected()
    {
        await using var host = new SeriesApi();

        await AssertInvalidStartAsync(
            host, $$"""{"episodes":1,"startFrom":{"seriesId":1,"episode":1,"step":0},"map":{{Map}}}""", "map");
    }

    [TestMethod]
    public async Task ReadyMapIsPassedOnInsteadOfAGeneratedOne()
    {
        await using var host = new SeriesApi();

        await StartAsync(host, """{"episodes":5,"maxTurns":7,"startFrom":{"seriesId":12,"episode":345,"step":40}}""");
        Assert.AreEqual(
            new StartSeriesCommand(
                new SeriesSettings { Episodes = 5, MaxTurns = 7, Map = null },
                host.Commands.Started!.Seed,
                null,
                StartFrom: new RecordingStep(12, 345, 40)),
            host.Commands.Started);

        // Null counts as omitted.
        await StartAsync(host, $$"""{"episodes":5,"width":null,"map":{{Map.Replace("actor", "Actor")}}}""");
        Assert.IsNull(host.Commands.Started.Settings.Map);
        Assert.IsNull(host.Commands.Started.StartFrom);
        var state = host.Commands.Started.Map!;
        Assert.AreEqual((3, 2), (state.Width, state.Height));
        Assert.AreSequenceEqual(
            [
                new GridObjectState(GridObjectKind.Actor, 1, new Position(0, 0)),
                new GridObjectState(GridObjectKind.Exit, 2, new Position(2, 0)),
                new GridObjectState(GridObjectKind.Block, 3, new Position(1, 1)),
            ],
            state.Objects);
    }

    [TestMethod]
    [DataRow(nameof(StartSeriesCommand.Map), "map")]
    [DataRow(nameof(StartSeriesCommand.StartFrom), "startFrom")]
    public async Task StateThatNoEpisodeCanStartFromIsNamed(string setting, string field)
    {
        await using var host = new SeriesApi();
        const string problem = "It is not valid: the actor is already on the exit.";
        host.Commands.Failure = new InvalidEpisodeSetupException(setting, problem);

        var messages = await host.AssertInvalidAsync(
            HttpMethod.Post,
            "/api/series",
            Json($$"""{"episodes":1,"map":{{Map}}}"""),
            "InvalidEpisodeSetup",
            [field],
            TestContext.CancellationToken);

        Assert.AreSequenceEqual([problem], messages);
    }

    [TestMethod]
    public async Task SourceThatDoesNotExistIsNotFound()
    {
        await using var host = new SeriesApi();
        var step = new RecordingStep(1, 2, 3);
        await AssertNotFoundAsync(new SeriesNotFoundException(1), "SeriesNotFound");
        await AssertNotFoundAsync(new RecordingNotFoundException(1, 2), "RecordingNotFound");
        await AssertNotFoundAsync(new RecordingStepNotFoundException(step, lastStep: 2), "RecordingStepNotFound");

        async Task AssertNotFoundAsync(Exception failure, string code)
        {
            host.Commands.Failure = failure;
            await host.AssertFailedAsync(
                HttpMethod.Post,
                "/api/series",
                Json("""{"episodes":1,"startFrom":{"seriesId":1,"episode":2,"step":3}}"""),
                HttpStatusCode.NotFound,
                code,
                TestContext.CancellationToken);
        }
    }

    private static string ManyObjects(string item, int count) =>
        $$$"""{"episodes":1,"map":{"width":100,"height":100,"objects":[{{{string.Join(',', Enumerable.Repeat(item, count))}}}]}}""";

    private async Task StartAsync(SeriesApi host, string body)
    {
        using var response = await host.SendAsync(
            HttpMethod.Post, "/api/series", Json(body), TestContext.CancellationToken);
        Assert.AreEqual(
            HttpStatusCode.Created,
            response.StatusCode,
            await response.Content.ReadAsStringAsync(TestContext.CancellationToken));
    }

    private async Task AssertInvalidStartAsync(SeriesApi host, string body, params string[] fields)
    {
        await host.AssertInvalidAsync(
            HttpMethod.Post, "/api/series", Json(body), fields, TestContext.CancellationToken);
        Assert.IsNull(host.Commands.Started);
    }
}
