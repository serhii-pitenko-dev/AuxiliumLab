using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using AiSandBox.Api.Dtos;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// Spec 0023, AC-21, AC-22 and AC-26 to AC-28, with a real model in the real database: what a live run shows, a series saves and the
/// API answers, also when the model is gone.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class MoveProbabilitiesStorageTests
{
    private const string Trained = "TrainedModel";
    private const long Seed = 5;
    private const int Episodes = 24;

    private const string BodiesWithoutProbabilities =
        """
        SELECT md5(string_agg((body || jsonb_build_object('steps',
            (SELECT jsonb_agg(step - 'probabilities' ORDER BY place) FROM jsonb_array_elements(body->'steps') WITH ORDINALITY item (step, place))))::text,
            ';' ORDER BY number)) FROM simulation.recordings WHERE series_id =
        """;

    private static readonly byte[] Model = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "model-v2-r3.onnx"));

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    private CancellationToken Token => TestContext.CancellationToken;

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    /// <summary>The live run is the first episode of a series with its seed.</summary>
    [TestMethod]
    [DataRow(Trained, "Chaser")]
    [DataRow("GoRight", Trained)]
    [DataRow(Trained, Trained)]
    public async Task LiveSavedAndReloadedNumbersAreEqualAndStayWithoutTheModel(string hero, string enemies)
    {
        await using var trainer = await StartTrainerAsync();
        await using var scenario = await SeriesScenario.StartAsync(server, Token, new() { ["Trainer:Address"] = trainer.Address });
        var model = await TrainAsync(scenario);
        var settings = Create(hero, enemies, model);
        scenario.Brain.Know(Seed, Episodes);

        var run = await RunLiveAsync(scenario, settings);
        var live = await ReadStepsAsync(scenario, $"/live-runs/{run}");
        await CheckAsync($"/live-runs/{run}", live);
        var (_, text, _) = await scenario.PostAsync($"/live-runs/{run}/save");
        var saved = JsonElement.Parse(text).GetProperty("id").GetInt64();
        await scenario.WaitForStateAsync(saved, "Completed");
        var played = (await scenario.RunSeriesAsync(
            settings with { Threads = 8, Recording = new RecordingSettingsDto { WithProbabilities = true } })).Id;

        await scenario.RestartAsync();
        using (var deleted = await scenario.Host.Client.DeleteAsync($"/api/trainings/{model}", Token))
        {
            Assert.AreEqual(HttpStatusCode.NoContent, deleted.StatusCode);
        }

        Assert.AreEqual(hero == Trained, (await scenario.GetAsync(played)).ModelDeleted);
        foreach (var id in new[] { saved, played })
        {
            var path = $"/series/{id}/recordings/1";
            var steps = await ReadStepsAsync(scenario, path);
            Assert.AreSequenceEqual(live.Select(Show), steps.Select(Show));
            await CheckAsync(path, steps);
        }

        async Task CheckAsync(string path, List<ViewedStepDto> steps)
        {
            var map = await scenario.ReadAsync<ViewedMapDto>($"{path}/state?step=0");
            Assert.AreSequenceEqual(
                [(ActorSides.Hero, null, hero == Trained), .. Enumerable.Range(1, 3).Select(number => (ActorSides.Enemy, (int?)number, enemies == Trained))],
                map.Actors.Select(actor => (actor.Side, actor.Number, actor.HasModel)));
            foreach (var actor in map.Actors)
            {
                var own = steps.Where(step => step.Actor == actor.Id).ToList();
                Assert.IsNotEmpty(own);
                Assert.IsTrue(own.All(step => step.Probabilities is not null == actor.HasModel), $"{actor}");
                Assert.IsTrue(own.All(step => step.Probabilities is not { } given
                    || (given.Length == 9 && given.All(number => number is >= 0 and <= 100) && given.Sum() is >= 95 and <= 105)));
                if (actor.HasModel)
                {
                    Assert.IsGreaterThan(1, own.Select(step => string.Join(' ', step.Probabilities!)).Distinct().Count());
                }

                // The steps of one actor, from both ends.
                var name = actor.Side == ActorSides.Hero ? "hero" : $"{actor.Id}";
                var last = steps.Count + 1;
                Assert.AreSequenceEqual(own.Take(100).Select(Show), (await ReadPageAsync($"{path}/steps?actor={name}&from=1&take=100")).Select(Show));
                Assert.AreSequenceEqual(own.TakeLast(3).Select(Show), (await ReadPageAsync($"{path}/steps?actor={name}&before={last}&take=3")).Select(Show));
            }

            // An id that is not there, and that of a block.
            foreach (var id in new[] { 999, map.Objects.First(item => item.Kind == "block").Id })
            {
                using var refused = await scenario.Host.Client.GetAsync($"/api{path}/steps?actor={id}&from=1&take=1", Token);
                var problem = JsonElement.Parse(await refused.Content.ReadAsStringAsync(Token));
                Assert.AreEqual(
                    (HttpStatusCode.BadRequest, "InvalidEpisodeSetup", true),
                    (refused.StatusCode, problem.GetProperty("code").GetString(), problem.GetProperty("errors").TryGetProperty("actor", out _)));
            }
        }

        async Task<IReadOnlyList<ViewedStepDto>> ReadPageAsync(string path) => (await scenario.ReadAsync<PagedListDto<ViewedStepDto>>(path)).Items;
    }

    /// <summary>
    /// The hashes of the bodies were made with the code of commit 61cff9b, the last one before the feature, with this test. They are
    /// never made again with newer code.
    /// </summary>
    [TestMethod]
    [DataRow(Trained, "Chaser", "e2aaecd0f4f7548b4e9968384cc0e294")]
    [DataRow("GoRight", Trained, "a30df45c0870e6ac9821d782a2579dbb")]
    [DataRow(Trained, Trained, "48106bade91b1c9816018cd01027bc6b")]
    public async Task BodiesAreThoseOfBeforeAndWithTheSettingOnlyTheNumbersAreMore(string hero, string enemies, string before)
    {
        await using var trainer = await StartTrainerAsync();
        await using var scenario = await SeriesScenario.StartAsync(server, Token, new() { ["Trainer:Address"] = trainer.Address });
        var settings = Create(hero, enemies, await TrainAsync(scenario)) with { Threads = 8 };
        scenario.Brain.Know(Seed, Episodes);

        var without = (await scenario.RunSeriesAsync(settings with { Recording = new RecordingSettingsDto() })).Id;
        Assert.AreSequenceEqual(
            [before],
            await scenario.QueryAsync($"SELECT md5(string_agg(body::text, ';' ORDER BY number)) FROM simulation.recordings WHERE series_id = {without}"));

        var with = (await scenario.RunSeriesAsync(settings with { Recording = new RecordingSettingsDto { WithProbabilities = true } })).Id;
        Assert.AreSequenceEqual([before], await scenario.QueryAsync($"{BodiesWithoutProbabilities} {with}"));
        Assert.AreSequenceEqual(
            [$"{without} 4 {Episodes} f", $"{with} 4 {Episodes} t"],
            await scenario.QueryAsync(
                """
                SELECT concat_ws(' ', series_id, format_version, count(*), strpos(string_agg(body::text, ''), 'probabilities') > 0)
                FROM simulation.recordings GROUP BY series_id, format_version ORDER BY series_id
                """));
        Assert.AreSequenceEqual([false, true], [
            (await scenario.GetAsync(without)).Recording!.WithProbabilities, (await scenario.GetAsync(with)).Recording!.WithProbabilities]);

        // AC-26: there is a model, but its numbers were not recorded.
        var path = $"/series/{without}/recordings/1";
        Assert.IsTrue((await ReadStepsAsync(scenario, path)).All(step => step.Probabilities is null));
        Assert.AreEqual(
            (hero == Trained, enemies == Trained),
            ((await scenario.ReadAsync<ViewedMapDto>($"{path}/state?step=0")).Actors[0].HasModel,
                (await scenario.ReadAsync<ViewedMapDto>($"{path}/state?step=0")).Actors[^1].HasModel));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ResumedSeriesKeepsTheSetting(bool withProbabilities)
    {
        await using var trainer = await StartTrainerAsync();
        await using var scenario = await SeriesScenario.StartAsync(server, Token, new() { ["Trainer:Address"] = trainer.Address });
        var settings = Create(Trained, Trained, await TrainAsync(scenario)) with
        {
            Episodes = 6, Threads = 1, Recording = new RecordingSettingsDto { WithProbabilities = withProbabilities },
        };
        scenario.Brain.Holds = key => key.Number > 3;
        var id = (await scenario.StartSeriesAsync(settings)).Id;
        await scenario.Host.WaitForSeriesAsync(id, series => series.Done == 3, Token);
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{id}/stop"));
        scenario.Brain.Release();
        await scenario.RestartAsync();

        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{id}/resume"));
        var series = await scenario.WaitForStateAsync(id, "Completed");

        Assert.AreEqual(withProbabilities, series.Recording!.WithProbabilities);
        Assert.AreSequenceEqual(
            [$"6 {(withProbabilities ? 6 : 0)}"],
            await scenario.QueryAsync(
                "SELECT concat_ws(' ', count(*), count(*) FILTER (WHERE strpos(body::text, 'probabilities') > 0)) FROM simulation.recordings"));
    }

    /// <summary>AC-28 in the database: each damage is an error when the recording is viewed and when a series starts from it.</summary>
    [TestMethod]
    public async Task DamagedNumbersAreAnErrorInTheViewAndAtAStart()
    {
        const string good = "[100, 0, 0, 0, 0, 0, 0, 0, 0]";
        string[] damages =
        [
            "[100, 0, 0, 0, 0, 0, 0, 0]", "[100, 0, 0, 0, 0, 0, 0, 0, 0, 0]", "[-1, 0, 0, 0, 0, 0, 0, 0, 0]", "[101, 0, 0, 0, 0, 0, 0, 0, 0]",
            "[1.5, 0, 0, 0, 0, 0, 0, 0, 0]", "null", "[null, 0, 0, 0, 0, 0, 0, 0, 0]", "\"text\"", "[\"100\", 0, 0, 0, 0, 0, 0, 0, 0]",
        ];
        await using var scenario = await SeriesScenario.StartAsync(server, Token);
        var fixture = SavedRows.ReadFixture("recording-v4.json");
        var id = await SavedRows.InsertSeriesAsync(
            scenario, [.. Enumerable.Repeat(new ResultRow(false, 2, 4, 1, 4), damages.Length + 1)], recordingMaximum: 100);
        foreach (var (index, numbers) in damages.Prepend(good).Index())
        {
            var body = fixture.Replace(good, numbers, StringComparison.Ordinal);
            Assert.AreEqual(index == 0, body == fixture);
            await scenario.ExecuteAsync(
                $"INSERT INTO simulation.recordings (series_id, number, format_version, saved, body) VALUES ({id}, {index + 1}, 4, now(), '{body}')");
        }

        for (var number = 1; number <= damages.Length + 1; number++)
        {
            var view = await scenario.SendForCodeAsync(HttpMethod.Get, $"/{id}/recordings/{number}/steps?take=100");
            var (status, text) = await scenario.PostSeriesAsync(
                $$$"""{"episodes":1,"seed":1,"maxTurns":1,"startFrom":{"seriesId":{{{id}}},"episode":{{{number}}},"step":0}}""");
            if (number == 1)
            {
                Assert.AreEqual((HttpStatusCode.OK, null), view);
                Assert.AreEqual(HttpStatusCode.Created, status, text);
                continue;
            }

            Assert.AreEqual((HttpStatusCode.InternalServerError, "RecordingUnreadable"), view, damages[number - 2]);
            Assert.AreEqual(HttpStatusCode.InternalServerError, status, damages[number - 2]);
            Assert.AreEqual("RecordingUnreadable", JsonNode.Parse(text)!["code"]!.GetValue<string>());
        }
    }

    private static Task<ScriptedTrainer> StartTrainerAsync() =>
        ScriptedTrainer.StartAsync(call => call.PlayAsync(Model, (number, game) => 1 + ((number + game) % 9)));

    private static StartSeriesDto Create(string hero, string enemies, long model) => new()
    {
        Episodes = Episodes,
        Seed = Seed,
        Width = 14,
        Height = 10,
        BlockSharePercent = 15,
        MaxTurns = 30,
        Brain = hero,
        ModelId = hero == Trained ? model : null,
        Enemies = new EnemySettingsDto { Count = 3, Distance = 6, Brain = enemies, ModelId = enemies == Trained ? model : null },
    };

    /// <summary>All that the answer has.</summary>
    private static string Show(ViewedStepDto step) => JsonSerializer.Serialize(step);

    /// <summary>A training of both sides, each with the real model of the fixture.</summary>
    private async Task<long> TrainAsync(SeriesScenario scenario)
    {
        var (status, text, _) = await scenario.PostAsync("/trainings", new StartTrainingDto
        {
            Learns = "BothAtOnce",
            Seed = 1,
            VisionRadius = 3,
            Enemies = new EnemySettingsDto { Count = 2, Distance = 2, VisionRadius = 3 },
            Stages = [new StartTrainingStageDto { Width = 10, Height = 10, Episodes = 100, MaxTurns = 2 }],
        });
        Assert.AreEqual(HttpStatusCode.Created, status, text);
        var id = JsonElement.Parse(text).GetProperty("id").GetInt64();
        Assert.AreEqual("Completed", (await PointsTraining.WaitForEndAsync(scenario, id, Token)).State);
        return id;
    }

    private async Task<Guid> RunLiveAsync(SeriesScenario scenario, StartSeriesDto settings)
    {
        var (status, text, _) = await scenario.PostAsync("/live-runs", new StartLiveRunDto
        {
            Width = settings.Width, Height = settings.Height, BlockSharePercent = settings.BlockSharePercent, MaxTurns = settings.MaxTurns,
            Brain = settings.Brain, ModelId = settings.ModelId, Enemies = settings.Enemies, Seed = settings.Seed,
        });
        Assert.AreEqual(HttpStatusCode.Created, status, text);
        var id = JsonElement.Parse(text).GetProperty("id").GetGuid();
        await SeriesHost.WaitUntilAsync(
            async () => ((await scenario.ReadAsync<LiveRunDto>($"/live-runs/{id}")).State == "Completed", "The live run is not completed."), Token);
        return id;
    }

    private static async Task<List<ViewedStepDto>> ReadStepsAsync(SeriesScenario scenario, string path)
    {
        var steps = new List<ViewedStepDto>();
        while (true)
        {
            var page = await scenario.ReadAsync<PagedListDto<ViewedStepDto>>($"{path}/steps?from={steps.Count + 1}&take=100");
            steps.AddRange(page.Items);
            if (steps.Count >= page.Total)
            {
                return steps;
            }
        }
    }
}
