using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// Series, live runs and presets with a trained model, through the API and with the real database, the real brain and a real
/// ONNX file. Only the training is not real: its trainer is in memory and always returns this file.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class TrainedModelTests
{
    private const string Brain = "TrainedModel";

    /// <summary>Of the file.</summary>
    private const int Radius = 3;

    /// <summary>What the deletion of a training waits for, and what a start waits for.</summary>
    private const string DeletionLock = "FOR UPDATE";
    private const string StartLock = "FOR KEY SHARE";

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    /// <summary>
    /// Spec 0021, AC-19 to AC-22: whole series with scripted steps. The hero plays with a model that knows no enemies, or without one.
    /// <code>
    /// 1 . A 2 . E      1 2 E . . A #
    /// . . . . . .      # . . . . . .
    /// </code>
    /// </summary>
    [TestMethod]
    public async Task CollisionsOfScriptedEpisodesAreThoseCountedByHand()
    {
        const string lane = """
            {"width":6,"height":2,"objects":[{"id":1,"kind":"actor","x":2,"y":1},{"id":2,"kind":"exit","x":5,"y":1},
            {"id":20,"kind":"enemy","x":0,"y":1},{"id":30,"kind":"enemy","x":3,"y":1}]}
            """;
        const string corner = """
            {"width":7,"height":2,"objects":[{"id":1,"kind":"actor","x":5,"y":1},{"id":2,"kind":"exit","x":2,"y":1},
            {"id":3,"kind":"block","x":6,"y":1},{"id":4,"kind":"block","x":0,"y":0},
            {"id":20,"kind":"enemy","x":0,"y":1},{"id":30,"kind":"enemy","x":1,"y":1}]}
            """;
        await using var scenario = await StartAsync();
        var model = await TrainAsync(scenario, "Blind for enemies");
        scenario.Brain.Plays = (key, step) => (key.SeriesSeed, key.Number, step) switch
        {
            // Into an enemy that it sees.
            (31 or 32, 1, 1) => ActorAction.Right,

            // Down, and from there into one that is a diagonal step away: further than its radius of 1.
            (32, 2, 1) => ActorAction.Down,
            (32, 2, 2) => ActorAction.UpRight,

            // The hero stays, the first enemy too, and the second one comes.
            (32, 3, 3) => ActorAction.Left,

            // The hero: block, edge, stays. The first enemy: other enemy, block, edge, free cell, exit. The second one stays.
            (33, 1, 1) => ActorAction.Right,
            (33, 1, 2) => ActorAction.Up,
            (33, 1, 4) => ActorAction.Right,
            (33, 1, 5) => ActorAction.Down,
            (33, 1, 6) => ActorAction.Up,
            (33, 1, 7) => ActorAction.DownRight,
            (33, 1, 8) => ActorAction.UpRight,
            _ => ActorAction.Stay,
        };

        var ofModel = await PlayAsync(31, 1, lane, $"\"brain\":\"{Brain}\",\"modelId\":{model}");
        Assert.AreEqual((new CountedShareDto(0, 1), new CountedShareDto(1, 1)), (ofModel.BlockedSteps, ofModel.WalkedIntoEnemy));
        Assert.IsNull(ofModel.EnemiesInEachOthersWay!.Value, "No enemy had a turn.");

        var caught = await PlayAsync(32, 3, lane, "\"brain\":\"Random\",\"visionRadius\":1");
        Assert.AreEqual(3, caught.Losses.Single(loss => loss.Outcome == "Caught").Episodes);
        Assert.AreEqual((new CountedShareDto(0, 4), new CountedShareDto(1, 3)), (caught.BlockedSteps, caught.WalkedIntoEnemy));

        var blocked = await PlayAsync(33, 1, corner, "\"brain\":\"Random\",\"visionRadius\":-1");
        Assert.AreEqual((new CountedShareDto(2, 3), new CountedShareDto(1, 6)), (blocked.BlockedSteps, blocked.EnemiesInEachOthersWay));
        Assert.AreEqual((0, null), (blocked.Series.Won, blocked.WalkedIntoEnemy!.Value), "Nobody was caught.");

        async Task<SeriesFiguresDto> PlayAsync(long seed, int episodes, string map, string hero)
        {
            scenario.Brain.Know(seed, episodes);
            var (status, body) = await scenario.PostSeriesAsync(
                $$$"""
                {"episodes":{{{episodes}}},"seed":{{{seed}}},"maxTurns":1,"map":{{{map}}},{{{hero}}},
                "enemies":{"speed":5,"visionRadius":1,"brain":"Random"}}
                """);
            Assert.AreEqual(HttpStatusCode.Created, status, body);
            var id = JsonElement.Parse(body).GetProperty("id").GetInt64();
            await scenario.WaitForStateAsync(id, "Completed");
            return (await scenario.ReadAsync<SeriesComparisonDto>($"/statistics?seriesId={id}")).Series.Single();
        }
    }

    [TestMethod]
    public async Task ModelPlaysUntilItIsDeletedAndLeavesItsName()
    {
        await using var scenario = await StartAsync();
        var model = await TrainAsync(scenario, "Mine");
        Assert.AreEqual(
            new ModelDto(model, "Mine", ActorSides.Hero, Radius, SeesEnemies: false, TrainingFailed: false),
            Assert.ContainsSingle(await scenario.ReadAsync<ModelDto[]>("/models")));

        var preset = Read<PresetDto>(await scenario.PostAsync(
            "/presets", new SavePresetDto { Name = "with model", Brain = Brain, ModelId = model }));
        Assert.AreEqual((Radius, model, "Mine"), (preset.VisionRadius, preset.ModelId, preset.ModelName));
        scenario.Brain.Know(seriesSeed: 9, episodes: 1);
        var liveRun = Read<LiveRunStartedDto>(await scenario.PostAsync(
            "/live-runs", new StartLiveRunDto { Brain = Brain, ModelId = model, Seed = 9 }));
        await WaitForLiveRunAsync(scenario, liveRun.Id);
        var saved = Read<SeriesStartedDto>(await scenario.PostAsync($"/live-runs/{liveRun.Id}/save"));
        var series = await scenario.WaitForStateAsync(saved.Id, "Completed");
        Assert.AreEqual(
            (Brain, Radius, model, "Mine", false),
            (series.Brain, series.VisionRadius, series.ModelId, series.ModelName, series.ModelDeleted));

        // The same episode in both.
        var played = await scenario.ReadAsync<LiveRunDto>($"/live-runs/{liveRun.Id}");
        var recorded = await scenario.ReadAsync<JsonElement>($"/series/{saved.Id}/recordings/1");
        Assert.AreEqual(played.Steps, recorded.GetProperty("body").GetProperty("steps").GetArrayLength());

        using (var refused = await DeleteTrainingAsync(scenario, model))
        {
            Assert.AreEqual(HttpStatusCode.Conflict, refused.StatusCode);
            var problem = await refused.Content.ReadFromJsonAsync<JsonElement>(TestContext.CancellationToken);
            Assert.AreEqual(
                ("ModelInUse", "[]", """["with model"]"""),
                (problem.GetProperty("code").GetString(), problem.GetProperty("seriesIds").GetRawText(),
                    problem.GetProperty("presetNames").GetRawText()));
        }

        using var renamed = await scenario.Host.Client.PutAsJsonAsync(
            $"/api/trainings/{model}/name", new RenameTrainingDto { Name = "Yours" }, TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.NoContent, renamed.StatusCode);
        Assert.AreEqual(
            "Yours", (await scenario.ReadAsync<PresetDto[]>("/presets")).Single(item => item.Id == preset.Id).ModelName);
        using (await scenario.Host.Client.DeleteAsync($"/api/presets/{preset.Id}", TestContext.CancellationToken))
        using (var deleted = await DeleteTrainingAsync(scenario, model))
        {
            Assert.AreEqual(HttpStatusCode.NoContent, deleted.StatusCode);
        }

        series = await scenario.GetAsync(saved.Id);
        Assert.AreEqual((model, "Yours", true), (series.ModelId, series.ModelName, series.ModelDeleted));
        Assert.IsTrue((await scenario.ReadAsync<LiveRunDto>("/live-runs/current")).ModelDeleted);
        var again = await scenario.PostAsync($"/live-runs/{liveRun.Id}/save");
        Assert.AreEqual(HttpStatusCode.OK, again.Status, "It was saved before.");
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Delete, $"/{saved.Id}"));
        again = await scenario.PostAsync($"/live-runs/{liveRun.Id}/save");
        Assert.AreEqual((HttpStatusCode.Conflict, "ModelDeleted"), (again.Status, again.Code));
    }

    /// <summary>
    /// The first series waits behind a held one, then all of them end in their ways. The live run plays during the deletion.
    /// </summary>
    [TestMethod]
    public async Task EndedSeriesAreReadAsBeforeAfterTheDeletion()
    {
        const long failing = 21;
        const long live = 22;
        await using var scenario = await StartAsync();
        var model = await TrainAsync(scenario, "Mine");
        var settings = new StartSeriesDto
        {
            Episodes = 3, Brain = Brain, ModelId = model, MaxTurns = 30, Threads = 1, Recording = new RecordingSettingsDto(),
        };
        scenario.Brain.Holds = key => key.SeriesSeed is not (20 or failing);
        scenario.Brain.Fails = key => key is { SeriesSeed: failing, Number: > 1 } ? new InvalidOperationException("planned") : null;
        var first = await scenario.StartSeriesAsync(1);
        var completed = (await scenario.StartSeriesAsync(settings with { Seed = 20 })).Id;
        var failed = (await scenario.StartSeriesAsync(settings with { Seed = failing, Episodes = 30 })).Id;
        Assert.AreEqual("Queued", (await scenario.GetAsync(completed)).State);
        await AssertInUseAsync($"[{completed},{failed}]");

        scenario.Brain.Release(key => key.SeriesSeed == live);
        await scenario.WaitForStateAsync(first.Id, "Completed");
        await scenario.WaitForStateAsync(completed, "Completed");
        await scenario.WaitForStateAsync(failed, "Failed");
        using (await scenario.Host.Client.PutAsJsonAsync(
            $"/api/trainings/{model}/name", new RenameTrainingDto { Name = "Yours" }, TestContext.CancellationToken))
        {
        }

        string[] paths =
        [
            $"/series/{completed}", $"/series/{failed}", $"/statistics?seriesId={completed}", $"/series/{completed}/recordings",
            $"/series/{failed}/recordings", $"/series/{completed}/recordings/1", $"/series/{failed}/recordings/1",
        ];
        var before = await ReadAllAsync();
        scenario.Brain.Know(live, 1);
        var liveRun = Read<LiveRunStartedDto>(await scenario.PostAsync(
            "/live-runs", new StartLiveRunDto { Brain = Brain, ModelId = model, Seed = live, MaxTurns = 30 }));
        await SeriesHost.WaitUntilAsync(
            () => Task.FromResult((scenario.Brain.Started[^1].SeriesSeed == live, "The live run does not play.")),
            TestContext.CancellationToken);

        using (var deleted = await DeleteTrainingAsync(scenario, model))
        {
            Assert.AreEqual(HttpStatusCode.NoContent, deleted.StatusCode);
        }

        Assert.AreEqual("Running", (await scenario.ReadAsync<LiveRunDto>($"/live-runs/{liveRun.Id}")).State);
        scenario.Brain.Release();
        var ended = await WaitForLiveRunAsync(scenario, liveRun.Id);
        Assert.IsNull(ended.Failure);
        Assert.IsGreaterThan(0, ended.Steps);
        var save = await scenario.PostAsync($"/live-runs/{liveRun.Id}/save");
        Assert.AreEqual((HttpStatusCode.Conflict, "ModelDeleted"), (save.Status, save.Code));
        Assert.AreSequenceEqual(
            // Only of the hero: the enemies have no model.
            before.Select(answer => answer.Replace(
                "\"modelName\":\"Yours\",\"modelDeleted\":false",
                "\"modelName\":\"Yours\",\"modelDeleted\":true",
                StringComparison.Ordinal)),
            await ReadAllAsync());
        var series = await scenario.GetAsync(failed);
        Assert.AreEqual((model, "Yours", true), (series.ModelId, series.ModelName, series.ModelDeleted));

        async Task<string[]> ReadAllAsync()
        {
            var answers = new List<string>();
            foreach (var path in paths)
            {
                answers.Add((await scenario.ReadAsync<JsonElement>(path)).GetRawText());
            }

            return [.. answers];
        }

        async Task AssertInUseAsync(string ids)
        {
            using var refused = await DeleteTrainingAsync(scenario, model);
            var problem = await refused.Content.ReadFromJsonAsync<JsonElement>(TestContext.CancellationToken);
            Assert.AreEqual(
                (HttpStatusCode.Conflict, ids), (refused.StatusCode, problem.GetProperty("seriesIds").GetRawText()));
        }
    }

    /// <summary>After a restart of Host the series loads the same file, so its episodes are those of a whole run.</summary>
    [TestMethod]
    public async Task ResumedSeriesPlaysTheSameEpisodes()
    {
        const int episodes = 8;
        const int playedBefore = 3;
        await using var scenario = await StartAsync();
        var settings = new StartSeriesDto
        {
            Episodes = episodes, Seed = 12, Threads = 4, Brain = Brain, ModelId = await TrainAsync(scenario, "Mine"),
            Recording = new RecordingSettingsDto(),
        };
        var whole = await scenario.RunSeriesAsync(settings);

        scenario.Brain.Holds = key => key.Number > playedBefore;
        var id = (await scenario.StartSeriesAsync(settings with { Threads = 1 })).Id;
        await scenario.Host.WaitForSeriesAsync(id, series => series.Done == playedBefore, TestContext.CancellationToken);
        await scenario.RestartAsync();
        scenario.Brain.Release();
        Assert.AreEqual("Interrupted", (await scenario.GetAsync(id)).State);
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{id}/resume"));
        await scenario.WaitForStateAsync(id, "Completed");

        for (var number = 1; number <= episodes; number++)
        {
            Assert.AreEqual(await ReadBodyAsync(whole.Id, number), await ReadBodyAsync(id, number), $"Episode {number}");
        }

        async Task<string> ReadBodyAsync(long series, int number) =>
            (await scenario.ReadAsync<JsonElement>($"/series/{series}/recordings/{number}")).GetProperty("body").GetRawText();
    }

    [TestMethod]
    [DataRow("UPDATE simulation.trained_models SET onnx = '\\x00'")]
    [DataRow("DELETE FROM simulation.trained_models")]
    public async Task DamagedModelFailsTheSeriesAndTheLiveRun(string damage)
    {
        await using var scenario = await StartAsync();
        var model = await TrainAsync(scenario, "Mine");
        await scenario.ExecuteAsync(damage);

        var series = await scenario.StartSeriesAsync(
            new StartSeriesDto { Episodes = 2, Seed = 1, Brain = Brain, ModelId = model });
        var next = await scenario.StartSeriesAsync(1);
        var liveRun = Read<LiveRunStartedDto>(await scenario.PostAsync(
            "/live-runs", new StartLiveRunDto { Brain = Brain, ModelId = model }));

        await scenario.WaitForStateAsync(next.Id, "Completed");
        Assert.AreEqual("ModelUnreadable", (await scenario.WaitForStateAsync(series.Id, "Failed")).FailureReason);
        Assert.AreEqual("ModelUnreadable", (await WaitForLiveRunAsync(scenario, liveRun.Id)).Failure!.Code);
    }

    /// <summary>
    /// The transaction of the test is a start that was given up by Host and is still open, or a save of a preset by another
    /// connection. The deletion waits for it and then finds what uses the model.
    /// </summary>
    [TestMethod]
    [DataRow("SELECT 1 FROM simulation.trainings WHERE id = {0} FOR KEY SHARE;"
        + "UPDATE simulation.series SET model_id = {0}, state = 5, ended = NULL", DeletionLock, false)]
    [DataRow("LOCK TABLE simulation.presets IN SHARE ROW EXCLUSIVE MODE; UPDATE simulation.presets SET model_id = {0}",
        "LOCK TABLE simulation.presets", true)]
    public async Task DeletionWaitsForWhatIsAboutToUseTheModel(string sql, string lockOfHost, bool isPreset)
    {
        await using var scenario = await StartAsync();
        var model = await TrainAsync(scenario, "Mine");
        var series = await scenario.BringToAsync("Stopped");
        var stopped = (await scenario.QueryAsync("SELECT state::text FROM simulation.series")).Single();
        await using var other = await TestTransaction.BeginAsync(
            scenario.Database,
            string.Format(System.Globalization.CultureInfo.InvariantCulture, sql.Replace("state = 5", $"state = {stopped}"), model),
            TestContext.CancellationToken);

        var deletion = DeleteTrainingAsync(scenario, model);
        await scenario.WaitForBlockedAsync(lockOfHost);
        await other.CommitAsync(TestContext.CancellationToken);

        using var refused = await deletion;
        Assert.AreEqual(HttpStatusCode.Conflict, refused.StatusCode);
        var problem = await refused.Content.ReadFromJsonAsync<JsonElement>(TestContext.CancellationToken);
        Assert.AreEqual(
            isPreset ? ("[]", """["Default"]""") : ($"[{series.Id}]", "[]"),
            (problem.GetProperty("seriesIds").GetRawText(), problem.GetProperty("presetNames").GetRawText()));
        Assert.HasCount(1, await scenario.ReadAsync<ModelDto[]>("/models"));
    }

    /// <summary>The other order: the deletion is not committed yet, and what is new finds no model afterwards.</summary>
    [TestMethod]
    public async Task StartAndPresetWaitForTheDeletion()
    {
        await using var scenario = await StartAsync();
        foreach (var path in new[] { "/series", "/presets" })
        {
            var model = await TrainAsync(scenario, path);
            await using var other = await TestTransaction.BeginAsync(
                scenario.Database, $"DELETE FROM simulation.trainings WHERE id = {model}", TestContext.CancellationToken);

            var request = scenario.PostAsync(path, path == "/series"
                ? new StartSeriesDto { Episodes = 1, Brain = Brain, ModelId = model }
                : new SavePresetDto { Name = "a", Brain = Brain, ModelId = model });
            await scenario.WaitForBlockedAsync(StartLock);
            await other.CommitAsync(TestContext.CancellationToken);

            var (status, text, _) = await request;
            Assert.AreEqual(HttpStatusCode.BadRequest, status, text);
            Assert.IsTrue(JsonElement.Parse(text).GetProperty("errors").TryGetProperty("modelId", out _), text);
        }

        Assert.AreSequenceEqual(
            ["0 1"],
            await scenario.QueryAsync("SELECT concat_ws(' ', (SELECT count(*) FROM simulation.series), "
                + "(SELECT count(*) FROM simulation.presets))"));
    }

    private Task<SeriesScenario> StartAsync() => SeriesScenario.StartAsync(
        server,
        TestContext.CancellationToken,
        configure: services => services.AddSingleton<ITrainer>(new Trainer()));

    /// <summary>One stage with episodes of one turn.</summary>
    private async Task<long> TrainAsync(SeriesScenario scenario, string name)
    {
        var id = Read<TrainingStartedDto>(await scenario.PostAsync("/trainings", new StartTrainingDto
        {
            Name = name,
            VisionRadius = Radius,
            Stages = [new StartTrainingStageDto { Width = 10, Height = 10, Episodes = 100, MaxTurns = 1 }],
        })).Id;
        await SeriesHost.WaitUntilAsync(
            async () =>
            {
                var training = await scenario.ReadAsync<TrainingDto>($"/trainings/{id}");
                return (training.State == "Completed", $"Last seen: {training}");
            },
            TestContext.CancellationToken);
        return id;
    }

    private Task<HttpResponseMessage> DeleteTrainingAsync(SeriesScenario scenario, long id) =>
        scenario.Host.Client.DeleteAsync($"/api/trainings/{id}", TestContext.CancellationToken);

    private async Task<LiveRunDto> WaitForLiveRunAsync(SeriesScenario scenario, Guid id)
    {
        LiveRunDto? liveRun = null;
        await SeriesHost.WaitUntilAsync(
            async () =>
            {
                liveRun = await scenario.ReadAsync<LiveRunDto>($"/live-runs/{id}");
                return (liveRun.State != "Running", $"Last seen: {liveRun}");
            },
            TestContext.CancellationToken);
        return liveRun!;
    }

    private static T Read<T>((HttpStatusCode Status, string Text, string? Code) answer)
    {
        Assert.AreEqual(HttpStatusCode.Created, answer.Status, answer.Text);
        return JsonSerializer.Deserialize<T>(answer.Text, JsonSerializerOptions.Web)!;
    }

    private sealed class Trainer : ITrainer
    {
        private static readonly byte[] Model =
            File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", $"model-r{Radius}.onnx"));

        public Task<TrainerStatus> GetStatusAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new TrainerStatus(IsReachable: true, IsBusy: false));

        public Task<ITrainerSession> OpenAsync(TrainerStart start, CancellationToken cancellationToken) =>
            Task.FromResult<ITrainerSession>(new Session());

        private sealed class Session : ITrainerSession
        {
            public TrainerStarted Start { get; } = new(new Dictionary<string, string>(), new Dictionary<string, string>());

            public Task<TrainerActions> StartStageAsync(
                TrainerStage stage, IReadOnlyList<DecidingActor> deciders, CancellationToken cancellationToken) =>
                Task.FromResult(Choose(deciders));

            public Task<TrainerActions> StepAsync(TrainerStep gameSteps, CancellationToken cancellationToken) =>
                Task.FromResult(Choose(gameSteps.Deciders));

            public Task<TrainerModels> FinishStageAsync(TrainerStep gameSteps, CancellationToken cancellationToken) =>
                Task.FromResult(new TrainerModels(
                    new Dictionary<ActorSide, byte[]> { [ActorSide.Hero] = Model },
                    new Dictionary<ActorSide, int> { [ActorSide.Hero] = 1 },
                    new Dictionary<ActorSide, LearningFigures> { [ActorSide.Hero] = new(256, 0.5, 0.25) }));

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;

            private static TrainerActions Choose(IReadOnlyList<DecidingActor> deciders) => new(
                [.. deciders.Select(_ => ActorAction.Up)],
                new Dictionary<ActorSide, int> { [ActorSide.Hero] = 0 },
                new Dictionary<ActorSide, LearningFigures>());
        }
    }
}
