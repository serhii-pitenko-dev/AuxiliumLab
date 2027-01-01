using System.Net;
using System.Text.Json;
using AiSandBox.Api.Dtos;
using Serilog.Events;

namespace AiSandBox.IntegrationTests;

/// <summary>A live run next to the series, and its save as a series of its own.</summary>
[TestClass]
[DoNotParallelize]
public sealed class LiveRunTests
{
    /// <summary>With this seed the episode needs several pieces of 100 steps.</summary>
    private static readonly StartLiveRunDto LongRun = new()
    {
        Width = 14,
        Height = 11,
        BlockSharePercent = 15,
        MaxTurns = 90,
        ActorSpeed = 4,
        VisionRadius = 7,
        Seed = 5,
    };

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    [TestMethod]
    public async Task SavedLiveRunIsOneSeriesWhoseRecordingHasTheSameSteps()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var liveRun = await PlayAsync(scenario, LongRun);
        Assert.IsGreaterThan(200, liveRun.Steps);
        Assert.AreEqual(7, liveRun.VisionRadius);
        var played = await ReadEpisodeAsync(scenario, $"/live-runs/{liveRun.Id}", liveRun.Steps);

        // Twice: the series of the first time is cancelled, so the second time needs a new one.
        var ids = new List<long>();
        for (var time = 0; time < 2; time++)
        {
            var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => SaveAsync(scenario, liveRun.Id)));
            var saved = answers.Select(answer => answer.Series).Distinct().Single()!;
            Assert.AreSequenceEqual(
                [HttpStatusCode.Created, .. Enumerable.Repeat(HttpStatusCode.OK, 7)],
                answers.Select(answer => answer.Status).OrderDescending());
            Assert.AreEqual(liveRun.Seed, saved.Seed);
            Assert.DoesNotContain(saved.Id, ids);
            ids.Add(saved.Id);

            var series = await scenario.WaitForStateAsync(saved.Id, "Completed");
            Assert.AreEqual(
                (1, 14, 11, (int?)15, 90, 4, 7, "Random", 5L, new MapSourceDto(MapSourceDto.Generated)),
                (series.Episodes, series.Width, series.Height, series.BlockSharePercent, series.MaxTurns, series.ActorSpeed,
                    series.VisionRadius, series.Brain, series.Seed, series.MapSource));
            Assert.AreEqual((new RecordingSettingsDto { Maximum = 1, WithProbabilities = true }, 1), (series.Recording, series.Recordings));

            // Once more after it has run.
            Assert.AreEqual((HttpStatusCode.OK, saved), await SaveAsync(scenario, liveRun.Id));
            Assert.AreSequenceEqual(["1"], await scenario.QueryAsync("SELECT count(*)::text FROM simulation.series"));

            var recording = $"/series/{saved.Id}/recordings/1";
            Assert.AreSequenceEqual(played, await ReadEpisodeAsync(scenario, recording, liveRun.Steps));
            var summary = (await scenario.ReadAsync<RecordingListDto>($"/series/{saved.Id}/recordings")).Items.Single();
            Assert.AreEqual(
                (liveRun.Outcome, liveRun.Turns, liveRun.Steps), (summary.Outcome, summary.Turns, summary.Steps));

            Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Delete, $"/{saved.Id}"));
        }

        Assert.HasCount(2, GetMessages(scenario, liveRun.Id).Where(entry => entry.Contains(" saved as ")));
    }

    /// <summary>
    /// Spec 0021, AC-15 and AC-33: a saved live run keeps the way and the value, also over a restart. A run with its settings and
    /// its seed, as "Start similar" sends them, has the same first map.
    /// </summary>
    [TestMethod]
    [DataRow("FixedNumber", null, 3, 3)]
    [DataRow("PercentOfCells", "3", null, 12)]
    [DataRow("Per10x10ByArea", "3", null, 12)]
    [DataRow("Per10x10BySide", "3", null, 6)]
    [DataRow("Per10x10BySide", "0", null, 0)]
    public async Task RepeatedSavedRunHasItsEnemiesAndItsFirstMap(string way, string? value, int? count, int expected)
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        decimal? number = value is null ? null : decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        var first = await PlayAsync(scenario, new StartLiveRunDto
        {
            Width = 20, Height = 20, BlockSharePercent = 13, MaxTurns = 4, ActorSpeed = 2, VisionRadius = 7, Seed = long.MinValue,
            Enemies = new EnemySettingsDto { Way = way, Value = number, Count = count, Distance = 3, Speed = 1, VisionRadius = 4, Brain = "Random" },
        });
        Assert.AreEqual((way, number, expected), (first.Enemies.Way, first.Enemies.Value, first.Enemies.Count));
        var map = await ReadMapAsync($"/live-runs/{first.Id}");
        var id = (await SaveAsync(scenario, first.Id)).Series!.Id;
        await scenario.WaitForStateAsync(id, "Completed");
        await scenario.RestartAsync();

        var saved = await scenario.GetAsync(id);
        Assert.AreEqual(first.Enemies, saved.Enemies);
        Assert.AreEqual(map, await ReadMapAsync($"/series/{id}/recordings/1"));
        var again = await PlayAsync(scenario, new StartLiveRunDto
        {
            Width = saved.Width, Height = saved.Height, BlockSharePercent = saved.BlockSharePercent, MaxTurns = saved.MaxTurns,
            ActorSpeed = saved.ActorSpeed, VisionRadius = saved.VisionRadius, Brain = saved.Brain, Seed = saved.Seed,
            Enemies = new EnemySettingsDto
            {
                Way = saved.Enemies.Way, Value = saved.Enemies.Value, Count = way == "FixedNumber" ? saved.Enemies.Count : null,
                Distance = saved.Enemies.Distance, Speed = saved.Enemies.Speed, VisionRadius = saved.Enemies.VisionRadius,
                Brain = saved.Enemies.Brain,
            },
        });

        Assert.AreEqual(map, await ReadMapAsync($"/live-runs/{again.Id}"));
        Assert.HasCount(expected, JsonElement.Parse(map).GetProperty("objects").EnumerateArray()
            .Where(item => item.GetProperty("kind").GetString() == "enemy"));

        async Task<string> ReadMapAsync(string path) => (await scenario.ReadAsync<JsonElement>($"{path}/state?step=0")).GetRawText();
    }

    /// <summary>Whichever is first: a series that was made is whole, and a refused save has made none.</summary>
    [TestMethod]
    public async Task CancelDuringASaveLeavesAWholeSeriesOrNone()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var saved = new List<long>();
        for (var round = 0; round < 20; round++)
        {
            var liveRun = await PlayAsync(scenario, new StartLiveRunDto { Seed = 100 + round, MaxTurns = 3 });
            using var start = new Barrier(2);
            var cancel = Task.Run(async () =>
            {
                start.SignalAndWait(TestContext.CancellationToken);
                using var response = await scenario.Host.Client.DeleteAsync(
                    $"/api/live-runs/{liveRun.Id}", TestContext.CancellationToken);
                return response.StatusCode;
            });
            var save = Task.Run(() =>
            {
                start.SignalAndWait(TestContext.CancellationToken);
                return scenario.PostAsync($"/live-runs/{liveRun.Id}/save");
            });

            var limit = TimeSpan.FromSeconds(30);
            var (status, text, code) = await save.WaitAsync(limit, TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.NoContent, await cancel.WaitAsync(limit, TestContext.CancellationToken));
            using var current = await scenario.Host.Client.GetAsync("/api/live-runs/current", TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.NoContent, current.StatusCode);
            if (status == HttpStatusCode.Created)
            {
                saved.Insert(0, JsonSerializer.Deserialize<SeriesStartedDto>(text, JsonSerializerOptions.Web)!.Id);
                var series = await scenario.WaitForStateAsync(saved[0], "Completed");
                Assert.AreEqual((liveRun.Seed, 1, 1), (series.Seed, series.Done, series.Recordings));
            }
            else
            {
                Assert.AreEqual((HttpStatusCode.NotFound, "LiveRunNotFound"), (status, code));
            }

            var list = await scenario.ReadAsync<PagedListDto<SeriesDto>>("/series?origin=LiveRun&take=100");
            Assert.AreSequenceEqual(saved, list.Items.Select(series => series.Id));
        }
    }

    /// <summary>The key of the save has a colon, so nobody else can take or guess it.</summary>
    [TestMethod]
    public async Task SeriesWithTheIdOfTheLiveRunAsItsKeyIsNeverTheAnswer()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var liveRun = await PlayAsync(scenario, new StartLiveRunDto { Seed = 3 });
        var other = new StartSeriesDto { Episodes = 1, Seed = 8 };
        scenario.Brain.Know(8, 1);
        var (status, text, _) = await scenario.PostAsync("/series", other, $"{liveRun.Id}");
        Assert.AreEqual(HttpStatusCode.Created, status);
        var stranger = JsonSerializer.Deserialize<SeriesStartedDto>(text, JsonSerializerOptions.Web)!;
        Assert.AreEqual(
            (HttpStatusCode.BadRequest, "ValidationFailed"), await SendAsync($"live:{liveRun.Id}"));

        var (saveStatus, saved) = await SaveAsync(scenario, liveRun.Id);

        Assert.AreEqual(HttpStatusCode.Created, saveStatus);
        Assert.AreNotEqual(stranger.Id, saved!.Id);
        Assert.AreEqual(3, saved.Seed);
        Assert.AreEqual((HttpStatusCode.OK, null), await SendAsync($"{liveRun.Id}"));
        Assert.AreEqual((HttpStatusCode.OK, saved), await SaveAsync(scenario, liveRun.Id));
        Assert.AreSequenceEqual(["2"], await scenario.QueryAsync("SELECT count(*)::text FROM simulation.series"));

        async Task<(HttpStatusCode Status, string? Code)> SendAsync(string key)
        {
            var answer = await scenario.PostAsync("/series", other, key);
            return (answer.Status, answer.Code);
        }
    }

    [TestMethod]
    public async Task SaveBeforeTheWorkerIsReadyCreatesNothingAndWorksLater()
    {
        var database = await server.CreateMigratedDatabaseAsync(TestContext.CancellationToken);
        await using var blocker = await TestTransaction.BeginAsync(
            database, "LOCK TABLE simulation.series IN ACCESS EXCLUSIVE MODE", TestContext.CancellationToken);
        await using var scenario = SeriesScenario.StartWithoutWaiting(database, TestContext.CancellationToken);

        // The worker looks for interrupted series and waits there.
        await scenario.WaitForBlockedAsync("simulation.series");
        var liveRun = await PlayAsync(scenario, new StartLiveRunDto { Seed = 3 });
        var refused = await scenario.PostAsync($"/live-runs/{liveRun.Id}/save");
        Assert.AreEqual((HttpStatusCode.ServiceUnavailable, "DatabaseNotReady"), (refused.Status, refused.Code));

        await blocker.RollbackAsync(TestContext.CancellationToken);
        await scenario.Host.WaitUntilReadyAsync(TestContext.CancellationToken);
        Assert.AreSequenceEqual(["0"], await scenario.QueryAsync("SELECT count(*)::text FROM simulation.series"));
        var (status, saved) = await SaveAsync(scenario, liveRun.Id);
        Assert.AreEqual(HttpStatusCode.Created, status);
        Assert.AreEqual(1, (await scenario.WaitForStateAsync(saved!.Id, "Completed")).Recordings);
    }

    [TestMethod]
    public async Task LiveRunEndsWhileASeriesIsHeldBackAndDoesNotChangeIt()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var series = await scenario.BringToAsync("Running");
        var before = await scenario.GetSnapshotAsync(series.Id);
        var started = scenario.Brain.Started.Count;

        var liveRun = await PlayAsync(scenario, LongRun);

        Assert.AreEqual("Completed", liveRun.State);
        Assert.AreSequenceEqual(before, await scenario.GetSnapshotAsync(series.Id));
        Assert.HasCount(started + 1, scenario.Brain.Started);
        Assert.AreEqual("Running", (await scenario.GetAsync(series.Id)).State);
        scenario.Brain.Release();
        await scenario.WaitForStateAsync(series.Id, "Completed");
        Assert.AreSequenceEqual(["1"], await scenario.QueryAsync("SELECT count(*)::text FROM simulation.series"));
    }

    [TestMethod]
    public async Task EveryLineOfALiveRunHasItsId()
    {
        await using var scenario = await SeriesScenario.StartAsync(
            server,
            TestContext.CancellationToken,
            new Dictionary<string, string?> { ["Serilog:MinimumLevel:Override:AiSandBox"] = "Debug" });
        var before = GetOwnEvents().Count;

        // The worker has nothing to do, so between the two moments all lines of the contexts are those of the live runs.
        var first = await PlayAsync(scenario, LongRun);
        var middle = GetOwnEvents().Count;
        var second = await PlayAsync(scenario, LongRun with { Seed = 6 });
        var after = GetOwnEvents();

        AssertRun(first, after[before..middle]);
        AssertRun(second, after[middle..]);

        // The save belongs to the live run, the run of the series that it creates does not.
        var (_, saved) = await SaveAsync(scenario, second.Id);
        await scenario.WaitForStateAsync(saved!.Id, "Completed");
        var ofSeries = GetOwnEvents().Skip(after.Count).ToArray();
        Assert.AreSequenceEqual(
            [$"Live run {second.Id} saved as series {saved.Id}"],
            ofSeries.Where(entry => entry.MessageTemplate.Text.StartsWith("Live run", StringComparison.Ordinal)).Select(Render));
        var episode = ofSeries.Where(entry => entry.Properties.ContainsKey("EpisodeNumber")).ToArray();
        Assert.IsNotEmpty(episode);
        Assert.IsFalse(episode.Any(entry => entry.Properties.ContainsKey("LiveRunId")));

        void AssertRun(LiveRunDto liveRun, IReadOnlyList<LogEvent> events)
        {
            Assert.IsTrue(
                events.All(entry => entry.Properties.TryGetValue("LiveRunId", out var id) && $"{id}" == $"{liveRun.Id}"),
                string.Join(Environment.NewLine, events.Select(entry => $"{Render(entry)} {string.Join(' ', entry.Properties)}")));
            Assert.Contains(entry => entry.Level == LogEventLevel.Debug, events);
            var messages = events.Where(entry => entry.Level == LogEventLevel.Information).Select(Render).ToArray();
            Assert.HasCount(2, messages);
            Assert.StartsWith($"Live run {liveRun.Id} started: settings ", messages[0]);
            Assert.EndsWith($", seed {liveRun.Seed}", messages[0]);
            Assert.AreEqual(
                $"Live run {liveRun.Id} completed: {liveRun.Outcome}, {liveRun.Turns} turns, {liveRun.Steps} steps, "
                + $"{liveRun.AllSteps} of all actors",
                messages[1]);
        }

        List<LogEvent> GetOwnEvents() =>
        [
            .. scenario.Events.Where(entry =>
                $"{entry.Properties.GetValueOrDefault("SourceContext")}".Trim('"') is var source
                && (source.StartsWith("AiSandBox.Simulation", StringComparison.Ordinal)
                    || source.StartsWith("AiSandBox.Decision", StringComparison.Ordinal))),
        ];
    }

    /// <summary>Starts a live run and waits for its end.</summary>
    private async Task<LiveRunDto> PlayAsync(SeriesScenario scenario, StartLiveRunDto settings)
    {
        scenario.Brain.Know(settings.Seed!.Value, 1);
        var (status, text, _) = await scenario.PostAsync("/live-runs", settings);
        Assert.AreEqual(HttpStatusCode.Created, status, text);
        var id = JsonSerializer.Deserialize<LiveRunStartedDto>(text, JsonSerializerOptions.Web)!.Id;
        LiveRunDto? liveRun = null;
        await SeriesHost.WaitUntilAsync(
            async () =>
            {
                liveRun = await scenario.ReadAsync<LiveRunDto>($"/live-runs/{id}");
                return (liveRun.State != "Running", $"Last seen: {liveRun}");
            },
            TestContext.CancellationToken);
        Assert.AreEqual("Completed", liveRun!.State);
        return liveRun;
    }

    private static async Task<(HttpStatusCode Status, SeriesStartedDto? Series)> SaveAsync(SeriesScenario scenario, Guid id)
    {
        var (status, text, code) = await scenario.PostAsync($"/live-runs/{id}/save");
        Assert.IsNull(code, text);
        return (status, JsonSerializer.Deserialize<SeriesStartedDto>(text, JsonSerializerOptions.Web));
    }

    /// <summary>All steps in their pieces and some states, as the API writes them.</summary>
    private static async Task<List<string>> ReadEpisodeAsync(SeriesScenario scenario, string path, int steps)
    {
        var answers = new List<string>();
        for (var from = 1; from <= steps; from += 100)
        {
            answers.Add((await scenario.ReadAsync<JsonElement>($"{path}/steps?from={from}")).GetRawText());
        }

        Assert.AreEqual(
            steps, answers.Sum(answer => JsonElement.Parse(answer).GetProperty("items").GetArrayLength()));
        foreach (var step in new[] { 0, 1, steps / 2, steps })
        {
            answers.Add((await scenario.ReadAsync<JsonElement>($"{path}/state?step={step}")).GetRawText());
        }

        return answers;
    }

    private static IEnumerable<string> GetMessages(SeriesScenario scenario, Guid id) =>
        scenario.Events.Select(Render).Where(text => text.Contains($"Live run {id}", StringComparison.Ordinal));

    private static string Render(LogEvent entry) => entry.RenderMessage(System.Globalization.CultureInfo.InvariantCulture);
}
