using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AiSandBox.Api.Dtos;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// Spec 0022, starts of experiments through the API with the real database (requirements 9 to 12 and 14), and what the list and the
/// page show of them (requirement 15). The trainer is in memory.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ExperimentStartTests
{
    private const string TrainedModel = "TrainedModel";

    /// <summary>What the statements of Host wait for.</summary>
    private const string InsertExperiment = "INSERT INTO simulation.experiments";
    private const string InsertTraining = "INSERT INTO simulation.trainings";
    private const string UseOfModel = "FOR KEY SHARE";

    private static PostgresServer server = null!;

    private readonly ExperimentTrainer trainer = new();

    public required TestContext TestContext { get; init; }

    private CancellationToken Token => TestContext.CancellationToken;

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    /// <summary>
    /// AC-4: every setting of requirement 4, with two values that differ from the common one. Each training differs from an ordinary
    /// one with the common settings in this column only.
    /// </summary>
    [TestMethod]
    public async Task EverySettingIsSavedInItsVariantAndNothingElse()
    {
        await using var scenario = await StartBehindAnotherAsync();
        var common = new StartTrainingDto
        {
            Seed = 9,
            Enemies = new EnemySettingsDto { Count = 2 },
            Stages =
            [
                new StartTrainingStageDto { Width = 20, Height = 20, Episodes = 100, MaxTurns = 50, WithEnemies = true },
                new StartTrainingStageDto { Width = 30, Height = 30, Episodes = 200, MaxTurns = 60, WithEnemies = true, EnemyCount = 3 },
            ],
        };
        foreach (var (learns, settings) in new (string, (string Setting, string Column, decimal First, decimal Second)[])[]
        {
            ("Hero",
            [
                ("BlockSharePercent", "block_share_percent", 0, 50), ("ActorSpeed", "actor_speed", 1, 10),
                ("VisionRadius", "vision_radius", 1, 10), ("ThresholdPercent", "threshold_percent", 1, 100),
                ("ExitReward", "exit_reward", 0.1m, 100), ("CaughtPenalty", "caught_penalty", -100, 0),
                ("Penalty", "penalty", -0.01m, 0), ("WallPenalty", "wall_penalty", -1, -0.0001m),
                ("EnemyValue", "enemy_count enemy_value", 1, 9), ("EnemyDistance", "enemy_distance", 1, 19),
                ("EnemySpeed", "enemy_speed", 1, 10), ("EnemyVisionRadius", "enemy_vision_radius", 1, 10),
            ]),
            ("Enemies",
            [
                ("ThresholdPercent", "threshold_percent", 1, 100), ("EnemyVisionRadius", "enemy_vision_radius", 1, 10),
                ("EnemyCatchReward", "enemy_catch_reward", 0.1m, 100), ("EnemyCatchBonus", "enemy_catch_bonus", 0, 100),
                ("EnemyExitPenalty", "enemy_exit_penalty", -100, 0), ("EnemyPenalty", "enemy_penalty", -0.01m, 0),
                ("EnemyWallPenalty", "enemy_wall_penalty", -1, -0.0001m),
            ]),
            ("BothInTurns", [("LearningsPerPhase", "learnings_per_phase", 1, 100), ("WallPenalty", "wall_penalty", -1, -0.0001m)]),
            ("BothAtOnce", [("CaughtPenalty", "caught_penalty", -100, 0), ("EnemyCatchBonus", "enemy_catch_bonus", 0, 100)]),
        })
        {
            var ordinary = Read<TrainingStartedDto>(await scenario.PostAsync("/trainings", common with { Learns = learns })).Id;
            foreach (var (setting, column, first, second) in settings)
            {
                var experiment = await ExperimentTrainer.StartAsync(scenario, new StartExperimentDto
                {
                    Variants = 2,
                    Training = setting == "EnemyValue"
                        ? common with { Learns = learns, Enemies = new EnemySettingsDto { Way = "FixedNumber" } }
                        : common with { Learns = learns },
                    Settings = [new VaryingSettingDto { Setting = setting, Numbers = [first, second] }],
                });
                await AssertDifferAsync(experiment, ordinary, column.Split(' '), number => number == 1 ? first : second);
            }
        }

        // In the other ways the value is not the number of enemies, which is then not saved.
        var percent = common with { Enemies = new EnemySettingsDto { Way = "PercentOfCells", Value = 2 } };
        await AssertDifferAsync(
            await ExperimentTrainer.StartAsync(scenario, new StartExperimentDto
            {
                Variants = 2,
                Training = percent with { Enemies = percent.Enemies with { Value = null } },
                Settings = [new VaryingSettingDto { Setting = "EnemyValue", Numbers = [0.01m, 1.25m] }],
            }),
            Read<TrainingStartedDto>(await scenario.PostAsync("/trainings", percent)).Id,
            ["enemy_value"],
            number => number == 1 ? 0.01m : 1.25m);

        async Task AssertDifferAsync(ExperimentDto experiment, long ordinary, string[] columns, Func<int, decimal> getValue)
        {
            var expected = await ReadSettingsAsync(scenario, ordinary);
            Assert.HasCount(2, experiment.Variants);
            foreach (var (variant, training) in experiment.Variants)
            {
                var saved = await ReadSettingsAsync(scenario, training.Id);
                Assert.AreSequenceEqual(
                    columns,
                    expected.Keys.Where(key => expected[key] != saved[key]).Order(),
                    $"{experiment.VaryingSettings[0]} of {training.Learns}, variant {variant}");
                foreach (var column in columns)
                {
                    Assert.AreEqual(getValue(variant), decimal.Parse(saved[column], CultureInfo.InvariantCulture), column);
                }
            }
        }
    }

    /// <summary>
    /// AC-4 and AC-5 for the brains of both sides: a simple one with the common radius and models with their own; AC-11: a model that
    /// was deleted or is of the other side is an error of its cell, and nothing is saved.
    /// </summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task VariantsWithModelsHaveTheirRadius(bool ofHero)
    {
        await using var scenario = await trainer.StartHostAsync(server, Token);
        scenario.Brain.Know(5 ^ 0x547261696E696E67, 40_000);
        var (three, five, deleted, other) = (
            await TrainAsync(ofHero, 3), await TrainAsync(ofHero, 5), await TrainAsync(ofHero, 3), await TrainAsync(!ofHero, 3));
        Assert.AreEqual(
            HttpStatusCode.NoContent,
            (await ExperimentTrainer.SendAsync(scenario, HttpMethod.Delete, $"/trainings/{deleted}", Token)).Status);
        trainer.Holds = (_, _) => true;

        foreach (var hasRow in new[] { false, true })
        {
            var experiment = await ExperimentTrainer.StartAsync(scenario, Create([null, three, five], hasRow));
            Assert.AreSequenceEqual(
                [7, 3, 5],
                experiment.Variants.Select(item => ofHero ? item.Training.VisionRadius : item.Training.Enemies.VisionRadius));
            Assert.AreSequenceEqual(
                [null, three, five], experiment.Variants.Select(item => ofHero ? item.Training.ModelId : item.Training.Enemies.ModelId));
            Assert.AreSequenceEqual(
                [7, 3, 5],
                (await scenario.QueryAsync(
                    $"SELECT {(ofHero ? "vision_radius" : "enemy_vision_radius")}::text FROM simulation.trainings "
                    + $"WHERE experiment_id = {experiment.Id} ORDER BY variant")).Select(int.Parse));
        }

        var before = await CountAsync(scenario);
        foreach (var wrong in new[] { deleted, other })
        {
            var answer = await scenario.PostAsync("/experiments", Create([null, three, wrong], hasRow: false));
            Assert.AreEqual(HttpStatusCode.BadRequest, answer.Status, answer.Text);
            Assert.AreEqual("settings[0].brains[2]", GetErrors(answer.Text).Single().Path);
        }

        Assert.AreEqual(before, await CountAsync(scenario));

        StartExperimentDto Create(long?[] models, bool hasRow)
        {
            var brains = new VaryingSettingDto
            {
                Setting = ofHero ? "ActorBrain" : "EnemyBrain",
                Brains =
                [
                    .. models.Select(model => model is null
                        ? new VaryingBrainDto { Brain = "Random" }
                        : new VaryingBrainDto { Brain = TrainedModel, ModelId = model }),
                ],
            };
            var radii = new VaryingSettingDto
            {
                Setting = ofHero ? "VisionRadius" : "EnemyVisionRadius",
                Numbers = [.. models.Select(model => model is null ? 7 : (decimal?)null)],
            };
            return new StartExperimentDto
            {
                Variants = 3,
                Training = new StartTrainingDto
                {
                    Learns = ofHero ? "Enemies" : "Hero",
                    VisionRadius = ofHero && !hasRow ? 7 : null,
                    Enemies = new EnemySettingsDto { Count = 1, VisionRadius = !ofHero && !hasRow ? 7 : null },
                },
                Settings = hasRow ? [radii, brains] : [brains],
            };
        }

        async Task<long> TrainAsync(bool hero, int radius)
        {
            var id = Read<TrainingStartedDto>(await scenario.PostAsync("/trainings", ExperimentTrainer.CreateTraining() with
            {
                Learns = hero ? "Hero" : "Enemies",
                VisionRadius = radius,
                Enemies = new EnemySettingsDto { Count = 1, VisionRadius = radius },
            })).Id;
            Assert.AreEqual("Completed", (await PointsTraining.WaitForEndAsync(scenario, id, Token)).State);
            return id;
        }
    }

    /// <summary>AC-11: others that are started at the same moment stand before or behind all variants, which are in their order.</summary>
    [TestMethod]
    public async Task VariantsStandTogetherInTheQueue()
    {
        await using var scenario = await StartBehindAnotherAsync();
        for (var round = 0; round < 10; round++)
        {
            scenario.Brain.Know(round, 1);
            await Task.WhenAll(
                StartedAsync("/series", new StartSeriesDto { Episodes = 1, Seed = round }),
                StartedAsync("/experiments", ExperimentTrainer.Create(3)),
                StartedAsync("/trainings", ExperimentTrainer.CreateTraining()),
                StartedAsync("/experiments", ExperimentTrainer.Create(3)),
                StartedAsync("/series", new StartSeriesDto { Episodes = 1, Seed = round }));
        }

        var queue = await scenario.QueryAsync(
            """
            SELECT coalesce(experiment_id || ' ' || variant, '-') FROM (
                SELECT queue_position, experiment_id, variant FROM simulation.trainings
                UNION ALL SELECT queue_position, NULL, NULL FROM simulation.series) AS waiting
            ORDER BY queue_position
            """);
        Assert.HasCount(1 + (10 * 9), queue);
        var order = string.Join(",", queue);
        for (var id = 1; id <= 20; id++)
        {
            Assert.Contains($",{id} 1,{id} 2,{id} 3", order);
        }

        Assert.AreSequenceEqual(
            Enumerable.Range(1, queue.Length).Select(number => $"{number}"),
            await scenario.QueryAsync(
                "SELECT queue_position::text FROM (SELECT queue_position FROM simulation.trainings UNION ALL "
                + "SELECT queue_position FROM simulation.series) AS waiting ORDER BY waiting.queue_position"));

        async Task StartedAsync(string path, object body)
        {
            var (status, text, _) = await scenario.PostAsync(path, body);
            Assert.AreEqual(HttpStatusCode.Created, status, text);
        }
    }

    /// <summary>AC-11 and AC-13: whatever is wrong with the third variant or with the start, nothing is saved.</summary>
    [TestMethod]
    public async Task RefusedOrFailedStartSavesNothing()
    {
        await using var scenario = await StartBehindAnotherAsync();
        await ExperimentTrainer.StartAsync(scenario, ExperimentTrainer.Create(2, "Taken"));
        Read<TrainingStartedDto>(await scenario.PostAsync("/trainings", ExperimentTrainer.CreateTraining("Mine v3")));
        var before = await CountAsync(scenario);

        var invalid = ExperimentTrainer.Create(3) with
        {
            Settings = [new VaryingSettingDto { Setting = "ActorSpeed", Numbers = [1, 2, 3] }],
        };
        invalid = invalid with { Training = invalid.Training! with { Stages = [invalid.Training.Stages![0]! with { MaxTurns = 10_000 }] } };
        var answer = await scenario.PostAsync("/experiments", invalid);
        Assert.AreEqual(HttpStatusCode.BadRequest, answer.Status, answer.Text);
        var (path, error) = GetErrors(answer.Text).Single();
        Assert.AreEqual("training.stages[0].maxTurns", path);
        Assert.StartsWith("Variant 3: ", error);

        await AssertTakenAsync("TAKEN", "TAKEN", isOfTraining: false);
        await AssertTakenAsync("mine", "mine v3", isOfTraining: true);

        trainer.IsOn = false;
        answer = await scenario.PostAsync("/experiments", ExperimentTrainer.Create(3));
        Assert.AreEqual((HttpStatusCode.ServiceUnavailable, "TrainerNotAvailable"), (answer.Status, answer.Code));
        trainer.IsOn = true;

        await scenario.ExecuteAsync(
            """
            CREATE FUNCTION refuse_third() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'planned'; END $$;
            CREATE TRIGGER refuse_third BEFORE INSERT ON simulation.trainings
                FOR EACH ROW WHEN (NEW.variant = 3) EXECUTE FUNCTION refuse_third()
            """);
        answer = await scenario.PostAsync("/experiments", ExperimentTrainer.Create(3));
        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, answer.Status, answer.Text);
        Assert.AreEqual(before, await CountAsync(scenario));

        async Task AssertTakenAsync(string name, string taken, bool isOfTraining)
        {
            answer = await scenario.PostAsync("/experiments", ExperimentTrainer.Create(3, name));
            Assert.AreEqual((HttpStatusCode.Conflict, "ExperimentNameTaken"), (answer.Status, answer.Code), answer.Text);
            var problem = JsonElement.Parse(answer.Text);
            Assert.AreEqual((taken, isOfTraining), (problem.GetProperty("name").GetString(), problem.GetProperty("isOfTraining").GetBoolean()));
            Assert.AreEqual(before, await CountAsync(scenario));
        }
    }

    /// <summary>
    /// AC-11: 150x100, the speeds 3 and 2. All variants get the 3,000 turns of variant 1, which are too many with the 50 enemies of
    /// variant 2; 970 are not.
    /// </summary>
    [TestMethod]
    public async Task OmittedTurnsAreThoseOfTheFirstVariant()
    {
        await using var scenario = await StartBehindAnotherAsync();

        var (status, text, _) = await scenario.PostAsync("/experiments", Create(null, 5, 50));
        Assert.AreEqual(HttpStatusCode.BadRequest, status, text);
        var (path, error) = GetErrors(text).Single();
        Assert.AreEqual("training.stages[0].maxTurns", path);
        Assert.StartsWith("Variant 2: ", error);

        await AssertTurnsAsync(3000, Create(null, 5, 6));
        await AssertTurnsAsync(970, Create(970, 5, 50));

        // From the other end: the proposal for 50 enemies has fewer turns, and then both have them.
        var turns = (await ExperimentTrainer.StartAsync(scenario, Create(null, 50, 5))).Variants.Select(item => item.Training.Stages[0].MaxTurns);
        Assert.AreSequenceEqual([970, 970], turns);

        async Task AssertTurnsAsync(int expected, StartExperimentDto start)
        {
            var experiment = await ExperimentTrainer.StartAsync(scenario, start);
            Assert.AreSequenceEqual([expected, expected], experiment.Variants.Select(item => item.Training.Stages[0].MaxTurns));
        }

        static StartExperimentDto Create(int? maxTurns, int first, int second) => new()
        {
            Variants = 2,
            Training = new StartTrainingDto
            {
                ActorSpeed = 3,
                Enemies = new EnemySettingsDto { Way = "FixedNumber", Speed = 2 },
                Stages = [new StartTrainingStageDto { Width = 150, Height = 100, Episodes = 100, MaxTurns = maxTurns, WithEnemies = true }],
            },
            Settings = [new VaryingSettingDto { Setting = "EnemyValue", Numbers = [first, second] }],
        };
    }

    /// <summary>AC-9: an empty seed is one random seed for all, and a typed one is that of all.</summary>
    [TestMethod]
    public async Task AllVariantsHaveOneSeed()
    {
        await using var scenario = await StartBehindAnotherAsync();
        var start = ExperimentTrainer.Create(3);
        var random = new List<long>();
        for (var round = 0; round < 2; round++)
        {
            var (id, _, seed) = Read<ExperimentStartedDto>(
                await scenario.PostAsync("/experiments", start with { Training = start.Training! with { Seed = null } }));
            Assert.AreSequenceEqual(
                [seed, seed, seed], (await ExperimentTrainer.GetAsync(scenario, id)).Variants.Select(item => item.Training.Seed));
            random.Add(seed);
        }

        Assert.AreNotEqual(random[0], random[1]);
        var typed = await ExperimentTrainer.StartAsync(scenario, start with { Training = start.Training! with { Seed = long.MinValue } });
        Assert.AreSequenceEqual(Enumerable.Repeat(long.MinValue, 3), typed.Variants.Select(item => item.Training.Seed));
    }

    /// <summary>AC-12.</summary>
    [TestMethod]
    public async Task StartsWithOneKeyAtTheSameTimeMakeOneExperiment()
    {
        await using var scenario = await StartBehindAnotherAsync();
        for (var round = 0; round < 10; round++)
        {
            // Named and with an automatic name, which is another one for every experiment.
            var start = ExperimentTrainer.Create(3, round % 2 == 0 ? $"Mine {round}" : null);
            start = start with { Training = start.Training! with { Seed = null } };
            var answers = await Task.WhenAll(
                Enumerable.Range(0, 8).Select(_ => scenario.PostAsync("/experiments", start, $"key-{round}")));

            Assert.AreEqual(1, answers.Count(answer => answer.Status == HttpStatusCode.Created));
            Assert.AreEqual(7, answers.Count(answer => answer.Status == HttpStatusCode.OK));
            Assert.HasCount(1, answers.Select(answer => answer.Text).Distinct());
            Assert.AreEqual($"{round + 1} {1 + (3 * (round + 1))}", await CountAsync(scenario));
        }
    }

    /// <summary>AC-12: the first is saved while the second waits for the trainer, which is off then.</summary>
    [TestMethod]
    public async Task RepeatedStartThatFindsTheTrainerOffGetsTheExperiment()
    {
        await using var scenario = await StartBehindAnotherAsync();
        var (asked, answer, first) = (new TaskCompletionSource(), new TaskCompletionSource(), 0);
        trainer.OnStatus = _ =>
        {
            if (Interlocked.Increment(ref first) > 1)
            {
                return Task.CompletedTask;
            }

            asked.SetResult();
            return answer.Task;
        };
        var waiting = scenario.PostAsync("/experiments", ExperimentTrainer.Create(3), "key");
        await asked.Task.WaitAsync(Token);

        var saved = await scenario.PostAsync("/experiments", ExperimentTrainer.Create(3), "key");
        Assert.AreEqual(HttpStatusCode.Created, saved.Status, saved.Text);
        trainer.IsOn = false;
        answer.SetResult();

        var found = await waiting;
        Assert.AreEqual((HttpStatusCode.OK, saved.Text), (found.Status, found.Text));
        Assert.AreEqual("1 4", await CountAsync(scenario));
    }

    /// <summary>AC-12: with the trainer off, after a new name of variant 1, and after variant 2 was deleted, which stays deleted.</summary>
    [TestMethod]
    public async Task KeyFindsItsExperimentUntilThatIsDeleted()
    {
        await using var scenario = await StartBehindAnotherAsync();
        var start = ExperimentTrainer.Create(3, "Mine");
        var first = await scenario.PostAsync("/experiments", start, "key");
        var experiment = await ExperimentTrainer.GetAsync(scenario, Read<ExperimentStartedDto>(first).Id);

        trainer.IsOn = false;
        await AssertFoundAsync();
        using (var renamed = await scenario.Host.Client.PutAsJsonAsync(
            $"/api/trainings/{experiment.Variants[0].Training.Id}/name", new RenameTrainingDto { Name = "Other" }, Token))
        {
            Assert.IsTrue(renamed.IsSuccessStatusCode);
        }

        await AssertFoundAsync();
        await DeleteAsync($"/trainings/{experiment.Variants[1].Training.Id}");
        await AssertFoundAsync();
        await scenario.RestartAsync();
        await AssertFoundAsync();
        var after = await ExperimentTrainer.GetAsync(scenario, experiment.Id);
        Assert.AreSequenceEqual([(1, "Other"), (3, "Mine v3")], after.Variants.Select(item => (item.Variant, item.Training.Name)));

        await DeleteAsync($"/experiments/{experiment.Id}");
        trainer.IsOn = true;
        Assert.AreNotEqual(experiment.Id, Read<ExperimentStartedDto>(await scenario.PostAsync("/experiments", start, "key")).Id);

        async Task AssertFoundAsync()
        {
            var repeated = await scenario.PostAsync("/experiments", start, "key");
            Assert.AreEqual((HttpStatusCode.OK, first.Text), (repeated.Status, repeated.Text));
        }

        async Task DeleteAsync(string path) => Assert.AreEqual(
            HttpStatusCode.NoContent, (await ExperimentTrainer.SendAsync(scenario, HttpMethod.Delete, path, Token)).Status);
    }

    /// <summary>AC-12: nobody waits for the answer of the first any more, and its save comes to its end all the same.</summary>
    [TestMethod]
    public async Task StartWithALostAnswerIsFoundByItsKey()
    {
        await using var scenario = await StartBehindAnotherAsync();

        // Reads go on, inserts wait.
        await using var blocker = await TestTransaction.BeginAsync(
            scenario.Database, "LOCK TABLE simulation.experiments IN SHARE MODE", Token);
        using var giveUp = new CancellationTokenSource();
        var lost = scenario.PostAsync("/experiments", ExperimentTrainer.Create(3), "key", giveUp.Token);
        await scenario.WaitForBlockedAsync(InsertExperiment);
        await giveUp.CancelAsync();
        var repeated = scenario.PostAsync("/experiments", ExperimentTrainer.Create(3), "key");
        await blocker.RollbackAsync(Token);

        Assert.AreEqual(HttpStatusCode.OK, (await repeated).Status);
        await Assert.ThrowsAsync<OperationCanceledException>(() => lost);
        Assert.AreEqual("1 4", await CountAsync(scenario));
    }

    /// <summary>
    /// The save of an earlier start that Host has given up is committed while the next one is at work. Found by its key it is the
    /// answer, whichever of its values the next start meets first; otherwise its name is taken, or an automatic name gets the next
    /// number.
    /// </summary>
    /// <param name="key">Of the next start. That of the earlier one is "key".</param>
    /// <param name="name">Of the next start. That of the earlier one is "Late", or the automatic name of the next one.</param>
    /// <param name="waitsForModel">
    /// The commit comes between the search for the key and that for the names: the next start waits there for its model. Otherwise
    /// it comes when the next one is being saved.
    /// </param>
    [TestMethod]
    [DataRow("key", "Late", true, 200)]
    [DataRow("key", "Late", false, 200)]
    [DataRow("key", null, false, 200)]
    [DataRow("other", "late", true, 409)]
    [DataRow("other", "late", false, 409)]
    [DataRow("other", null, false, 201)]
    public async Task SaveThatIsCommittedLateIsSeenByTheNextStart(string key, string? name, bool waitsForModel, int expected)
    {
        await using var scenario = await trainer.StartHostAsync(server, Token);
        scenario.Brain.Know(5 ^ 0x547261696E696E67, 40_000);
        var model = Read<TrainingStartedDto>(await scenario.PostAsync(
            "/trainings", ExperimentTrainer.CreateTraining() with { Enemies = new EnemySettingsDto { Count = 1 } })).Id;
        await PointsTraining.WaitForEndAsync(scenario, model, Token);
        trainer.Holds = (_, _) => true;
        var start = ExperimentTrainer.Create(2, name) with
        {
            Training = ExperimentTrainer.CreateTraining() with
            {
                Learns = "Enemies", VisionRadius = null, Brain = TrainedModel, ModelId = model, Enemies = new EnemySettingsDto { Count = 1 },
            },
            Settings = [new VaryingSettingDto { Setting = "EnemyCatchReward", Numbers = [1, 2] }],
        };
        var pattern = await ExperimentTrainer.StartAsync(scenario, start with { Name = null });
        var lateName = name is null ? pattern.Name.Replace($"#{pattern.Id}", $"#{pattern.Id + 1}", StringComparison.Ordinal) : "Late";
        await using var late = await TestTransaction.BeginAsync(
            scenario.Database,
            (waitsForModel ? $"SELECT 1 FROM simulation.trainings WHERE id = {model} FOR UPDATE;" : "")
            + $"""
            INSERT INTO simulation.experiments
            SELECT (jsonb_populate_record(saved, jsonb_build_object(
                'id', 1000, 'request_key', 'key', 'name', '{lateName}', 'normalized_name', upper('{lateName}')))).*
            FROM simulation.experiments AS saved;
            INSERT INTO simulation.trainings
            SELECT (jsonb_populate_record(saved, jsonb_build_object(
                'id', 1000 + variant, 'experiment_id', 1000, 'name', '{lateName} v' || variant,
                'normalized_name', upper('{lateName} v' || variant), 'seed', 77))).*
            FROM simulation.trainings AS saved WHERE experiment_id IS NOT NULL;
            INSERT INTO simulation.training_stages
            SELECT (jsonb_populate_record(saved, jsonb_build_object('training_id', 1000 + variant))).*
            FROM simulation.training_stages AS saved JOIN simulation.trainings ON id = training_id WHERE experiment_id = {pattern.Id}
            """,
            Token);

        var next = scenario.PostAsync("/experiments", start, key);
        await scenario.WaitForBlockedAsync(waitsForModel ? UseOfModel : InsertExperiment);
        await late.CommitAsync(Token);

        var (status, text, code) = await next;
        Assert.AreEqual((HttpStatusCode)expected, status, text);
        Assert.AreEqual(expected == 201 ? "3 7" : "2 5", await CountAsync(scenario));
        switch (expected)
        {
            case 200:
                Assert.AreEqual(new ExperimentStartedDto(1000, lateName, 77), Read<ExperimentStartedDto>((status, text, code), status));
                break;
            case 201:
                var created = Read<ExperimentStartedDto>((status, text, code));
                Assert.EndsWith($"#{created.Id}", created.Name);
                Assert.IsGreaterThan(pattern.Id + 1, created.Id);
                break;
            default:
                Assert.AreEqual("ExperimentNameTaken", code);
                Assert.AreEqual("late", JsonElement.Parse(text).GetProperty("name").GetString());
                break;
        }
    }

    /// <summary>The same for an ordinary training that has the name of the second variant.</summary>
    [TestMethod]
    public async Task NameOfAVariantThatIsTakenAtTheLastMomentIsRefused()
    {
        await using var scenario = await StartBehindAnotherAsync();
        await using var late = await TestTransaction.BeginAsync(
            scenario.Database,
            """
            INSERT INTO simulation.trainings
            SELECT (jsonb_populate_record(saved, '{"id": 1000, "name": "mine V2", "normalized_name": "MINE V2"}')).*
            FROM simulation.trainings AS saved
            """,
            Token);

        var start = scenario.PostAsync("/experiments", ExperimentTrainer.Create(3, "Mine"));
        await scenario.WaitForBlockedAsync(InsertTraining);
        await late.CommitAsync(Token);

        var (status, text, code) = await start;
        Assert.AreEqual((HttpStatusCode.Conflict, "ExperimentNameTaken"), (status, code), text);
        Assert.AreEqual(
            ("Mine v2", true),
            (JsonElement.Parse(text).GetProperty("name").GetString(), JsonElement.Parse(text).GetProperty("isOfTraining").GetBoolean()));
        Assert.AreEqual("0 2", await CountAsync(scenario));
    }

    /// <summary>AC-15 and AC-29: also, no answer of the page or of the list ever has two running variants or counts that do not fit.</summary>
    [TestMethod]
    public async Task QueueGoesOnAfterAVariantThatFails()
    {
        await using var scenario = await StartBehindAnotherAsync();
        trainer.Fails = (run, _) => run == 3;
        var id = (await ExperimentTrainer.StartAsync(scenario, ExperimentTrainer.Create(10, stages: 2))).Id;
        trainer.Holds = (_, _) => false;

        var seen = new HashSet<string>();
        string state;
        do
        {
            var page = await ExperimentTrainer.GetAsync(scenario, id);
            var states = page.Variants.Select(item => item.Training.State).ToList();
            AssertStatus(page.Status, states);
            state = page.Status.State;
            seen.Add(ExperimentTrainer.Describe(page));
            var inList = (await scenario.ReadAsync<PagedListDto<ExperimentSummaryDto>>("/experiments")).Items.Single().Status;
            Assert.AreEqual((10, 10, 0), (inList.Variants, inList.Left, inList.Deleted));
        }
        while (state != "Ended");

        Assert.IsGreaterThan(3, seen.Count);
        Assert.AreEqual(
            string.Join(", ", Enumerable.Range(1, 10).Select(variant => $"{variant} {(variant == 2 ? "Failed" : "Completed")}")),
            ExperimentTrainer.Describe(await ExperimentTrainer.GetAsync(scenario, id)));
        Assert.AreSequenceEqual(
            Enumerable.Range(1, 10).Select(variant => $"{variant}"),
            await scenario.QueryAsync("SELECT variant::text FROM simulation.trainings WHERE variant IS NOT NULL ORDER BY started"));
    }

    /// <summary>AC-15.</summary>
    [TestMethod]
    public async Task RestartFailsTheRunningVariantAndTheNextOneRuns()
    {
        trainer.Holds = (run, _) => run == 2;
        await using var scenario = await trainer.StartHostAsync(server, Token);
        var id = (await ExperimentTrainer.StartAsync(scenario, ExperimentTrainer.Create(3))).Id;
        await trainer.WaitForStageAsync(2, 1, Token);
        var first = await ReadRowAsync(scenario, 1);

        await scenario.RestartAsync();

        await ExperimentTrainer.WaitForStatesAsync(scenario, id, "1 Completed, 2 Failed, 3 Completed", Token);
        Assert.AreEqual("Interrupted", (await ExperimentTrainer.GetAsync(scenario, id)).Variants[1].Training.Failure!.Code);
        Assert.AreEqual(first, await ReadRowAsync(scenario, 1));
        Assert.AreEqual(3, trainer.Opened);
    }

    /// <summary>
    /// AC-15: a save that was given up and committed later has the places that the next start took too. Each experiment keeps the
    /// order of its variants.
    /// </summary>
    [TestMethod]
    public async Task ExperimentsWithEqualPlacesKeepTheirOrders()
    {
        await using var scenario = await StartBehindAnotherAsync();
        var (first, second) = (
            await ExperimentTrainer.StartAsync(scenario, ExperimentTrainer.Create(3)),
            await ExperimentTrainer.StartAsync(scenario, ExperimentTrainer.Create(3)));
        await scenario.ExecuteAsync(
            $"UPDATE simulation.trainings SET queue_position = queue_position - 3 WHERE experiment_id = {second.Id}");
        Assert.AreSequenceEqual(
            ["2 2", "3 2", "4 2"],
            await scenario.QueryAsync(
                "SELECT concat_ws(' ', queue_position, count(*)) FROM simulation.trainings WHERE variant IS NOT NULL "
                + "GROUP BY queue_position ORDER BY queue_position"));

        trainer.Holds = (_, _) => false;

        const string All = "1 Completed, 2 Completed, 3 Completed";
        await ExperimentTrainer.WaitForStatesAsync(scenario, first.Id, All, Token);
        await ExperimentTrainer.WaitForStatesAsync(scenario, second.Id, All, Token);
        foreach (var id in new[] { first.Id, second.Id })
        {
            Assert.AreSequenceEqual(
                ["1", "2", "3"],
                await scenario.QueryAsync($"SELECT variant::text FROM simulation.trainings WHERE experiment_id = {id} ORDER BY started"));
        }
    }

    /// <summary>AC-19: the seven cases of the spec, the same in the list, on the page and in the list of trainings.</summary>
    [TestMethod]
    public async Task ListAndPageShowTheSameStateInEveryCase()
    {
        await using var scenario = await StartBehindAnotherAsync();

        // Run 1 is the one in front. Each case ends before the next one begins, except the last two.
        trainer.Holds = (run, _) => run is 1 or 2;
        var id = (await ExperimentTrainer.StartAsync(scenario, ExperimentTrainer.Create(3))).Id;
        await AssertStatusAsync(id, new("Queued", 3, 3, 0, 0, 0));

        trainer.Holds = (run, _) => run is 2;
        await trainer.WaitForStageAsync(2, 1, Token);
        await AssertStatusAsync(id, new("Running", 3, 3, 0, 0, 0));

        // Between two variants: the first has ended, and the worker is held back from its choice of the next one.
        await using (var blocker = await TestTransaction.BeginAsync(
            scenario.Database, "SELECT 1 FROM simulation.trainings WHERE variant = 2 FOR UPDATE", Token))
        {
            trainer.Holds = (_, _) => false;
            await ExperimentTrainer.WaitForStatesAsync(scenario, id, "1 Completed, 2 Queued, 3 Queued", Token);
            await AssertStatusAsync(id, new("Running", 3, 3, 1, 0, 0));
            await blocker.RollbackAsync(Token);
        }

        await ExperimentTrainer.WaitForStatesAsync(scenario, id, "1 Completed, 2 Completed, 3 Completed", Token);
        await AssertStatusAsync(id, new("Ended", 3, 3, 3, 0, 0));

        trainer.Fails = (run, _) => run is 5 or 6 or 8;
        id = (await ExperimentTrainer.StartAsync(scenario, ExperimentTrainer.Create(2))).Id;
        await ExperimentTrainer.WaitForStatesAsync(scenario, id, "1 Failed, 2 Failed", Token);
        await AssertStatusAsync(id, new("Ended", 2, 2, 2, 2, 0));

        trainer.Holds = (run, _) => run is 9 or 10;
        id = (await ExperimentTrainer.StartAsync(scenario, ExperimentTrainer.Create(4))).Id;
        await trainer.WaitForStageAsync(9, 1, Token);
        Assert.AreEqual(HttpStatusCode.NoContent, (await scenario.PostAsync($"/experiments/{id}/stop")).Status);
        await AssertStatusAsync(id, new("Ended", 4, 2, 2, 1, 2));

        // Only waiting ones after the first was deleted.
        Read<TrainingStartedDto>(await scenario.PostAsync("/trainings", ExperimentTrainer.CreateTraining()));
        await trainer.WaitForStageAsync(10, 1, Token);
        var last = await ExperimentTrainer.StartAsync(scenario, ExperimentTrainer.Create(3));
        Assert.AreEqual(
            HttpStatusCode.NoContent,
            (await ExperimentTrainer.SendAsync(scenario, HttpMethod.Delete, $"/trainings/{last.Variants[0].Training.Id}", Token)).Status);
        await AssertStatusAsync(last.Id, new("Queued", 3, 2, 0, 0, 1));

        var trainings = (await scenario.ReadAsync<PagedListDto<TrainingSummaryDto>>("/trainings?take=100")).Items;
        Assert.AreEqual(2, trainings.Count(training => training.Experiment is null));
        Assert.AreSequenceEqual(
            [(last.Id, 3), (last.Id, 2)],
            trainings.Take(2).Select(training => (training.Experiment!.Id, training.Experiment.Variant)));

        async Task AssertStatusAsync(long experiment, ExperimentStatusDto expected)
        {
            var page = await ExperimentTrainer.GetAsync(scenario, experiment);
            Assert.AreEqual(expected, page.Status);
            Assert.HasCount(expected.Left, page.Variants);
            Assert.AreEqual(
                expected,
                (await scenario.ReadAsync<PagedListDto<ExperimentSummaryDto>>("/experiments")).Items.Single(item => item.Id == experiment).Status);
            foreach (var (variant, training) in page.Variants)
            {
                Assert.AreEqual(new TrainingExperimentDto(page.Id, page.Name, variant), training.Experiment);
            }
        }
    }

    /// <summary>AC-19: also with equal times, as a restored or copied database can have them.</summary>
    [TestMethod]
    public async Task ListIsInPagesWithAStableOrder()
    {
        await using var scenario = await StartBehindAnotherAsync();
        for (var number = 0; number < 7; number++)
        {
            await ExperimentTrainer.StartAsync(scenario, ExperimentTrainer.Create(2));
        }

        await scenario.ExecuteAsync("UPDATE simulation.experiments SET created = '2027-01-01' WHERE id BETWEEN 2 AND 6");
        await scenario.ExecuteAsync(
            "UPDATE simulation.experiments SET created = '2026-01-01' WHERE id = 1; UPDATE simulation.experiments SET created = '2028-01-01' WHERE id = 7");

        var ids = new List<long>();
        for (var skip = 0; skip < 9; skip += 3)
        {
            var page = await scenario.ReadAsync<PagedListDto<ExperimentSummaryDto>>($"/experiments?skip={skip}&take=3");
            Assert.AreEqual(7, page.Total);
            ids.AddRange(page.Items.Select(item => item.Id));
        }

        Assert.AreSequenceEqual([7, 6, 5, 4, 3, 2, 1], ids);
        Assert.IsEmpty((await scenario.ReadAsync<PagedListDto<ExperimentSummaryDto>>("/experiments?skip=9&take=3")).Items);
    }

    /// <summary>
    /// AC-29: the page is of one moment. The experiment is deleted after Host has read it and before it reads the trainings, and the
    /// answer still has all three.
    /// </summary>
    [TestMethod]
    public async Task PageAndListAreOfOneMoment()
    {
        await using var scenario = await StartBehindAnotherAsync();
        var id = (await ExperimentTrainer.StartAsync(scenario, ExperimentTrainer.Create(3))).Id;
        await using var deletion = await TestTransaction.BeginAsync(
            scenario.Database,
            "LOCK TABLE simulation.trainings IN ACCESS EXCLUSIVE MODE; DELETE FROM simulation.trainings WHERE experiment_id IS NOT NULL; "
            + "DELETE FROM simulation.experiments",
            Token);

        var page = ExperimentTrainer.GetAsync(scenario, id);
        var list = scenario.ReadAsync<PagedListDto<ExperimentSummaryDto>>("/experiments");
        await scenario.WaitForBlockedAsync("SELECT t.id, t.name");
        await scenario.WaitForBlockedAsync("SELECT e");
        await deletion.CommitAsync(Token);

        Assert.AreEqual("1 Queued, 2 Queued, 3 Queued", ExperimentTrainer.Describe(await page));
        var (items, total) = ((await list).Items, (await list).Total);
        Assert.HasCount(total, items, "The list has the rows and their number of one moment too.");
        Assert.IsTrue(items.All(item => item.Status.Left == 3));
        Assert.AreEqual(
            (HttpStatusCode.NotFound, "ExperimentNotFound"),
            await ReadCodeAsync(ExperimentTrainer.SendAsync(scenario, HttpMethod.Get, $"/experiments/{id}", Token)));

        static async Task<(HttpStatusCode, string?)> ReadCodeAsync(Task<(HttpStatusCode Status, string Text, string? Code)> answer) =>
            ((await answer).Status, (await answer).Code);
    }

    /// <summary>A training runs until the test lets it go on, so everything that is started waits.</summary>
    private async Task<SeriesScenario> StartBehindAnotherAsync()
    {
        trainer.Holds = (run, _) => run == 1;
        var scenario = await trainer.StartHostAsync(server, Token);
        Read<TrainingStartedDto>(await scenario.PostAsync("/trainings", ExperimentTrainer.CreateTraining("In front")));
        await trainer.WaitForStageAsync(1, 1, Token);
        return scenario;
    }

    private static T Read<T>((HttpStatusCode Status, string Text, string? Code) answer, HttpStatusCode expected = HttpStatusCode.Created) =>
        ExperimentTrainer.Read<T>(answer, expected);

    private static void AssertStatus(ExperimentStatusDto status, List<string> states)
    {
        Assert.IsLessThanOrEqualTo(1, states.Count(state => state == "Running"));
        Assert.AreEqual(
            (states.Count, states.Count(state => state is "Completed" or "Failed"), states.Count(state => state == "Failed")),
            (status.Left, status.Ended, status.Failed));
        Assert.AreEqual(
            states.All(state => state == "Queued") ? "Queued" : states.All(state => state is "Completed" or "Failed") ? "Ended" : "Running",
            status.State);
    }

    private static IEnumerable<(string Path, string Text)> GetErrors(string problem) =>
        JsonElement.Parse(problem).GetProperty("errors").EnumerateObject().Select(error => (error.Name, error.Value[0].GetString()!));

    /// <summary>Experiments and trainings.</summary>
    private static async Task<string> CountAsync(SeriesScenario scenario) => (await scenario.QueryAsync(
        "SELECT concat_ws(' ', (SELECT count(*) FROM simulation.experiments), (SELECT count(*) FROM simulation.trainings))")).Single();

    private static async Task<string> ReadRowAsync(SeriesScenario scenario, int variant) => (await scenario.QueryAsync(
        $"SELECT to_jsonb(training)::text FROM simulation.trainings AS training WHERE variant = {variant}")).Single();

    /// <summary>All columns of a training that are settings, and its stages.</summary>
    private static async Task<Dictionary<string, string>> ReadSettingsAsync(SeriesScenario scenario, long id)
    {
        var row = JsonElement.Parse((await scenario.QueryAsync(
            $"""
            SELECT (to_jsonb(training) - ARRAY['id', 'name', 'normalized_name', 'created', 'queue_position', 'experiment_id', 'variant'])
                || jsonb_build_object('stages', (SELECT jsonb_agg(to_jsonb(stage) - 'training_id' ORDER BY number)
                    FROM simulation.training_stages AS stage WHERE training_id = id))
            FROM simulation.trainings AS training WHERE id = {id}
            """)).Single());
        return row.EnumerateObject().ToDictionary(column => column.Name, column => column.Value.GetRawText());
    }
}
