using System.Text.Json;
using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using static AiSandBox.Host.UnitTests.SeriesApi;

namespace AiSandBox.Host.UnitTests;

/// <summary>The enemies in requests and answers, without a database.</summary>
[TestClass]
public sealed class EnemiesApiTests
{
    private const string ReadyMap = """
        {"width":3,"height":1,"objects":[{"id":1,"kind":"actor","x":0,"y":0},{"id":2,"kind":"exit","x":2,"y":0},{"id":3,"kind":"enemy","x":1,"y":0}]}
        """;

    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    public required TestContext TestContext { get; init; }

    [TestMethod]
    [DataRow("/api/live-runs", "")]
    [DataRow("/api/series", "\"episodes\":1,")]
    [DataRow("/api/presets", "\"name\":\"x\",")]
    public async Task EnemiesOutsideTheirLimitsAreRejected(string path, string start)
    {
        await using var host = new SeriesApi();

        await AssertInvalidAsync(
            """{"count":-1,"distance":0,"speed":0,"visionRadius":-2,"brain":"GoRight"}""",
            "enemies.brain", "enemies.count", "enemies.distance", "enemies.speed", "enemies.visionRadius");
        await AssertInvalidAsync(
            """{"count":51,"distance":101,"speed":11,"visionRadius":101,"brain":"TrainedModel"}""",
            "enemies.count", "enemies.distance", "enemies.modelId", "enemies.speed", "enemies.visionRadius");

        // Also without enemies.
        await AssertInvalidAsync("""{"count":0,"modelId":3}""", "enemies.modelId");
        await AssertInvalidAsync("""{"count":1,"brain":"Chaser","modelId":3}""", "enemies.modelId");
        await AssertInvalidAsync("""{"count":0,"speed":11}""", "enemies.speed");
        await AssertInvalidAsync("""{"count":1.5}""", "enemies.count");
        await AssertInvalidAsync("5", "enemies");

        Task AssertInvalidAsync(string enemies, params string[] fields) => host.AssertInvalidAsync(
            HttpMethod.Post, path, Json($$"""{{{start}}"enemies":{{enemies}}}"""), fields, TestContext.CancellationToken);
    }

    [TestMethod]
    [DataRow("""{"count":0}""", "enemies.count")]
    [DataRow("""{"distance":5}""", "enemies.distance")]
    [DataRow("""{"count":2,"distance":5,"speed":3}""", "enemies.count", "enemies.distance")]
    public async Task NumberAndDistanceBelongToAGeneratedMap(string enemies, params string[] fields)
    {
        await using var host = new SeriesApi();

        foreach (var map in new[] { $"\"map\":{ReadyMap}", """
            "startFrom":{"seriesId":1,"episode":1,"step":0}
            """ })
        {
            await host.AssertInvalidAsync(
                HttpMethod.Post,
                "/api/series",
                Json($$"""{"episodes":1,{{map}},"enemies":{{enemies}}}"""),
                fields,
                TestContext.CancellationToken);
        }

        Assert.IsNull(host.Commands.Started);
    }

    [TestMethod]
    public async Task EnemiesArePassedOn()
    {
        await using var host = new SeriesApi();

        await StartSeriesAsync("""{"episodes":1,"enemies":{"count":50,"distance":100,"speed":1,"visionRadius":-1,"brain":"random"}}""");
        var settings = host.Commands.Started!.Settings;
        Assert.AreEqual((new MapSettings { EnemyDistance = 100 }, EnemyAmount.Fixed(50)), (settings.Map, settings.EnemyAmount));
        Assert.AreEqual(new EnemySettings { Speed = 1, VisionRadius = -1, Brain = BrainKind.Random }, settings.Enemies);

        await StartSeriesAsync("""{"episodes":1,"enemies":{"count":2,"brain":"trainedModel","modelId":3}}""");
        Assert.AreEqual(new EnemySettings { Brain = BrainKind.TrainedModel, ModelId = 3 }, host.Commands.Started!.Settings.Enemies);
        Assert.AreEqual((false, true), (host.Commands.Started.UseRadiusOfModel, host.Commands.Started.UseRadiusOfEnemyModel));

        await StartSeriesAsync(
            """{"episodes":1,"brain":"TrainedModel","modelId":4,"enemies":{"count":2,"visionRadius":5,"brain":"TrainedModel","modelId":3}}""");
        Assert.AreEqual(4L, host.Commands.Started!.Settings.ModelId);
        Assert.AreEqual((true, false), (host.Commands.Started.UseRadiusOfModel, host.Commands.Started.UseRadiusOfEnemyModel));

        await StartSeriesAsync("""{"episodes":1,"enemies":{"count":2}}""");
        settings = host.Commands.Started!.Settings;
        Assert.AreEqual((new MapSettings(), EnemyAmount.Fixed(2), new EnemySettings()), (settings.Map, settings.EnemyAmount, settings.Enemies));

        await StartSeriesAsync(
            $$$"""{"episodes":1,"map":{{{ReadyMap}}},"enemies":{"speed":7},"recording":{"outcome":"caught"}}""");
        Assert.AreEqual(GridObjectKind.Enemy, host.Commands.Started!.Map!.Objects[2].Kind);
        Assert.AreEqual(new EnemySettings { Speed = 7 }, host.Commands.Started.Settings.Enemies);
        Assert.AreEqual(EpisodeOutcome.Caught, host.Commands.Started.Recording!.Outcome);

        async Task StartSeriesAsync(string body)
        {
            using var response = await host.SendAsync(HttpMethod.Post, "/api/series", Json(body), TestContext.CancellationToken);
            Assert.IsTrue(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(TestContext.CancellationToken));
        }
    }

