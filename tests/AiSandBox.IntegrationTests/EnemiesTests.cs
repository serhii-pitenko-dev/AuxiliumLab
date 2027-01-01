using System.Net;
using System.Text.Json;
using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.IntegrationTests;

/// <summary>Spec 0014 with the real database: what is saved of episodes with enemies, and every way to read it again.</summary>
[TestClass]
[DoNotParallelize]
public sealed class EnemiesTests
{
    /// <summary>
    /// The hero is between two enemies, and its shortest way to the exit has 3 steps:
    /// <code>
    /// 1 . A 2 . E
    /// . . . . . .
    /// </code>
    /// The enemies do not have the first ids.
    /// </summary>
    private const string Map = """
        {"width":6,"height":2,"objects":[{"id":1,"kind":"actor","x":2,"y":1},{"id":2,"kind":"exit","x":5,"y":1},
        {"id":20,"kind":"enemy","x":0,"y":1},{"id":30,"kind":"enemy","x":3,"y":1}]}
        """;

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    private CancellationToken Token => TestContext.CancellationToken;

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    /// <summary>
    /// AC-6 and AC-18. Episode 1: the hero stays, enemy 1 stays, enemy 2 catches. Episode 2: all stay until the turn limit.
    /// Episode 3: the hero passes below enemy 2 to the exit.
    /// </summary>
    [TestMethod]
    public async Task EveryOutcomeIsSavedCountedFilteredAndViewed()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, Token);
        ActorAction[] passes = [ActorAction.DownRight, ActorAction.Right, ActorAction.UpRight];
        scenario.Brain.Plays = (key, step) => (key.Number, step) switch
        {
            (1, 3) => ActorAction.Left,
            (3, _) => passes[step - 1],
            _ => ActorAction.Stay,
        };

        var all = await RunAsync(seed: 1, "{}");
        var caught = await RunAsync(seed: 2, """{"outcome":"Caught"}""");

        // Series, episode, outcome, steps of the hero, all steps, number of the enemy.
        Assert.AreSequenceEqual(
            ["1 1 3 1 3 2", "1 2 2 1 3 -", "1 3 1 3 3 -", "2 1 3 1 3 2", "2 2 2 1 3 -", "2 3 1 3 3 -"],
            await scenario.QueryAsync(
                """
                SELECT concat_ws(' ', series_id, number, outcome, steps, all_steps, coalesce(caught_by::text, '-'))
                FROM simulation.episode_results ORDER BY series_id, number
                """));
        Assert.AreSequenceEqual(
            ["1 1 3", "1 2 3", "1 3 3", "2 1 3"],
            await scenario.QueryAsync(
                "SELECT concat_ws(' ', series_id, number, format_version) FROM simulation.recordings ORDER BY series_id, number"));
        Assert.AreSequenceEqual(
            ["1 2 2", "2 2 2"],
            await scenario.QueryAsync(
                """
                SELECT concat_ws(' ', series_id, format_version,
                    (SELECT count(*) FROM jsonb_array_elements(body -> 'objects') item WHERE item ->> 'kind' = 'enemy'))
                FROM simulation.ready_maps ORDER BY series_id
                """));

        foreach (var id in new[] { all, caught })
        {
            var series = await scenario.GetAsync(id);
            Assert.AreEqual((1, 2, 0), (series.Won, series.Lost, series.Failed));
            Assert.AreEqual(
                new EnemiesDto { Way = null, Value = null, Count = 2, Distance = null, Speed = 3, VisionRadius = 1, Brain = "Random" }, series.Enemies);
            var figures = (await scenario.ReadAsync<SeriesComparisonDto>($"/statistics?seriesId={id}")).Series.Single();
            Assert.AreEqual(1 / 3.0, figures.SuccessRate!.Value, 1e-9);
            Assert.AreSequenceEqual(
                [new LossCountDto("Caught", 1), new LossCountDto("TurnLimitReached", 1)],
                figures.Losses.OrderBy(loss => loss.Outcome, StringComparer.Ordinal));
        }

        var summary = (await scenario.ReadAsync<RecordingListDto>($"/series/{caught}/recordings")).Items.Single();
        Assert.AreEqual(("Caught", 2, 1, 1, 3), (summary.Outcome, summary.CaughtBy!.Value, summary.Turns, summary.Steps, summary.AllSteps));

        var path = $"/series/{caught}/recordings/1";
        var steps = await scenario.ReadAsync<PagedListDto<ViewedStepDto>>($"{path}/steps");
        Assert.AreEqual(3, steps.Total);
        Assert.AreSequenceEqual(
            [(1, 1, 1, "stay"), (2, 1, 20, "stay"), (3, 1, 30, "left")],
            steps.Items.Select(step => (step.Number, step.Turn, step.Actor, step.Action)));
        var last = await scenario.ReadAsync<PagedListDto<ViewedStepDto>>($"{path}/steps?from=3");
        Assert.AreEqual((3, 3), (last.Total, last.Items.Single().Number));
        var ofHero = await scenario.ReadAsync<PagedListDto<ViewedStepDto>>($"{path}/steps?actor=hero");
        Assert.AreEqual((3, 1), (ofHero.Total, ofHero.Items.Single().Number));

        // With radius 1 enemy 2 sees the cells next to it, also that of the hero; enemy 1 only its own corner.
        Assert.AreSequenceEqual(
            ["(20,0,1) (30,3,1) | 0:0-0 0:3-3 1:0-4 | True", "(20,0,1) (30,2,1) | 0:0-0 0:2-2 1:0-3 | True"],
            [await DescribeAsync(0), await DescribeAsync(3)]);
        using var behind = await scenario.Host.Client.GetAsync($"/api{path}/state?step=4", Token);
        Assert.AreEqual(HttpStatusCode.NotFound, behind.StatusCode);

        async Task<string> DescribeAsync(int step)
        {
            var state = await scenario.ReadAsync<ViewedMapDto>($"{path}/state?step={step}");
            var hero = state.Objects.Single(item => item.Kind == "actor");
            Assert.AreEqual((2, 1), (hero.X!.Value, hero.Y!.Value));
            return string.Join(' ', state.Objects.Where(item => item.Kind == "enemy").OrderBy(item => item.Id)
                    .Select(item => $"({item.Id},{item.X},{item.Y})"))
                + " | " + string.Join(' ', state.EnemyView!.Cells.Select(run => $"{run.Y}:{run.From}-{run.To}"))
                + $" | {state.EnemyView.SeesHero}";
        }

        async Task<long> RunAsync(long seed, string recording)
        {
            scenario.Brain.Know(seed, 3);
            var (status, body) = await scenario.PostSeriesAsync(
                $$$"""
                {"episodes":3,"seed":{{{seed}}},"maxTurns":1,"map":{{{Map}}},"recording":{{{recording}}},
                "enemies":{"speed":3,"visionRadius":1,"brain":"Random"}}
                """);
            Assert.AreEqual(HttpStatusCode.Created, status, body);
            var id = JsonElement.Parse(body).GetProperty("id").GetInt64();
            await scenario.WaitForStateAsync(id, "Completed");
            return id;
        }
    }

    /// <summary>
    /// AC-18: a series from a step of a recording has the enemies where they stood. The step that caught the hero is refused,
    /// the last one of a turn limit is not.
    /// </summary>
    [TestMethod]
    public async Task SeriesFromAStepOfARecordingHasTheEnemiesOfThisStep()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, Token);
        scenario.Brain.Plays = (key, step) => (key.SeriesSeed, key.Number, step) switch
        {
            (1, 1, 2) => ActorAction.Right,
            (1, 1, 4) => ActorAction.Left,
            (1, 2, 2) => ActorAction.DownRight,
            (1, 2, 4) => ActorAction.Down,
            _ => ActorAction.Stay,
        };
        scenario.Brain.Know(1, 2);
        var (created, text) = await scenario.PostSeriesAsync(
            $$$"""{"episodes":2,"seed":1,"maxTurns":1,"map":{{{Map}}},"recording":{}}""");
        Assert.AreEqual(HttpStatusCode.Created, created, text);
        await scenario.WaitForStateAsync(1, "Completed");

        // Episode 1: enemy 1 goes right and stays, then enemy 2 catches with the step 4. Episode 2: the limit after step 5.
        Assert.AreSequenceEqual(
            ["1 3 4 2", "2 2 5 -"],
            await scenario.QueryAsync(
                """
                SELECT concat_ws(' ', number, outcome, all_steps, coalesce(caught_by::text, '-'))
                FROM simulation.episode_results ORDER BY number
                """));
        var (refused, problem) = await StartFromAsync(episode: 1, step: 4, seed: 2);
        Assert.AreEqual(HttpStatusCode.BadRequest, refused, problem);
        Assert.IsTrue(JsonElement.Parse(problem).GetProperty("errors").TryGetProperty("startFrom", out _), problem);
        Assert.AreSequenceEqual(["1"], await scenario.QueryAsync("SELECT count(*)::text FROM simulation.series"));
        var (locked, message) = await StartFromAsync(episode: 1, step: 3, seed: 2, ",\"enemies\":{\"count\":2}");
        Assert.AreEqual(HttpStatusCode.BadRequest, locked, message);

        await AssertStartsWithAsync(episode: 1, step: 3, seed: 3, "(20,1,1) (30,3,1)");
        await AssertStartsWithAsync(episode: 2, step: 5, seed: 4, "(20,1,0) (30,3,0)");

        async Task AssertStartsWithAsync(int episode, int step, long seed, string enemies)
        {
            var (status, body) = await StartFromAsync(episode, step, seed);
            Assert.AreEqual(HttpStatusCode.Created, status, body);
            var series = await scenario.WaitForStateAsync(JsonElement.Parse(body).GetProperty("id").GetInt64(), "Completed");
            Assert.AreEqual(new MapSourceDto("Recording", 1, episode, step), series.MapSource);
            Assert.AreEqual((2, null), (series.Enemies.Count, series.Enemies.Distance));
            var state = await scenario.ReadAsync<ViewedMapDto>($"/series/{series.Id}/recordings/1/state?step=0");
            Assert.AreEqual(enemies, string.Join(' ', state.Objects.Where(item => item.Kind == "enemy")
                .OrderBy(item => item.Id).Select(item => $"({item.Id},{item.X},{item.Y})")));
        }

        Task<(HttpStatusCode Status, string Body)> StartFromAsync(int episode, int step, long seed, string more = "")
        {
            scenario.Brain.Know(seed, 1);
            return scenario.PostSeriesAsync(
                $$$"""
                {"episodes":1,"seed":{{{seed}}},"maxTurns":1,"recording":{},
                "startFrom":{"seriesId":1,"episode":{{{episode}}},"step":{{{step}}}}{{{more}}}}
                """);
        }
    }

    /// <summary>
    /// The real brains of both sides. A series that was stopped, and goes on after a restart of Host, has the results and
    /// recordings of one that ran through, so all settings of the enemies come back from the database.
    /// </summary>
    [TestMethod]
    [DataRow("GoRight", "Chaser")]
    [DataRow("Random", "Random")]
    public async Task ResumedSeriesPlaysAsIfItHadNeverStopped(string hero, string enemies)
    {
        const int episodes = 12;
        var start = new StartSeriesDto
        {
            Episodes = episodes,
            Seed = 77,
            Threads = 1,
            Width = 14,
            Height = 9,
            MaxTurns = 60,
            Brain = hero,
            Enemies = new EnemySettingsDto { Count = 5, Distance = 4, Speed = 3, VisionRadius = 7, Brain = enemies },
            Recording = new RecordingSettingsDto(),
        };
        await using var scenario = await SeriesScenario.StartAsync(server, Token);
        var whole = await scenario.RunSeriesAsync(start);
        scenario.Brain.Holds = key => key.Number > 4;
        var id = (await scenario.StartSeriesAsync(start)).Id;
        await scenario.Host.WaitForSeriesAsync(id, series => series.Done == 4, Token);
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{id}/stop"));
        await scenario.RestartAsync();
        scenario.Brain.Release();

        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{id}/resume"));
        var resumed = await scenario.WaitForStateAsync(id, "Completed");

        var expected = new EnemiesDto { Way = "FixedNumber", Value = null, Count = 5, Distance = 4, Speed = 3, VisionRadius = 7, Brain = enemies };
        Assert.AreEqual((expected, expected), (whole.Enemies, resumed.Enemies));
        Assert.AreEqual((whole.Won, whole.Lost, episodes), (resumed.Won, resumed.Lost, resumed.Recordings));
        var results = await ReadAsync(whole.Id, "to_jsonb(item) - 'series_id'", "episode_results");
        Assert.HasCount(episodes, results);
        Assert.AreSequenceEqual(results, await ReadAsync(id, "to_jsonb(item) - 'series_id'", "episode_results"));
        Assert.AreSequenceEqual(
            await ReadAsync(whole.Id, "body", "recordings"), await ReadAsync(id, "body", "recordings"));

        // The numbers of a result are those of its recording, and the catcher stands on the hero.
        var catches = 0;
        foreach (var item in (await scenario.ReadAsync<RecordingListDto>($"/series/{id}/recordings")).Items)
        {
            var body = (await scenario.ReadAsync<RecordingDto>($"/series/{id}/recordings/{item.Episode}")).Body;
            Assert.AreSequenceEqual(Enumerable.Range(1, item.AllSteps), body.Steps.Select(step => step.Number));
            Assert.AreEqual(item.Steps, body.Steps.Count(step => step.Actor == 1));
            Assert.AreEqual(item.BlockedSteps, body.Steps.Count(step => step.Actor == 1 && step.Result == "blocked"));
            var objects = body.InitialState.Objects!.ToDictionary(cell => cell!.Id!.Value, cell => cell!);
            foreach (var change in body.Steps.SelectMany(step => step.Changes))
            {
                objects[change.Id] = objects[change.Id] with { X = change.X, Y = change.Y };
            }

            var foes = objects.Values.Where(cell => cell.Kind == "enemy").OrderBy(cell => cell.Id).ToList();
            Assert.HasCount(5, foes);
            var onHero = foes.FindIndex(cell => (cell.X, cell.Y) == (objects[1].X, objects[1].Y)) + 1;
            Assert.AreEqual(item.CaughtBy ?? 0, onHero, $"Episode {item.Episode}");
            Assert.AreEqual(item.Outcome == "Caught", item.CaughtBy is not null);
            catches += item.CaughtBy is null ? 0 : 1;
        }

        Assert.IsGreaterThan(0, catches);

        Task<string[]> ReadAsync(long series, string value, string table) => scenario.QueryAsync(
            $"SELECT ({value})::text FROM simulation.{table} item WHERE series_id = {series} ORDER BY number");
    }

    /// <summary>AC-21: both sides of a preset and of a saved live run come back after a restart of Host.</summary>
    [TestMethod]
    public async Task PresetAndSavedLiveRunKeepBothSides()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, Token);
        var enemies = new EnemySettingsDto { Count = 3, Distance = 2, Speed = 1, VisionRadius = -1, Brain = "Chaser" };
        var expected = new EnemiesDto { Way = "FixedNumber", Value = null, Count = 3, Distance = 2, Speed = 1, VisionRadius = -1, Brain = "Chaser" };
        var preset = await scenario.PostAsync("/presets", new SavePresetDto { Name = "both", Brain = "GoRight", Enemies = enemies });
        Assert.IsTrue(preset.Code is null, preset.Text);

        // AC-3: every limit itself is accepted for a preset too, on a map with room for it.
        EnemiesDto[] limits =
        [
            new() { Way = "FixedNumber", Value = null, Count = 1, Distance = 100, Speed = 10, VisionRadius = 100, Brain = "Chaser" },
            new() { Way = "FixedNumber", Value = null, Count = 50, Distance = 1, Speed = 1, VisionRadius = -1, Brain = "Random" },
        ];
        foreach (var limit in limits)
        {
            var answer = await scenario.PostAsync("/presets", new SavePresetDto
            {
                Name = $"limit {limit.Count}",
                Width = 150,
                Height = 100,
                Enemies = new EnemySettingsDto
                {
                    Count = limit.Count, Distance = limit.Distance, Speed = limit.Speed,
                    VisionRadius = limit.VisionRadius, Brain = limit.Brain,
                },
            });
            Assert.IsTrue(answer.Code is null, answer.Text);
        }

        scenario.Brain.Know(5, 1);
        var (status, text, _) = await scenario.PostAsync(
            "/live-runs", new StartLiveRunDto { Seed = 5, Brain = "GoRight", Enemies = enemies });
        Assert.AreEqual(HttpStatusCode.Created, status, text);
        var path = $"/live-runs/{JsonElement.Parse(text).GetProperty("id").GetString()}";
        LiveRunDto? liveRun = null;
        await SeriesHost.WaitUntilAsync(
            async () =>
            {
                liveRun = await scenario.ReadAsync<LiveRunDto>(path);
                return (liveRun.State == "Completed", $"Last seen: {liveRun}");
            },
            Token);
        var played = await scenario.ReadAsync<JsonElement>($"{path}/steps");
        var saved = await scenario.PostAsync($"{path}/save");
        Assert.AreEqual(HttpStatusCode.Created, saved.Status, saved.Text);
        var id = JsonElement.Parse(saved.Text).GetProperty("id").GetInt64();
        await scenario.WaitForStateAsync(id, "Completed");
        await scenario.RestartAsync();

        var presets = await scenario.ReadAsync<PresetDto[]>("/presets");
        Assert.AreSequenceEqual(
            limits,
            presets.Where(item => item.Name.StartsWith("limit", StringComparison.Ordinal))
                .Select(item => item.Enemies).OrderBy(item => item.Count));
        var kept = presets.Single(item => item.Name == "both");
        Assert.AreEqual(("GoRight", expected), (kept.Brain, kept.Enemies));
        var series = await scenario.GetAsync(id);
        Assert.AreEqual(("GoRight", expected), (series.Brain, series.Enemies));
        var summary = (await scenario.ReadAsync<RecordingListDto>($"/series/{id}/recordings")).Items.Single();
        Assert.AreEqual(
            (liveRun!.Outcome, liveRun.CaughtBy, liveRun.Steps, liveRun.AllSteps),
            (summary.Outcome, summary.CaughtBy, summary.Steps, summary.AllSteps));
        Assert.IsTrue(JsonElement.DeepEquals(
            played, await scenario.ReadAsync<JsonElement>($"/series/{id}/recordings/1/steps")));
    }
}
