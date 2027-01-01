using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using Aisandbox.Training.V1;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// Spec 0023, parts A and B, through the API with the real database: a number that a user gave a stage, the smallest maps, and the
/// room for the enemies wherever something starts.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class SmallMapsTests
{
    private const long Seed = 6;

    /// <summary>The seeds of the episodes of a training come from another one than those of a series.</summary>
    private const long SeedOfEpisodes = Seed ^ 0x547261696E696E67;

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    private CancellationToken Token => TestContext.CancellationToken;

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    /// <summary>AC-3. The hero does not learn here and sees the whole map, so its observations show all enemies of every game.</summary>
    [TestMethod]
    public async Task TypedNumberIsPlayedInItsStageAndKnownAfterARestart()
    {
        var model = ReadModel("model-v2-r3.onnx");
        await using var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(model, (number, game) => 1 + ((number + game) % 9)));
        await using var scenario = await SeriesScenario.StartAsync(server, Token, new() { ["Trainer:Address"] = trainer.Address });
        scenario.Brain.Know(SeedOfEpisodes, 40_000);
        var seen = new ConcurrentDictionary<(int Width, int Episode), int>();
        scenario.Brain.Observes = (key, observation) => seen.TryAdd(
            (observation.GridWidth, key.Number),
            observation.VisibleCells.Sum(cell => cell.Objects.Count(item => item.Kind == GridObjectKind.Enemy)));

        var id = await StartTrainingAsync(scenario, new StartTrainingDto
        {
            Learns = "Enemies",
            Brain = "Random",
            VisionRadius = -1,
            BlockSharePercent = 0,
            ThresholdPercent = 1,
            Seed = Seed,
            Enemies = new EnemySettingsDto { Way = "Per10x10BySide", Value = 3, VisionRadius = 3 },
            Stages =
            [
                new StartTrainingStageDto { Width = 10, Height = 10, Episodes = 100, MaxTurns = 40 },
                new StartTrainingStageDto { Width = 30, Height = 30, Episodes = 100, MaxTurns = 3, EnemyCount = 4 },
                new StartTrainingStageDto { Width = 20, Height = 20, Episodes = 100, MaxTurns = 80 },
                new StartTrainingStageDto { Width = 29, Height = 30, Episodes = 100, MaxTurns = 3 },
            ],
        });
        var ended = await PointsTraining.WaitForEndAsync(scenario, id, Token);

        Assert.AreEqual(("Completed", null), (ended.State, ended.Failure?.Code));
        Assert.AreSequenceEqual(
            [(10, 3), (20, 6), (29, 9), (30, 4)],
            seen.Select(item => (item.Key.Width, Enemies: item.Value)).Distinct().Order());
        foreach (var stage in ended.Stages)
        {
            Assert.IsGreaterThanOrEqualTo(100, seen.Keys.Count(key => key.Width == stage.Width));
        }

        await scenario.RestartAsync();
        var read = await scenario.ReadAsync<TrainingDto>($"/trainings/{id}");
        Assert.AreSequenceEqual(
            [(3, false, 0L), (4, true, 0L), (6, false, 0L), (9, false, 0L)],
            read.Stages.Select(stage => (stage.EnemyCount, stage.IsEnemyCountTyped, stage.GamesWithFewerEnemies!.Value)));
        Assert.Contains("m", read.Name);
    }

    /// <summary>AC-14: the count is saved with the other figures of the stage.</summary>
    [TestMethod]
    public async Task GamesWithFewerEnemiesAreKnownAfterARestart()
    {
        var model = ReadModel("model-v2-r3.onnx");
        await using var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(model, (number, game) => 1 + ((number + game) % 9)));
        await using var scenario = await SeriesScenario.StartAsync(server, Token, new() { ["Trainer:Address"] = trainer.Address });
        scenario.Brain.Know(SeedOfEpisodes, 40_000);
        var id = await StartTrainingAsync(scenario, new StartTrainingDto
        {
            Seed = Seed,
            VisionRadius = 3,
            Enemies = new EnemySettingsDto { Count = 1, Distance = 3, VisionRadius = 3, Brain = "Random" },
            Stages =
            [
                new StartTrainingStageDto { Width = 5, Height = 5, Episodes = 400, MaxTurns = 3, EnemyCount = 8 },
                new StartTrainingStageDto { Width = 5, Height = 5, Episodes = 100, MaxTurns = 3, WithEnemies = false },
            ],
        });
        var ended = await PointsTraining.WaitForEndAsync(scenario, id, Token);

        Assert.AreEqual("Completed", ended.State);
        Assert.IsInRange(1, ended.Stages[0].Episodes - 1, ended.Stages[0].GamesWithFewerEnemies!.Value);
        await scenario.RestartAsync();
        Assert.AreSequenceEqual(
            [ended.Stages[0].GamesWithFewerEnemies, null],
            (await scenario.ReadAsync<TrainingDto>($"/trainings/{id}")).Stages.Select(stage => stage.GamesWithFewerEnemies));
    }

    /// <summary>AC-8, with a scripted trainer. That the real one learns on it is a check by hand.</summary>
    [TestMethod]
    public async Task SmallestMapIsTrainedOnAndItsModelPlaysInARun()
    {
        var sizes = new ConcurrentBag<(float Width, float Height)>();
        await using var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(ReadModel("model-r3.onnx"), (_, _) => 4, message =>
        {
            foreach (var decider in message.StartStage?.Deciders ?? [])
            {
                sizes.Add((decider.Input[^4], decider.Input[^3]));
            }

            return Task.FromResult(false);
        }));
        await using var scenario = await SeriesScenario.StartAsync(server, Token, new() { ["Trainer:Address"] = trainer.Address });
        var id = await StartTrainingAsync(scenario, new StartTrainingDto
        {
            Seed = Seed, VisionRadius = 3, Stages = [new StartTrainingStageDto { Width = 2, Height = 1, Episodes = 100 }],
        });
        var ended = await PointsTraining.WaitForEndAsync(scenario, id, Token);

        Assert.AreEqual(("Completed", true), (ended.State, ended.Sides.Single().HasUsableModel));
        Assert.AreEqual((2, 1, 40, 1.0), (ended.Stages[0].Width, ended.Stages[0].Height, ended.Stages[0].MaxTurns, ended.Stages[0].FoundExitRate));
        Assert.IsNotEmpty(sizes);
        Assert.IsTrue(sizes.All(size => size == (0.02f, 0.01f)), string.Join(' ', sizes.Distinct()));
        var run = await RunLiveAsync(
            scenario, new StartLiveRunDto { Width = 2, Height = 1, Brain = "TrainedModel", ModelId = id, MaxTurns = 5, Seed = Seed });
        Assert.AreEqual(("Completed", 3), (run.State, run.VisionRadius));
    }

    [TestMethod]
    [DataRow(1, 1, "stages[0].width")]
    [DataRow(2, 0, "stages[0].height")]
    [DataRow(151, 1, "stages[0].width")]
    [DataRow(2, 101, "stages[0].height")]
    [DataRow(2, 100, null)]
    [DataRow(150, 1, null)]
    public async Task SizesOfAStageHaveTheLimitsOfEveryMap(int width, int height, string? field)
    {
        await using var trainer = await ScriptedTrainer.StartAsync(call => call.StaySilentAsync());
        await using var scenario = await SeriesScenario.StartAsync(server, Token, new() { ["Trainer:Address"] = trainer.Address });
        StartTrainingDto training = new() { Stages = [new StartTrainingStageDto { Width = width, Height = height }] };

        if (field is null)
        {
            await StartTrainingAsync(scenario, training);
        }
        else
        {
            await AssertRefusedAsync(scenario, "/trainings", training, field);
        }
    }

    /// <summary>AC-11. Without a distance it is 5. Limit 0: no enemy has room.</summary>
    [TestMethod]
    [DataRow(3, 1, 1, 50, 1)]
    [DataRow(2, 2, 1, 20, 2)]
    [DataRow(3, 3, 1, 50, 4)]
    [DataRow(5, 5, 1, 20, 19)]
    [DataRow(5, 5, 3, 20, 8)]
    [DataRow(10, 1, 2, 20, 7)]
    [DataRow(10, 10, null, 20, 44)]
    [DataRow(10, 10, 9, 20, 8)]
    [DataRow(10, 10, 1, 20, 50)]
    [DataRow(2, 10, 3, 0, 9)]
    [DataRow(5, 5, null, 20, 0)]
    [DataRow(2, 1, 1, 20, 0)]
    public async Task LimitOfTheEnemiesIsPossibleWhereverTheyAreSetAndOneMoreIsNot(
        int width, int height, int? distance, int blocks, int limit)
    {
        await using var trainer = await ScriptedTrainer.StartAsync(call => call.StaySilentAsync());
        await using var scenario = await SeriesScenario.StartAsync(server, Token, new() { ["Trainer:Address"] = trainer.Address });
        scenario.Brain.Know(Seed, 1);

        // 0 enemies are possible everywhere.
        foreach (var count in new[] { 0, limit }.Distinct())
        {
            var run = await RunLiveAsync(scenario, CreateRun(count));
            Assert.AreEqual(("Completed", count), (run.State, run.Enemies.Count));
            Assert.AreEqual(count, (await scenario.RunSeriesAsync(CreateSeries(count))).Enemies.Count);
            AssertCreated(await scenario.PostAsync("/presets", CreatePreset(count)));
        }

        await AssertRefusedAsync(scenario, "/live-runs", CreateRun(limit + 1), "enemies.count");
        await AssertRefusedAsync(scenario, "/series", CreateSeries(limit + 1), "enemies.count");
        await AssertRefusedAsync(scenario, "/presets", CreatePreset(limit + 1), "enemies.count");
        if ((distance ?? 5) < width)
        {
            if (limit > 0)
            {
                await StartTrainingAsync(scenario, CreateTraining(1, limit));
                await StartTrainingAsync(scenario, CreateTraining(limit, null));
                await AssertRefusedAsync(scenario, "/trainings", CreateTraining(1, limit + 1), "stages[0].enemyCount");
            }

            await AssertRefusedAsync(scenario, "/trainings", CreateTraining(limit + 1, null), "enemies.count");
        }

        // A refused start leaves nothing behind.
        Assert.AreSequenceEqual(
            [limit > 0 ? "2 3" : "1 2"],
            await scenario.QueryAsync("SELECT concat_ws(' ', (SELECT count(*) FROM simulation.series), (SELECT count(*) FROM simulation.presets))"));

        EnemySettingsDto CreateEnemies(int count) => new() { Count = count, Distance = distance };

        StartLiveRunDto CreateRun(int count) => new()
        {
            Width = width, Height = height, BlockSharePercent = blocks, MaxTurns = 1, Seed = Seed, Enemies = CreateEnemies(count),
        };

        StartSeriesDto CreateSeries(int count) => new()
        {
            Episodes = 1, Width = width, Height = height, BlockSharePercent = blocks, MaxTurns = 1, Seed = Seed, Enemies = CreateEnemies(count),
        };

        SavePresetDto CreatePreset(int count) => new()
        {
            Name = $"with {count}", Width = width, Height = height, BlockSharePercent = blocks, MaxTurns = 1, Enemies = CreateEnemies(count),
        };

        StartTrainingDto CreateTraining(int count, int? typed) => new()
        {
            BlockSharePercent = blocks,
            Enemies = CreateEnemies(count),
            Stages = [new StartTrainingStageDto { Width = width, Height = height, MaxTurns = 1, EnemyCount = typed }],
        };
    }

    /// <summary>AC-11 and AC-12: a value that is not a number of enemies, a distance, and the smaller one of two stages.</summary>
    [TestMethod]
    public async Task RefusalNamesWhatIsWrongAndTheLargestValueIsPossible()
    {
        await using var trainer = await ScriptedTrainer.StartAsync(call => call.StaySilentAsync());
        await using var scenario = await SeriesScenario.StartAsync(server, Token, new() { ["Trainer:Address"] = trainer.Address });

        // 8 enemies have room, and 8.5% of 100 cells are 9.
        EnemySettingsDto percent = new() { Way = "PercentOfCells", Value = 8.5m, Distance = 9 };
        foreach (var (path, create) in new (string, Func<EnemySettingsDto, object>)[]
        {
            ("/presets", enemies => new SavePresetDto { Name = "p", Enemies = enemies }),
            ("/series", enemies => new StartSeriesDto { Episodes = 1, Seed = Seed, Enemies = enemies }),
            ("/live-runs", enemies => new StartLiveRunDto { Seed = Seed, Enemies = enemies }),
            ("/trainings", enemies => new StartTrainingDto
            {
                Enemies = enemies, Stages = [new StartTrainingStageDto { Width = 10, Height = 10 }],
            }),
        })
        {
            Assert.Contains("The largest value there is 8.49.", await AssertRefusedAsync(scenario, path, create(percent), "enemies.value"));
            scenario.Brain.Know(Seed, 1);
            AssertCreated(await scenario.PostAsync(path, create(percent with { Value = 8.49m })));
        }

        Assert.Contains("stage 2", await AssertRefusedAsync(scenario, "/trainings", Create(20, 1, (30, 30), (5, 5)), "enemies.count"));
        Assert.Contains("stage 2 has 5", await AssertRefusedAsync(scenario, "/trainings", Create(1, 5, (30, 30), (5, 5)), "enemies.distance"));
        await AssertRefusedAsync(scenario, "/trainings", Create(1, 2, (3, 1)), "enemies.count");
        await StartTrainingAsync(scenario, Create(1, 4, (30, 30), (5, 5)));

        static StartTrainingDto Create(int count, int distance, params (int Width, int Height)[] stages) => new()
        {
            Enemies = new EnemySettingsDto { Count = count, Distance = distance },
            Stages = [.. stages.Select(stage => new StartTrainingStageDto { Width = stage.Width, Height = stage.Height, MaxTurns = 9 })],
        };
    }

    /// <summary>AC-13: the map is there, so the formula for generated ones says nothing. With the distance 5 it allows none here.</summary>
    [TestMethod]
    public async Task ReadyMapWithMoreEnemiesThanTheFormulaAllowsIsPlayed()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, Token);
        MapObjectDto[] enemies =
        [
            .. Enumerable.Range(0, 12).Select(index => new MapObjectDto { Id = 3 + index, Kind = "enemy", X = 1 + (index % 4), Y = index / 4 }),
        ];

        var series = await scenario.RunSeriesAsync(new StartSeriesDto
        {
            Episodes = 2,
            Seed = Seed,
            MaxTurns = 2,
            Map = new MapDto
            {
                Width = 5,
                Height = 5,
                Objects =
                [
                    new MapObjectDto { Id = 1, Kind = "actor", X = 0, Y = 4 }, new MapObjectDto { Id = 2, Kind = "exit", X = 4, Y = 4 },
                    .. enemies,
                ],
            },
        });

        Assert.AreEqual((2, 0, 12), (series.Won + series.Lost, series.Failed, series.Enemies.Count));
    }

    private static byte[] ReadModel(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    private static JsonElement AssertCreated((HttpStatusCode Status, string Text, string? Code) answer)
    {
        Assert.AreEqual(HttpStatusCode.Created, answer.Status, answer.Text);
        return JsonElement.Parse(answer.Text);
    }

    private static async Task<long> StartTrainingAsync(SeriesScenario scenario, StartTrainingDto training) =>
        AssertCreated(await scenario.PostAsync("/trainings", training)).GetProperty("id").GetInt64();

    /// <summary>Returns the message of the only error.</summary>
    private static async Task<string> AssertRefusedAsync(SeriesScenario scenario, string path, object body, string field)
    {
        var (status, text, _) = await scenario.PostAsync(path, body);
        Assert.AreEqual(HttpStatusCode.BadRequest, status, $"{path}: {text}");
        var error = JsonElement.Parse(text).GetProperty("errors").EnumerateObject().Single();
        Assert.AreEqual(field, error.Name, $"{path}: {text}");
        return error.Value.EnumerateArray().Single().GetString()!;
    }

    private async Task<LiveRunDto> RunLiveAsync(SeriesScenario scenario, StartLiveRunDto settings)
    {
        scenario.Brain.Know(settings.Seed!.Value, 1);
        var id = AssertCreated(await scenario.PostAsync("/live-runs", settings)).GetProperty("id").GetGuid();
        LiveRunDto run = null!;
        await SeriesHost.WaitUntilAsync(
            async () =>
            {
                run = await scenario.ReadAsync<LiveRunDto>($"/live-runs/{id}");
                return (run.State != "Running", "The live run goes on.");
            },
            Token);
        return run;
    }
}