    /// <summary>AC-3: every limit itself is accepted, on a map with room for it. (A preset needs a database: the integration tests.)</summary>
    [TestMethod]
    [DataRow("""{"count":0,"distance":1,"speed":1,"visionRadius":-1,"brain":"Random"}""")]
    [DataRow("""{"count":1,"distance":100,"speed":10,"visionRadius":100,"brain":"Chaser"}""")]
    [DataRow("""{"count":50,"distance":1,"speed":1,"visionRadius":0}""")]
    [DataRow("""{"count":50,"distance":100,"speed":9,"visionRadius":-1,"brain":"CHASER"}""")]
    [DataRow("{}")]
    [DataRow("null")]
    public async Task EveryLimitIsAccepted(string enemies)
    {
        await using var host = new SeriesApi();
        foreach (var (path, start) in new[] { ("/api/live-runs", ""), ("/api/series", "\"episodes\":1,") })
        {
            using var response = await host.SendAsync(
                HttpMethod.Post, path, Json($$"""{{{start}}"width":150,"height":100,"enemies":{{enemies}}}"""), TestContext.CancellationToken);
            Assert.AreEqual(
                System.Net.HttpStatusCode.Created,
                response.StatusCode,
                await response.Content.ReadAsStringAsync(TestContext.CancellationToken));
        }

        Assert.IsNotNull(host.Commands.Started);
    }

    /// <summary>
    /// AC-3: 1,000 turns with the speeds 3 and 2. 50 enemies could make 103,000 steps, 48 make 99,000.
    /// </summary>
    [TestMethod]
    public async Task LongestEpisodeCountsTheStepsOfAllActors()
    {
        await using var host = new SeriesApi();
        const string start = "\"maxTurns\":1000,\"width\":10,\"height\":10";

        await host.AssertInvalidAsync(
            HttpMethod.Post,
            "/api/live-runs",
            Json($$$"""{{{{start}}},"enemies":{"count":50,"distance":1}}"""),
            "InvalidEpisodeSetup",
            ["maxTurns"],
            TestContext.CancellationToken);
        using var current = await host.SendAsync(HttpMethod.Get, "/api/live-runs/current", null, TestContext.CancellationToken);
        Assert.AreEqual(System.Net.HttpStatusCode.NoContent, current.StatusCode);

        var ended = await PlayAsync(host, $$$"""{{{{start}}},"seed":1,"enemies":{"count":48,"distance":1}}""");
        Assert.AreEqual(48, ended.Enemies.Count);
    }

    /// <summary>Of Simulation, because the number of the enemies counts too.</summary>
    [TestMethod]
    public async Task TooManyStepsAreRejectedAtTheTurns()
    {
        await using var host = new SeriesApi();

        await host.AssertInvalidAsync(
            HttpMethod.Post,
            "/api/live-runs",
            Json("""{"maxTurns":1000,"actorSpeed":1,"enemies":{"count":50,"distance":1}}"""),
            "InvalidEpisodeSetup",
            ["maxTurns"],
            TestContext.CancellationToken);
    }

    /// <summary>The first seed with which an enemy catches the hero.</summary>
    [TestMethod]
    public async Task LiveRunWithEnemiesIsAnsweredWithItsStepsAndViews()
    {
        await using var host = new SeriesApi();
        LiveRunDto ended;
        var seed = 0;
        do
        {
            Assert.IsLessThan(100, seed);
            ended = await PlayAsync(host, $$$"""{"seed":{{{++seed}}},"enemies":{"count":4,"speed":3,"visionRadius":6}}""");
        }
        while (ended.Outcome != "Caught" || ended.Steps < 4);

        Assert.AreEqual(
            new EnemiesDto { Way = "FixedNumber", Value = null, Count = 4, Distance = 5, Speed = 3, VisionRadius = 6, Brain = "Chaser" },
            ended.Enemies);
        Assert.IsGreaterThan(ended.Steps, ended.AllSteps);
        var path = $"/api/live-runs/{ended.Id}";
        var all = await GetStepsAsync("?take=100");
        var start = await GetAsync<ViewedMapDto>(host, $"{path}/state?step=0");
        var hero = start.Objects.Single(item => item.Kind == "actor").Id!.Value;
        int[] enemies = [.. start.Objects.Where(item => item.Kind == "enemy").Select(item => item.Id!.Value).Order()];
        Assert.HasCount(4, enemies);
        Assert.IsNotNull(start.EnemyView);

        var end = await GetAsync<ViewedMapDto>(host, $"{path}/state?step={ended.AllSteps}");
        var caught = end.Objects.Single(item => item.Id == hero);
        var catcher = end.Objects.Single(item => item.Id == enemies[ended.CaughtBy!.Value - 1]);
        Assert.AreEqual((caught.X, caught.Y), (catcher.X, catcher.Y));
        Assert.IsTrue(end.EnemyView!.SeesHero);

        int[] ofHero = [.. all.Items.Where(step => step.Actor == hero).Select(step => step.Number)];
        Assert.IsTrue(all.Items.All(step => step.EnemyView is not null && step.Visible is not null));
        Assert.AreSequenceEqual(ofHero, (await GetStepsAsync("?actor=hero&take=100")).Items.Select(step => step.Number).Take(ofHero.Length));
        Assert.AreSequenceEqual([ofHero[2]], (await GetStepsAsync($"?actor=Hero&take=1&from={ofHero[1] + 1}")).Items.Select(step => step.Number));
        Assert.AreSequenceEqual([ofHero[0], ofHero[1]], (await GetStepsAsync($"?actor=hero&before={ofHero[2]}")).Items.Select(step => step.Number));
        Assert.AreSequenceEqual([3, 4], (await GetStepsAsync("?before=5&take=2")).Items.Select(step => step.Number));
        Assert.IsEmpty((await GetStepsAsync("?before=1")).Items);

        // Spec 0023: the actors in every answer with a map, and the steps of each of them.
        ViewedActorDto[] actors =
        [
            new(hero, ActorSides.Hero, Number: null, HasModel: false),
            .. enemies.Select((id, index) => new ViewedActorDto(id, ActorSides.Enemy, index + 1, HasModel: false)),
        ];
        Assert.AreSequenceEqual(actors, start.Actors);
        Assert.AreSequenceEqual(actors, end.Actors);
        Assert.IsTrue(all.Items.All(step => step.Probabilities is null));
        foreach (var actor in actors)
        {
            int[] own = [.. all.Items.Where(step => step.Actor == actor.Id).Select(step => step.Number)];
            Assert.AreSequenceEqual(
                own, (await GetStepsAsync($"?actor={actor.Id}")).Items.Select(step => step.Number).Where(number => number <= all.Items[^1].Number));
        }

        foreach (var id in new[] { start.Objects.First(item => item.Kind == "block").Id!.Value, 1_000_000 })
        {
            await host.AssertInvalidAsync(
                HttpMethod.Get, $"{path}/steps?actor={id}", null, "InvalidEpisodeSetup", ["actor"], TestContext.CancellationToken);
        }

        async Task<PagedListDto<ViewedStepDto>> GetStepsAsync(string query)
        {
            var page = await GetAsync<PagedListDto<ViewedStepDto>>(host, $"{path}/steps{query}");
            Assert.AreEqual(ended.AllSteps, page.Total);
            return page;
        }
    }

    [TestMethod]
    [DataRow("before=0", "before")]
    [DataRow("before=x", "before")]
    [DataRow("from=1&before=5", "before")]
    [DataRow("actor=enemy", "actor")]
    [DataRow("actor=0", "actor")]
    [DataRow("actor=-1", "actor")]
    [DataRow("actor=1.5", "actor")]
    [DataRow("actor=2147483648", "actor")]
    public async Task RangeOfStepsThatIsNotValidIsRejected(string query, string field)
    {
        await using var host = new SeriesApi();

        foreach (var path in new[] { $"/api/live-runs/{Guid.Empty}", "/api/series/1/recordings/1" })
        {
            await host.AssertInvalidAsync(HttpMethod.Get, $"{path}/steps?{query}", null, [field], TestContext.CancellationToken);
        }
    }

    private async Task<LiveRunDto> PlayAsync(SeriesApi host, string body)
    {
        using var response = await host.SendAsync(HttpMethod.Post, "/api/live-runs", Json(body), TestContext.CancellationToken);
        var text = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
        Assert.IsTrue(response.IsSuccessStatusCode, text);
        var id = JsonSerializer.Deserialize<LiveRunStartedDto>(text, JsonSerializerOptions.Web)!.Id;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);
        limit.CancelAfter(WaitLimit);
        while (true)
        {
            var liveRun = await GetAsync<LiveRunDto>(host, $"/api/live-runs/{id}");
            if (liveRun.State != "Running")
            {
                return liveRun;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(5), limit.Token);
        }
    }

    private async Task<T> GetAsync<T>(SeriesApi host, string path) =>
        JsonSerializer.Deserialize<T>(await host.GetAsync(path, TestContext.CancellationToken), JsonSerializerOptions.Web)!;
}
